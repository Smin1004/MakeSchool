using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 28단계 옥외 높이차 연결: P0 outdoor_stairs.json(우선) → 지형 계단·경사로.
    /// 분류(추정, 브레인 규칙): 기울기 8% 이하 = 그대로 경사면, 8~12% = 경사로(난간), 그보다 가파르면 계단.
    /// type이 stairs·deck_stairs면 계단, ramp면 경사로, stairs_or_ramp는 기울기로 가른다. entrance_*는 출입구 규칙(EntranceSteps)에서 쓴다.
    /// </summary>
    public static class OutdoorStairs
    {
        public const string Json = ProjectPaths.Data + "/outdoor_stairs.json";
        public const float RampMin = 0.08f, StairMin = 0.12f;

        public class Item
        {
            public string id, name, type, handrail = "", material = "", conf = "";
            public List<Vector3> pts = new(); public float width = -1, low, high, slope = -1; public int steps = -1;
            public float Rise => high - low;
            public float Length { get { float l = 0; for (int i = 0; i + 1 < pts.Count; i++) l += Vector2.Distance(P(i), P(i + 1)); return l; } }
            public Vector2 P(int i) => new(pts[i].x, pts[i].z);
        }

        /// <summary>경사로: 지형을 바꾸지 않고(관측 지형 그대로) 난간벽·난간만 붙인다.</summary>
        public class Ramp
        {
            public string id, note; public List<Vector2> line = new(); public float half; public bool parapetLeft, parapetRight, rails;
        }

        public static List<Item> Load()
        {
            var full = Path.Combine(ProjectPaths.RepoRoot, Json);
            var list = new List<Item>();
            if (!File.Exists(full)) return list;
            foreach (JObject o in (JArray)JObject.Parse(File.ReadAllText(full))["items"])
            {
                if (o["located"]?.Value<bool>() != true) continue;
                var it = new Item
                {
                    id = (string)o["id"], name = (string)o["name"], type = (string)o["type"], handrail = (string)o["handrail"] ?? "", material = (string)o["material"] ?? "",
                    conf = (string)o["conf"] ?? "", width = o["width_m"]?.Value<float>() ?? -1, low = o["low_y"]?.Value<float>() ?? 0, high = o["high_y"]?.Value<float>() ?? 0,
                    slope = o["slope"]?.Value<float>() ?? -1, steps = o["step_count"]?.Value<int>() ?? -1
                };
                foreach (JObject p in (JArray)o["points"]) it.pts.Add(new Vector3(p["x"].Value<float>(), p["y"]?.Value<float>() ?? float.NaN, p["z"].Value<float>()));
                if (it.pts.Count >= 2) list.Add(it);
            }
            return list;
        }

        /// <summary>계단인지 경사로인지(없으면 null = 그대로 경사면). 모두 추정.</summary>
        public static string Classify(Item it)
        {
            if (it.type.StartsWith("entrance")) return null;
            float len = Mathf.Max(it.Length, 0.1f), s = it.slope > 0 ? it.slope : Mathf.Abs(it.Rise) / len;
            if (it.type == "ramp") return "ramp";
            if (it.type == "stairs" || it.type == "deck_stairs") return it.Rise > 0.05f ? "stairs" : null;
            if (s > StairMin) return "stairs";
            if (s > RampMin) return "ramp";
            return null;
        }

        /// <summary>TerrainModel에 계단·경사로를 더한다. 같은 id의 environment.json 계단은 이 자료로 바꾼다.</summary>
        public static void Merge(CampusModel m, TerrainModel t)
        {
            if (t.paths == null) return; // 길 자료 없이 만든 지형(테스트)은 계단도 없음
            var items = Load(); if (items.Count == 0) return;
            int nStairs = 0, nRamps = 0, nSurface = 0, replaced = 0; var skipped = new List<string>(); var snapped = new List<string>(); var flat = new List<string>(); var moved = new List<string>(); var anchored = new List<string>();
            // P0 099c097: 필로티 통로 남쪽 바닥 높이(floor_y_south)에 한 끝이 닿는 계단은 그 끝을 통로 입구에 붙인다(가정).
            // 이 구역은 모델 외곽선이 항공 화면과 5~9 m 어긋나(P0) 자료 좌표 그대로면 통로 입구에서 떨어지거나 외곽선 안에 들어감.
            // 위 끝이 통로 바닥이면 입구 앞 가운데, 아래 끝이 통로 바닥이면 입구 옆(계단이 향하는 쪽 모서리) 바깥에 둔다. 방향·길이는 자료 그대로
            var ents = new List<(Vector2 c, Vector2 a, Vector2 s, Vector2 o, Vector2 side, float y)>();
            foreach (var b in m.buildings) foreach (var k in b.blocks)
            {
                if (!k.recessBands.Any(r => r.IsPilotis) || k.Outline().Count < 3) continue;
                var (ys0, _) = TerraceBridge.PilotisFloor(k.id); if (float.IsNaN(ys0)) continue;
                foreach (var bd in BlockShapes.Bands(k, Polygon2D.Clean(k.Outline()), k.BottomY, k.RoofSlabY, new List<string>()).Where(x => (x.src?.use ?? "").Contains("통로")))
                    foreach (var q in bd.ledges)
                    {
                        Vector2 dq = (q[1] - q[0]).normalized;
                        ents.Add(((q[0] + q[3]) / 2, q[0], q[3], -dq, Polygon2D.OutwardNormal(q[0], q[1]), ys0));
                    }
            }
            foreach (var it in items)
            {
                string kind = Classify(it);
                if (kind == null) { if (!it.type.StartsWith("entrance")) nSurface++; continue; }
                if (it.pts.Count >= 2)
                    foreach (var en in ents)
                    {
                        int lo = it.pts[0].y <= it.pts[^1].y ? 0 : it.pts.Count - 1, hi = it.pts.Count - 1 - lo;
                        int ke = Mathf.Abs(it.pts[hi].y - en.y) < 0.05f ? hi : Mathf.Abs(it.pts[lo].y - en.y) < 0.05f ? lo : -1;
                        if (ke < 0 || (it.P(ke) - en.c).magnitude > 12f) continue;
                        float hw = (it.width > 0 ? it.width : t.paths.width["stairs"]) / 2;
                        Vector2 target;
                        if (ke == hi) target = en.c + en.o * 0.3f;
                        else
                        {
                            Vector2 dir = (it.P(hi) - it.P(lo)).normalized; bool sideA = Vector2.Dot(dir, en.side) >= 0;
                            target = (sideA ? en.a + en.side * (hw + 0.3f) : en.s - en.side * (hw + 0.3f)) + en.o * (hw + 0.3f);
                        }
                        Vector2 dl = target - it.P(ke);
                        for (int i = 0; i < it.pts.Count; i++) it.pts[i] = new Vector3(it.pts[i].x + dl.x, it.pts[i].y, it.pts[i].z + dl.y);
                        anchored.Add($"{it.id} {(ke == hi ? "위" : "아래")} 끝을 필로티 통로 입구{(ke == hi ? " 앞" : " 옆")}에 붙여 {dl.magnitude:0.0} m(가정)");
                        break;
                    }
                // 건물 안·단 안 점이 있으면 뺀다(외곽선 안 계단은 실내 규칙 몫)
                if (it.pts.Any(p => m.buildings.Any(b => b.blocks.Any(k => Polygon2D.Contains(k.Outline(), new Vector2(p.x, p.z)))))) { skipped.Add($"{it.id}(건물 외곽선 안)"); continue; }
                float half = (it.width > 0 ? it.width : t.paths.width["stairs"]) / 2;
                if (kind == "ramp")
                {
                    bool wall = it.handrail.Contains("난간벽") || it.handrail.Contains("측벽");
                    var r = new Ramp { id = it.id, half = it.width > 0 ? it.width / 2 : t.paths.width["stairs"] / 2, note = $"{it.name}: {it.type}, 기울기 {(it.slope > 0 ? it.slope : 0):0.00}" };
                    r.line.AddRange(it.pts.Select((p, i) => it.P(i)));
                    // 난간벽은 자료에 있을 때만(어느 쪽인지 모르면 양쪽), 자료가 없으면 8~12% 경사로 양옆 금속 난간(추정)
                    r.parapetLeft = r.parapetRight = wall; r.rails = !wall && !it.handrail.Contains("없음") && !it.name.Contains("차량");
                    t.ramps.Add(r); nRamps++;
                    continue;
                }
                // 계산 후보(calc/*, 위치 ±3 m)가 건물 벽에서 0.15~2 m 떨어지면 난간과 벽 사이가 사람이 겨우 지나는 틈이 된다 →
                // 위치 오차 안(최대 3 m)에서 선에 직각으로 옮겨 벽에 붙이거나(틈 0.15 m 이하) 충분히 떼어(2 m 이상) 둔다(추정)
                if (it.id.StartsWith("calc/"))
                {
                    var outl = m.buildings.SelectMany(b => b.blocks).Select(k => k.Outline()).ToList();
                    float Gap(Vector2 off)
                    {
                        float g = float.MaxValue;
                        for (int i = 0; i + 1 < it.pts.Count; i++)
                            for (int k = 0; k <= 8; k++)
                            {
                                var q = Vector2.Lerp(it.P(i), it.P(i + 1), k / 8f) + off;
                                foreach (var o in outl) g = Mathf.Min(g, Polygon2D.Contains(o, q) ? -1 : Polygon2D.DistanceToEdges(o, q) - half);
                            }
                        return g;
                    }
                    bool Ok(float g) => (g >= -0.05f && g <= 0.15f) || g >= 2f;
                    if (!Ok(Gap(Vector2.zero)))
                    {
                        Vector2 dir = (it.P(it.pts.Count - 1) - it.P(0)).normalized, nrm = new(-dir.y, dir.x); Vector2? best = null;
                        for (float d = 0.05f; d <= 3f && best == null; d += 0.05f)
                            foreach (float e in new[] { 1f, -1f }) if (best == null && Ok(Gap(nrm * d * e))) best = nrm * d * e;
                        if (best == null) { skipped.Add($"{it.id}(건물 벽과 끼임, 3 m 안에서 옮길 곳 없음)"); continue; }
                        for (int i = 0; i < it.pts.Count; i++) it.pts[i] = new Vector3(it.pts[i].x + best.Value.x, it.pts[i].y, it.pts[i].z + best.Value.y);
                        moved.Add($"{it.id} {best.Value.magnitude:0.0} m");
                    }
                }
                // 계단: 점별 Y(없으면 아래→위 길이 비례), 단 수는 자료(없으면 단높이 상한으로)
                var ys = new List<float>(); float tot = it.Length, acc = 0;
                for (int i = 0; i < it.pts.Count; i++)
                {
                    if (i > 0) acc += Vector2.Distance(it.P(i - 1), it.P(i));
                    ys.Add(!float.IsNaN(it.pts[i].y) ? it.pts[i].y : Mathf.Lerp(it.low, it.high, tot > 0 ? acc / tot : 0));
                }
                // 양 끝은 걷는 땅(단 덮개 또는 관측 지형)에 맞춘다: 자료 Y는 VWorld 격자를 읽은 값이라 생성 지형과 0.1~1 m 어긋날 수 있고,
                // 어긋나면 첫 단이나 마지막 단이 걸어 오를 수 없는 턱이 된다. 가운데 점은 자료의 비율을 유지(추정)
                float Ground(Vector2 p) => t.TryPlatform(p, out var pl) ? pl.y : t.BaseHeight(p.x, p.y);
                float g0 = Ground(it.P(0)), g1 = Ground(it.P(it.pts.Count - 1)), d0 = ys[0], d1 = ys[^1];
                if (Mathf.Abs(g0 - d0) > 0.05f || Mathf.Abs(g1 - d1) > 0.05f)
                {
                    snapped.Add($"{it.id} {d0:0.0}→{g0:0.0}/{d1:0.0}→{g1:0.0}");
                    for (int i = 0; i < ys.Count; i++) ys[i] = Mathf.Abs(d1 - d0) > 1e-3f ? Mathf.LerpUnclamped(g0, g1, (ys[i] - d0) / (d1 - d0)) : Mathf.Lerp(g0, g1, (float)i / (ys.Count - 1));
                }
                float rise = Mathf.Abs(ys[^1] - ys[0]);
                if (rise < 0.15f) { flat.Add(it.id); continue; } // 땅에 맞추니 높이차가 한 단도 안 됨 → 그대로 경사면
                if (it.steps > 0 && Mathf.Abs(rise - Mathf.Abs(d1 - d0)) > 0.1f) it.steps = -1; // 높이가 바뀌면 자료 단 수 대신 단높이 상한으로
                int total = it.steps > 0 ? it.steps : Mathf.Max(1, Mathf.CeilToInt(rise / t.paths.riserMax - 1e-3f));
                if (t.stairs.RemoveAll(s => s.id == it.id) > 0) replaced++;
                Vector2 Side(int k)
                {
                    Vector2 n = Vector2.zero;
                    if (k > 0) n += Polygon2D.OutwardNormal(it.P(k - 1), it.P(k));
                    if (k + 1 < it.pts.Count) n += Polygon2D.OutwardNormal(it.P(k), it.P(k + 1));
                    return n.normalized * half;
                }
                int left = total;
                for (int i = 0; i + 1 < it.pts.Count; i++)
                {
                    float dy = Mathf.Abs(ys[i + 1] - ys[i]);
                    int n = i + 2 == it.pts.Count ? Mathf.Max(1, left) : Mathf.Max(1, Mathf.RoundToInt(total * (rise > 0 ? dy / rise : 1f / (it.pts.Count - 1))));
                    left -= n;
                    t.stairs.Add(new TerrainModel.Stair
                    {
                        id = it.id, a = it.P(i), b = it.P(i + 1), ya = ys[i], yb = ys[i + 1], half = half, na = Side(i), nb = Side(i + 1), steps = n,
                        granite = it.material.Contains("화강") || it.material.Contains("석"),
                        parapet = it.handrail.Contains("난간벽") || it.handrail.Contains("측벽"),
                        source = $"{it.id} {it.name} ({it.conf})"
                    });
                }
                nStairs++;
            }
            TerraceBridge.AddLanding(m, t);
            t.log.Add($"옥외 높이차(28단계, P0 outdoor_stairs.json 우선, 분류 규칙 추정): 계단 {nStairs}곳(environment.json과 같은 id {replaced}곳은 이 자료로 바꿈), 경사로 {nRamps}곳(지형 그대로 + 난간벽·난간), 그대로 경사면 {nSurface}곳(기울기 8% 이하)"
                + (skipped.Count > 0 ? $", 뺌: {string.Join(", ", skipped)}" : "")
                + (snapped.Count > 0 ? $". 끝 높이를 걷는 땅에 맞춤(자료→생성): {string.Join(", ", snapped)}" : "")
                + (moved.Count > 0 ? $". 건물 벽과 끼여 위치 오차 안에서 옮김: {string.Join(", ", moved)}" : "")
                + (anchored.Count > 0 ? $". 필로티 통로 입구에 붙임(P0 099c097, 외곽선 어긋남 5~9 m): {string.Join(", ", anchored)}" : "")
                + (flat.Count > 0 ? $". 땅에 맞추니 높이차 0.15 m 미만이라 경사면으로 둠: {string.Join(", ", flat)}" : ""));
        }
    }
}
