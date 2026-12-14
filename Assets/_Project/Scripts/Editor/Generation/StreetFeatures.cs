using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 28단계: 계단 측벽(난간벽), 경사로 난간, 거리뷰 요소(streetview_features.json, P0)의 난간벽과 흰 저층 매스.
    /// 형태는 관측(사용자 제공 거리뷰 n), 치수는 모두 추정.
    /// </summary>
    public static class StreetFeatures
    {
        public const string Json = ProjectPaths.Data + "/streetview_features.json";
        // 추정 치수
        public const float ParapetT = 0.35f, ParapetH = 1.1f, HandrailUp = 0.08f, RampWallH = 1.0f, MottoTopAboveGround = 7.5f;

        public static Material Granite => GreyboxMaterials.Get("StairGranite", new Color(0.70f, 0.69f, 0.66f), 0.25f, kind: "stone");
        public static Material WhiteStone => GreyboxMaterials.Get("WhiteStone", new Color(0.86f, 0.85f, 0.82f), 0.2f, kind: "stone");
        public static Material BeigeStone => GreyboxMaterials.Get("BeigeStone", new Color(0.80f, 0.76f, 0.68f), 0.15f, kind: "stone");

        static JArray _items;
        static JArray Items => _items ??= File.Exists(Path.Combine(ProjectPaths.RepoRoot, Json)) ? (JArray)JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, Json)))["items"] : new JArray();
        public static void Reset() => _items = null;

        static List<Vector2> Pts(JToken o) => ((JArray)o["points"]).Select(p => new Vector2(p["x"].Value<float>(), p["z"].Value<float>())).ToList();
        static Vector3 V(Vector2 p, float y) => new(p.x, y, p.y);

        /// <summary>a→b 벽(두께 t, 중심선 기준 한쪽 면은 중심선). 높이는 끝마다 바닥 y0a/y0b, 위 y1a/y1b.</summary>
        public static void Wall(MeshBuilder mb, int sub, Vector2 a, Vector2 b, Vector2 nrm, float t, float y0a, float y0b, float y1a, float y1b)
        {
            Vector2 ao = a + nrm * t, bo = b + nrm * t; Vector3 n3 = new(nrm.x, 0, nrm.y); var d = (b - a).normalized; Vector3 d3 = new(d.x, 0, d.y);
            float L = (b - a).magnitude;
            mb.Quad(sub, V(a, y0a), V(b, y0b), V(b, y1b), V(a, y1a), -n3, new Vector2(0, y0a), new Vector2(L, y0b), new Vector2(L, y1b), new Vector2(0, y1a));
            mb.Quad(sub, V(bo, y0b), V(ao, y0a), V(ao, y1a), V(bo, y1b), n3, new Vector2(L, y0b), new Vector2(0, y0a), new Vector2(0, y1a), new Vector2(L, y1b));
            mb.Quad(sub, V(a, y1a), V(b, y1b), V(bo, y1b), V(ao, y1a), Vector3.up, new Vector2(0, 0), new Vector2(L, 0), new Vector2(L, t), new Vector2(0, t));
            mb.Quad(sub, V(ao, y0a), V(a, y0a), V(a, y1a), V(ao, y1a), -d3, new Vector2(0, y0a), new Vector2(t, y0a), new Vector2(t, y1a), new Vector2(0, y1a));
            mb.Quad(sub, V(b, y0b), V(bo, y0b), V(bo, y1b), V(b, y1b), d3, new Vector2(0, y0b), new Vector2(t, y0b), new Vector2(t, y1b), new Vector2(0, y1b));
        }

        /// <summary>벽 앞 사각 판(가운데 c, 벽 방향 d, 바깥 법선 n, 폭 w, 높이 y0~y1).</summary>
        static void Panel(MeshBuilder mb, int sub, Vector2 c, Vector2 d, Vector2 n, float w, float y0, float y1)
        {
            Vector2 a = c - d * w / 2, b = c + d * w / 2;
            mb.Quad(sub, V(a, y0), V(b, y0), V(b, y1), V(a, y1), new Vector3(n.x, 0, n.y), Vector2.zero, new Vector2(w, 0), new Vector2(w, y1 - y0), new Vector2(0, y1 - y0));
        }

        static Vector2 ClosestOn(Vector2 p, Vector2 a, Vector2 b) { var d = b - a; float s = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude); return a + d * s; }

        /// <summary>p에서 가장 가까운 건물 블록 외곽 변(바깥 법선 포함).</summary>
        static bool NearestWall(CampusModel m, Vector2 p, out Vector2 a, out Vector2 b, out Vector2 n)
        {
            a = b = n = Vector2.zero; float best = 8f; bool ok = false;
            foreach (var bd in m.buildings) foreach (var k in bd.blocks)
            {
                var o = k.Outline(); bool ccw = Polygon2D.SignedArea(o) > 0;
                for (int i = 0; i < o.Count; i++)
                {
                    Vector2 p0 = o[i], p1 = o[(i + 1) % o.Count]; float dd = Polygon2D.DistanceToSegment(p, p0, p1);
                    if (dd < best) { best = dd; a = p0; b = p1; n = Polygon2D.OutwardNormal(p0, p1) * (ccw ? 1 : -1); ok = true; }
                }
            }
            return ok;
        }

        /// <summary>벽에 붙은 글자(TextMesh, 멀면 끔).</summary>
        static void Label(Transform root, string text, Vector3 at, Vector2 facing, Color col, float size, string id)
        {
            var go = new GameObject("Label_" + id.Replace('/', '_')); go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(new Vector3(-facing.x, 0, -facing.y)));
            var tm = go.AddComponent<TextMesh>(); tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); tm.text = text; tm.characterSize = size; tm.fontSize = 64; tm.anchor = TextAnchor.MiddleCenter; tm.color = col;
            go.GetComponent<MeshRenderer>().sharedMaterial = InteriorGenerator.SignMaterial(tm.font);
            var lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.02f, new Renderer[] { go.GetComponent<MeshRenderer>() }) }); lg.size = 4f;
        }

        public static void Build(Transform root, CampusModel m, TerrainModel t, List<Mesh> meshes, List<string> log)
        {
            Reset();
            var mb = new MeshBuilder(4); // 0 흰 석재 측벽, 1 베이지 석재 난간벽, 2 흰 매스, 3 손잡이 금속
            int parapets = 0;
            // 1) 계단 측벽: 디딤판 바깥 옆에 두께 0.3 m, 위 = 디딤 경사선 + 1.0 m(추정), 아래 = 주변 지형 - 0.3 m
            foreach (var s in t.stairs.Where(s => s.parapet))
            {
                foreach (float e in new[] { 1f, -1f })
                {
                    Vector2 a = s.a + s.na * e, b = s.b + s.nb * e, nrm = (s.na * e).normalized;
                    float ga = Mathf.Min(t.Height(a.x, a.y), Mathf.Min(s.ya, s.yb)) - 0.3f, gb = Mathf.Min(t.Height(b.x, b.y), Mathf.Min(s.ya, s.yb)) - 0.3f;
                    Wall(mb, 0, a, b, nrm, ParapetT, ga, gb, s.ya + ParapetH, s.yb + ParapetH);
                    // 손잡이(관측: 거리뷰 2, 벽 위에 얹힌 금속 손잡이): 벽 윗면 가운데 위 0.08 m, 1.5 m마다 받침
                    Vector2 ha = a + nrm * ParapetT / 2, hb = b + nrm * ParapetT / 2; float hl = (hb - ha).magnitude;
                    var hq = Quaternion.LookRotation(new Vector3(hb.x - ha.x, s.yb - s.ya, hb.y - ha.y));
                    var hm = (V(ha, s.ya) + V(hb, s.yb)) / 2 + Vector3.up * (ParapetH + HandrailUp);
                    mb.Box(3, hm, new Vector3(0.05f, 0.05f, new Vector3(hb.x - ha.x, s.yb - s.ya, hb.y - ha.y).magnitude), hq);
                    int nb = Mathf.Max(1, Mathf.RoundToInt(hl / 1.5f));
                    for (int j = 0; j <= nb; j++) { var bp = Vector3.Lerp(V(ha, s.ya), V(hb, s.yb), (float)j / nb) + Vector3.up * (ParapetH + HandrailUp / 2); mb.Box(3, bp, new Vector3(0.03f, HandrailUp, 0.03f), Quaternion.identity); }
                    parapets++;
                }
            }
            // 2) 거리뷰 난간벽(feature/*parapet*): 지형 + 1.0 m, 1 m마다 꺾음
            int fp = 0;
            foreach (JObject o in Items.Where(o => ((string)o["id"]).Contains("parapet") && o["located"]?.Value<bool>() == true))
            {
                var pts = Pts(o);
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    Vector2 a = pts[i], b = pts[i + 1]; int n = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude));
                    var nrm = Polygon2D.OutwardNormal(a, b);
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 p = Vector2.Lerp(a, b, (float)k / n), q = Vector2.Lerp(a, b, (k + 1f) / n);
                        float hp = t.SurfaceHeight(p.x, p.y), hq = t.SurfaceHeight(q.x, q.y);
                        Wall(mb, 1, p - nrm * ParapetT / 2, q - nrm * ParapetT / 2, nrm, ParapetT, hp - 0.3f, hq - 0.3f, hp + RampWallH, hq + RampWallH);
                    }
                }
                fp++;
            }
            // 3) 흰 저층 매스(feature/motto_mass): 대계단과 겹치는 꼭짓점은 계단 옆면 밖으로 민다
            int masses = 0;
            foreach (JObject o in Items.Where(o => (string)o["kind"] == "low_mass" && o["located"]?.Value<bool>() == true && (string)o["id"] != "feature/glass_box")) // 유리 박스 동은 TerraceBridge가 만든다(28단계 2부: 흰 매스·글자가 겹쳐 생기던 것 고침)
            {
                var poly = Pts(o); var ys = ((JArray)o["points"]).Select(p => p["y"]?.Value<float>() ?? 0).ToList();
                var near = t.stairs.Where(s => poly.Any(p => s.Local(p, 6f, out _, out _))).ToList();
                for (int i = 0; i < poly.Count; i++)
                    foreach (var s in near)
                        if (s.Local(poly[i], ParapetT + 0.05f, out _, out float side) || Polygon2D.DistanceToSegment(poly[i], s.a, s.b) < s.half + ParapetT + 0.05f)
                        {
                            Vector2 d = (s.b - s.a).normalized, nn = new(-d.y, d.x); float sg = Mathf.Sign(Vector2.Dot(poly[i] - s.a, nn)); if (sg == 0) sg = 1;
                            float cur = Vector2.Dot(poly[i] - s.a, nn) * sg; poly[i] += nn * sg * (s.half + ParapetT + 0.05f - cur);
                        }
                if (Polygon2D.SignedArea(poly) < 0) poly.Reverse();
                float y0 = ys.Min() - 0.5f, top = ys.Min() + MottoTopAboveGround;
                var tmb = new MeshBuilder(1);
                tmb.Walls(0, poly, y0, top); tmb.Cap(0, poly, top, up: true);
                var mesh = tmb.ToMesh("StreetFeature_" + ((string)o["id"]).Replace('/', '_')); meshes.Add(mesh);
                var go = new GameObject("StreetFeature_" + ((string)o["id"]).Replace('/', '_')); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = WhiteStone; go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                // 가장 서쪽 변(정문 쪽)의 아래에 짙은 틀 유리 출입구 띠, 위에 금색 글자(관측: 거리뷰 2; 크기 추정)
                int wi = Enumerable.Range(0, poly.Count).OrderBy(i => (poly[i].x + poly[(i + 1) % poly.Count].x)).First();
                Vector2 wa = poly[wi], wb = poly[(wi + 1) % poly.Count], wn = Polygon2D.OutwardNormal(wa, wb), wd = (wb - wa).normalized, wc = (wa + wb) / 2;
                float gy = t.SurfaceHeight(wc.x, wc.y), wl = (wb - wa).magnitude;
                // 유리 출입구(브레인: 평평한 판 → 기존 출입구 모듈): 유리 띠 = 커튼월 모듈(멀리언 1.5 m), 가운데 유리문(실내 출입구 폭·높이) + 손잡이 + 캐노피. 치수 추정
                {
                    var ic = InteriorGenerator.Cfg.Load(); var fd = FacadeModules.D;
                    var frameM = GreyboxMaterials.Get("BridgeFrame", new Color(0.16f, 0.17f, 0.19f), 0.35f); var glassM = GreyboxMaterials.Get("Glass", new Color(0.25f, 0.32f, 0.36f), 0.85f);
                    var ent = new GameObject("StreetFeature_motto_entrance").transform; ent.SetParent(root, false);
                    float gw = wl * 0.7f, s0 = (wl - gw) / 2, gh = 3.2f;
                    FacadeModules.PlaceOnWall(ent, Vector3.zero, FacadeModules.Curtain(gw, gh, Mathf.Max(1, Mathf.RoundToInt(gw / 1.5f)), false), new[] { frameM, glassM }, wa, wb, s0, s0 + gw, gy, -0.03f,
                        new MakeSchool.Buildings.FacadeModule { kind = "curtain", blockId = (string)o["id"], floor = "1", edge = wi, s = s0, width = gw, height = gh, basis = "흰 매스 유리 출입구 띠(관측: 거리뷰 2, 치수 추정)" }, "MottoGlass");
                    float dw = ic.entranceW, dh = ic.entranceH, sc = wl / 2;
                    FacadeModules.PlaceOnWall(ent, Vector3.zero, FacadeModules.Door(dw, dh, true), new[] { frameM, glassM }, wa, wb, sc - dw / 2, sc + dw / 2, gy, -0.08f,
                        new MakeSchool.Buildings.FacadeModule { kind = "door_glass", blockId = (string)o["id"], floor = "1", edge = wi, s = sc - dw / 2, width = dw, height = dh, basis = "흰 매스 유리문(관측: 거리뷰 2, 폭·높이는 실내 출입구 값)" }, "MottoDoor");
                    float cw = dw + 2 * fd.frame + 2 * fd.canopySide;
                    FacadeModules.PlaceOnWall(ent, Vector3.zero, FacadeModules.Canopy(cw, fd.canopyDepth, fd.canopyThick), new[] { frameM }, wa, wb, sc - cw / 2, sc + cw / 2, gy + dh + fd.frame + fd.canopyGap, 0,
                        new MakeSchool.Buildings.FacadeModule { kind = "canopy", blockId = (string)o["id"], floor = "1", edge = wi, s = sc - cw / 2, width = cw, height = fd.canopyThick, basis = "흰 매스 출입구 캐노피(추정)" }, "MottoCanopy");
                    // 손잡이: 문 가운데 양쪽 세로 막대(스테인리스, 추정)
                    var hm = new MeshBuilder(1); var hq = Quaternion.LookRotation(new Vector3(wn.x, 0, wn.y));
                    foreach (float e in new[] { -0.12f, 0.12f }) { var hp = wa + wd * (sc + e) + wn * 0.16f; hm.Box(0, V(hp, gy + 1.05f), new Vector3(0.03f, 0.9f, 0.03f), hq); }
                    var hmesh = hm.ToMesh("StreetFeature_motto_handles"); meshes.Add(hmesh);
                    var hg = new GameObject("MottoHandles"); hg.transform.SetParent(ent, false); hg.AddComponent<MeshFilter>().sharedMesh = hmesh; hg.AddComponent<MeshRenderer>().sharedMaterial = GreyboxMaterials.Get("BrushedSteel", new Color(0.72f, 0.73f, 0.74f), 0.55f, kind: "metal_panel");
                }
                if (((string)o["name"] ?? "").Contains("知行")) Label(root, "知行結合   初志一貫", new Vector3(wc.x + wn.x * 0.05f, gy + 5.0f, wc.y + wn.y * 0.05f), wn, new Color(0.80f, 0.64f, 0.25f), 0.09f, (string)o["id"]);
                masses++;
                log.Add($"거리뷰 매스 {(string)o["id"]}: 위치 P0(±3 m), 바닥 {y0:0.0} ~ 위 {top:0.0}(지면 + {MottoTopAboveGround} m, 추정), 흰 석재(관측: 사용자 제공 거리뷰 2). 대계단과 겹친 꼭짓점은 계단 옆면 밖으로 옮김");
            }
            // 4) 작은 요소(모두 위치 P0 ±3~5 m, 형태 관측(사용자 제공 거리뷰), 치수 추정): 금속 0, 짙은 개구부 1, 유리 2, 회색 돌 3, 노란 띠 4, 무광 스테인리스 5, 짙은 남색 판 6
            var sm = new MeshBuilder(7); var notes = new List<string>();
            Vector3 G(Vector2 p, float dy = 0) => new(p.x, t.SurfaceHeight(p.x, p.y) + dy, p.y);
            foreach (JObject o in Items.Where(o => o["located"]?.Value<bool>() == true))
            {
                string id = (string)o["id"], kind = (string)o["kind"]; var pts = Pts(o);
                switch (kind)
                {
                    case "parking_entrance":
                    {
                        // 가장 가까운 건물 블록 변에 붙인 차량 개구부(폭 6 m, 높이 2.3 m = 간판의 높이 제한, 추정) + 위 간판 띠(OUT · 지하주차장 · IN) + 차단기 + 입구 노란 턱
                        if (!NearestWall(m, pts[0], out var wa, out var wb, out var wn)) break;
                        Vector2 c = ClosestOn(pts[0], wa, wb), d = (wb - wa).normalized;
                        // 위치 오차(±3 m) 안에서 벽을 따라 옮겨 기존 출입문(폭 6 m 개구부 + 0.5 m)과 겹치지 않게
                        var doors = m.buildings.SelectMany(b => b.entrances).Where(e => e.HasDoor && !e.IsVehicle).Select(e => e.doorPos).ToList();
                        bool Clear(Vector2 q) => doors.All(dp => Mathf.Abs(Vector2.Dot(dp - q, d)) > 3.5f || Polygon2D.DistanceToSegment(dp, wa, wb) > 1.5f);
                        foreach (float sh in new[] { 0f, 1f, -1f, 2f, -2f, 3f, -3f, 4f, -4f }) { var q = ClosestOn(c + d * sh, wa, wb); if (Clear(q)) { c = q; break; } }
                        float y0 = t.SurfaceHeight(c.x, c.y);
                        Vector2 f = c + wn * 0.03f;
                        Panel(sm, 1, f, d, wn, 6f, y0 - 0.1f, y0 + 2.3f);
                        // 개구부 테두리(짙은 금속 틀 0.15 m)와 안쪽으로 내려가는 듯한 어두운 바닥 띠
                        foreach (float e in new[] { -1f, 1f }) { var jc = f + d * e * 3.07f + wn * 0.05f; sm.Box(0, new Vector3(jc.x, y0 + 1.15f, jc.y), new Vector3(0.15f, 2.5f, 0.1f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y))); }
                        Panel(sm, 1, f + wn * 0.01f, d, wn, 6.4f, y0 + 2.35f, y0 + 2.95f);
                        Label(root, "OUT      지하주차장 2.3m      IN", new Vector3(f.x + wn.x * 0.03f, y0 + 2.65f, f.y + wn.y * 0.03f), wn, Color.white, 0.035f, id);
                        var hump = c + wn * 0.6f; sm.Box(4, new Vector3(hump.x, t.SurfaceHeight(hump.x, hump.y) + 0.03f, hump.y), new Vector3(0.35f, 0.08f, 6f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)));
                        Vector2 bp = c + wn * 1.2f + d * 1.5f; sm.Box(0, new Vector3(bp.x, y0 + 0.5f, bp.y), new Vector3(0.25f, 1.0f, 0.25f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)));
                        Vector2 arm = bp - d * 1.4f; sm.Box(0, new Vector3(arm.x, y0 + 0.95f, arm.y), new Vector3(0.06f, 0.06f, 2.8f), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)));
                        notes.Add($"{id}: 흥학관 벽 차량 개구부(폭 6 m·높이 2.3 m, 추정, 같은 자리 출입구 use=차량이라 보행 문 없음) + 간판 + 차단기 + 노란 턱");
                        break;
                    }
                    case "gate_frame":
                    {
                        // 길을 가로지르는 문틀: 가장 가까운 도로에 직각, 폭 = 도로 폭 + 1 m, 높이 5 m(추정)
                        var road = m.paths.Where(l => l.group == "roads").OrderBy(l => Enumerable.Range(0, l.points.Count - 1).Min(i => Polygon2D.DistanceToSegment(pts[0], l.P(i), l.P(i + 1)))).FirstOrDefault();
                        if (road == null) break;
                        int si = Enumerable.Range(0, road.points.Count - 1).OrderBy(i => Polygon2D.DistanceToSegment(pts[0], road.P(i), road.P(i + 1))).First();
                        Vector2 rd = (road.P(si + 1) - road.P(si)).normalized, ac = new(-rd.y, rd.x); float hw = t.paths.Width(road) / 2 + 0.5f;
                        Vector2 c = ClosestOn(pts[0], road.P(si), road.P(si + 1)); var q = Quaternion.LookRotation(new Vector3(ac.x, 0, ac.y));
                        foreach (float e in new[] { -1f, 1f }) { var p = c + ac * hw * e; sm.Box(0, G(p, 2.5f), new Vector3(0.35f, 5f, 0.35f), q); }
                        var top = G(c, 4.8f); sm.Box(0, top, new Vector3(0.3f, 0.4f, hw * 2 + 0.35f), q);
                        notes.Add($"{id}: 도로 {road.id}를 가로지르는 문틀(폭 {hw * 2:0.0} m, 높이 5 m, 추정; 현수막 없음)");
                        break;
                    }
                    case "railing":
                    {
                        // U자 볼라드형 난간(관측: 거리뷰 4, 무광 스테인리스 + 짙은 남색 "서일대학교" 판): 1.5 m마다 기둥 2개(0.6 m 간격) + 윗대, 높이 0.8 m(추정), 판은 하나 걸러
                        int n = 0;
                        for (int i = 0; i + 1 < pts.Count; i++)
                        {
                            Vector2 a = pts[i], b = pts[i + 1], d = (b - a).normalized; int k = Mathf.Max(1, Mathf.FloorToInt((b - a).magnitude / 1.5f)); var q = Quaternion.LookRotation(new Vector3(d.x, 0, d.y));
                            for (int j = 0; j <= k; j++)
                            {
                                Vector2 c = Vector2.Lerp(a, b, (float)j / k);
                                foreach (float e in new[] { -0.3f, 0.3f }) sm.Box(5, G(c + d * e, 0.39f), new Vector3(0.06f, 0.78f, 0.06f), q);
                                sm.Box(5, G(c, 0.78f), new Vector3(0.06f, 0.06f, 0.66f), q);
                                if (n % 2 == 0) sm.Box(6, G(c, 0.45f), new Vector3(0.012f, 0.22f, 0.5f), q);
                                n++;
                            }
                        }
                        notes.Add($"{id}: U자 스테인리스 난간 {n}개(높이 0.8 m·간격 1.5 m 추정, 남색 판은 하나 걸러, 글자 생략)");
                        break;
                    }
                    case "monument":
                    {
                        // 계단 위에 오면 가장 가까운 계단 옆면 밖(반폭 + 0.8 m)으로(관측: 거리뷰 2에서 대계단 오른쪽 아래, 위치 ±3 m)
                        var mp = pts[0];
                        foreach (var st in t.stairs)
                            if (st.Local(mp, 0.8f, out float u, out float sd))
                            {
                                Vector2 dd = (st.b - st.a).normalized, nn = new(-dd.y, dd.x), on = st.a + (st.b - st.a) * u;
                                float sg = Mathf.Sign(Vector2.Dot(mp - on, nn)); if (sg == 0) sg = 1;
                                mp = on + nn * sg * (st.half + 0.8f);
                            }
                        sm.Box(3, G(mp, 0.1f), new Vector3(1.0f, 0.2f, 0.6f), Quaternion.identity);
                        sm.Box(3, G(mp, 0.75f), new Vector3(0.7f, 1.1f, 0.3f), Quaternion.Euler(0, 20, 0));
                    }
                        notes.Add($"{id}: 받침 위 돌(높이 1.3 m, 추정)"); break;
                    case "sign_wall":
                        sm.Box(3, G(pts[0], 1.0f), new Vector3(2.4f, 2.0f, 0.4f), Quaternion.Euler(0, 20, 0));
                        notes.Add($"{id}: 낮은 석판 벽(2.4×2.0 m, 추정; 다이아몬드 무늬는 생략)"); break;
                }
            }
            if (sm.TriangleCount > 0)
            {
                var mesh2 = sm.ToMesh("StreetSmallFeatures"); meshes.Add(mesh2);
                var go2 = new GameObject("StreetSmallFeatures"); go2.transform.SetParent(root, false);
                go2.AddComponent<MeshFilter>().sharedMesh = mesh2;
                go2.AddComponent<MeshRenderer>().sharedMaterials = new[] { GreyboxMaterials.Get("Railing", FacadeConfig.DefaultFrame, 0.3f), GreyboxMaterials.Get("DarkOpening", new Color(0.08f, 0.08f, 0.09f), 0.05f), GreyboxMaterials.Get("Glass", new Color(0.25f, 0.32f, 0.36f), 0.85f), GreyboxMaterials.Get("MemorialStone", new Color(0.55f, 0.55f, 0.53f), 0.2f, kind: "stone"), GreyboxMaterials.Get("HumpYellow", new Color(0.85f, 0.70f, 0.10f), 0.2f), GreyboxMaterials.Get("BrushedSteel", new Color(0.72f, 0.73f, 0.74f), 0.55f, kind: "metal_panel"), GreyboxMaterials.Get("NavyPlate", new Color(0.09f, 0.13f, 0.30f), 0.3f) };
                go2.AddComponent<MeshCollider>().sharedMesh = mesh2;
                GameObjectUtility.SetStaticEditorFlags(go2, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            log.Add("거리뷰 요소(28단계, 위치 P0 ±3~5 m·치수 추정): " + string.Join("; ", notes));
            if (mb.TriangleCount > 0)
            {
                var mesh = mb.ToMesh("StreetParapets"); meshes.Add(mesh);
                var go = new GameObject("StreetParapets"); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = new[] { WhiteStone, BeigeStone, WhiteStone, GreyboxMaterials.Get("BrushedSteel", new Color(0.72f, 0.73f, 0.74f), 0.55f, kind: "metal_panel") };
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            log.Add($"계단 측벽(28단계): 난간벽 자료가 있는 계단 {t.stairs.Where(s => s.parapet).Select(s => s.id).Distinct().Count()}곳에 측벽 {parapets}개(두께 {ParapetT} m, 디딤 경사선 위 {ParapetH} m, 추정). 거리뷰 난간벽 {fp}개(지면 위 {RampWallH} m, 추정), 흰 저층 매스 {masses}개");
        }
    }
}
