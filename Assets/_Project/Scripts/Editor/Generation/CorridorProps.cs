using System.Collections.Generic;
using System.Linq;
using MakeSchool.Geo;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 27단계 복도 소품(모두 추정): 소화기함, 비상구 유도등(계단실 문 위), 게시판, 방 번호판(기존 시설 이름 표지 뒤).
    /// 층마다 메시 1개, 재질 5개 공유(정적 배칭), 충돌체 없음. 값은 furniture_defaults.json corridor_props.
    /// </summary>
    public static class CorridorProps
    {
        const int SRed = 0, SExit = 1, SCork = 2, SPlate = 3, SFrame = 4, Subs = 5;
        static readonly string[] Keys = { "red", "exit", "cork", "plate", "frame" };

        public class Plate { public Vector2 p; public int side; public float u; public string text; public TextMesh tm; }
        public class Stats { public int ext, exit, boards, plates, floors; }
        public class View { public string code; public Vector3 eye, look; public float len; }
        public static readonly Dictionary<string, Stats> Last = new();
        public static readonly List<View> Views = new();

        static JObject C => (JObject)InteriorFurniture.Cfg["corridor_props"];
        static float F(string a, string b) => (float)C[a][b];

        static Material[] _mats;
        public static Material[] Materials()
        {
            if (_mats != null && _mats.All(m => m != null)) return _mats;
            var col = (JObject)C["colors"];
            _mats = Keys.Select(k => GreyboxMaterials.Get("Corr_" + k, FacadeConfig.Hex((string)col[k]), k == "plate" || k == "frame" ? 0.35f : 0.2f)).ToArray();
            var ex = _mats[SExit]; var ec = FacadeConfig.Hex((string)col["exit"]);
            ex.EnableKeyword("_EMISSION"); ex.SetColor("_EmissionColor", ec.linear * F("exit_sign", "emission")); ex.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(ex);
            return _mats;
        }

        public static void Begin(string code) { _mats = null; Last[code] = new Stats(); Views.RemoveAll(v => v.code == code); }

        /// <summary>한 층의 복도 소품. rooms = 복도 벽이 있는 실 구간(side, u0, u1), plates = 이 층에 붙인 시설 이름 표지.</summary>
        public static void Build(Transform root, InteriorGenerator.Layout L, InteriorGenerator.Cfg c, int fi, float y0, float ceil,
            List<(int side, float u0, float u1)> rooms, List<Plate> plates, List<Mesh> meshes, string pre)
        {
            var st = Last.TryGetValue(L.code, out var s0) ? s0 : Last[L.code] = new Stats();
            var mb = new MeshBuilder(Subs); var mid = L.W((L.uStart + L.uEnd) / 2, L.vc); mb.origin = new Vector3(mid.x, y0, mid.y);
            Vector3 U3 = new(L.u.x, 0, L.u.y);
            float doorClear = (float)C["door_clear_m"];
            // 복도 벽 위 쓰인 구간(side → (a, b)): 문, 표지
            var used = new Dictionary<int, List<(float a, float b)>> { [1] = new(), [-1] = new() };
            foreach (var r in rooms) { float dc = (r.u0 + r.u1) / 2; used[r.side].Add((dc - c.doorW / 2 - doorClear, dc + c.doorW / 2 + doorClear)); }
            foreach (var p in plates) { float hw = PlateW(p) / 2 + F("plate", "pad"); used[p.side].Add((p.u - hw - 0.1f, p.u + hw + 0.1f)); }

            bool InCore(Vector2 p) { float u = L.U(p), v = L.V(p); return L.cores.Any(q => u > Mathf.Min(q.near, q.far) - 0.15f && u < Mathf.Max(q.near, q.far) + 0.15f && v > q.v0 - 0.15f && v < q.v1 + 0.15f); }
            bool Ok(Vector2 p) => Polygon2D.Contains(L.inner, p) && Polygon2D.DistanceToEdges(L.inner, p) > 0.1f && !InCore(p) && (L.round == null || (p - L.round.center).magnitude > L.round.R + 0.5f)
                && !L.annexes.Any(a => Polygon2D.Contains(a.outline, p));
            // 벽 앞 폭 w 자리 찾기: 목표 u 근처에서 양쪽 번갈아
            (int side, float u)? Find(float target, float w, float depth)
            {
                for (int k = 0; k <= 32; k++)
                    {
                        float u = target + (k + 1) / 2 * 0.5f * (k % 2 == 1 ? 1 : -1);
                        foreach (int side in new[] { 1, -1 })
                        {
                            var r = rooms.Where(x => x.side == side && u - w / 2 > x.u0 + 0.2f && u + w / 2 < x.u1 - 0.2f).ToList();
                            if (r.Count == 0) continue;
                            if (used[side].Any(iv => u + w / 2 > iv.a && u - w / 2 < iv.b)) continue;
                            float vw = L.vc + side * (c.corridor / 2 - c.partition / 2 - depth / 2);
                            if (!Ok(L.W(u - w / 2, vw)) || !Ok(L.W(u + w / 2, vw)) || !Ok(L.W(u, L.vc))) continue;
                            return (side, u);
                        }
                    }
                return null;
            }
            Quaternion Facing(int side) { var n = -side * L.v; return Quaternion.LookRotation(new Vector3(n.x, 0, n.y)); } // +z = 복도 쪽
            Vector3 OnWall(int side, float u, float depth, float y) { var p = L.W(u, L.vc + side * (c.corridor / 2 - c.partition / 2 - depth / 2)); return new Vector3(p.x, y0 + y, p.y); }

            float len = L.uEnd - L.uStart;
            // 소화기함
            float ew = F("extinguisher", "w"), eh = F("extinguisher", "h"), ed = F("extinguisher", "d");
            int ne = len >= F("extinguisher", "third_from_corridor_m") ? (int)F("extinguisher", "per_floor_max") : (int)F("extinguisher", "per_floor_min");
            (int side, float u)? firstExt = null, firstBoard = null;
            for (int k = 0; k < ne; k++)
            {
                var at = Find(L.uStart + len * (k + 0.5f) / ne, ew, ed); if (at == null) continue;
                var (sd, u) = at.Value; used[sd].Add((u - ew / 2 - 0.3f, u + ew / 2 + 0.3f));
                var rot = Facing(sd);
                mb.Box(SRed, OnWall(sd, u, ed, eh / 2), new Vector3(ew, eh, ed), rot);
                // 앞면 유리창(밝은 판)과 아래 받침 띠
                var front = OnWall(sd, u, ed, eh * 0.55f) + rot * Vector3.forward * (ed / 2 + 0.003f);
                mb.Quad(SPlate, front + rot * new Vector3(-ew * 0.3f, -eh * 0.25f, 0), front + rot * new Vector3(ew * 0.3f, -eh * 0.25f, 0), front + rot * new Vector3(ew * 0.3f, eh * 0.3f, 0), front + rot * new Vector3(-ew * 0.3f, eh * 0.3f, 0), rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                st.ext++; firstExt ??= at;
            }
            // 게시판
            float bw = F("board", "w"), bh = F("board", "h"), bb = F("board", "bottom"), bd = F("board", "d"), fr = F("board", "frame");
            int nb = len >= F("board", "second_from_corridor_m") ? 2 : 1;
            for (int k = 0; k < nb; k++)
            {
                var at = Find(L.uStart + len * (k + 1f) / (nb + 1), bw + 2 * fr, bd); if (at == null) continue;
                var (sd, u) = at.Value; used[sd].Add((u - bw / 2 - 0.3f, u + bw / 2 + 0.3f)); firstBoard ??= at;
                var rot = Facing(sd);
                mb.Box(SFrame, OnWall(sd, u, bd, bb + bh / 2), new Vector3(bw + 2 * fr, bh + 2 * fr, bd), rot);
                var front = OnWall(sd, u, bd, bb + bh / 2) + rot * Vector3.forward * (bd / 2 + 0.003f);
                mb.Quad(SCork, front + rot * new Vector3(-bw / 2, -bh / 2, 0), front + rot * new Vector3(bw / 2, -bh / 2, 0), front + rot * new Vector3(bw / 2, bh / 2, 0), front + rot * new Vector3(-bw / 2, bh / 2, 0), rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                // 붙은 종이(밝은 판 몇 장, 위치는 고정 규칙)
                for (int i = 0; i < 3; i++)
                {
                    float px = -bw / 2 + 0.12f + i * (bw - 0.24f) / 2.6f, py = (i % 2 == 0 ? 0.05f : -0.2f);
                    var pc = front + rot * new Vector3(px + 0.1f, py, 0.002f);
                    mb.Quad(SPlate, pc + rot * new Vector3(-0.105f, -0.15f, 0), pc + rot * new Vector3(0.105f, -0.15f, 0), pc + rot * new Vector3(0.105f, 0.15f, 0), pc + rot * new Vector3(-0.105f, 0.15f, 0), rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
                st.boards++;
            }
            // 비상구 유도등: 계단실 문(가까운 끝 벽) 위, 복도 쪽
            float xw = F("exit_sign", "w"), xh = F("exit_sign", "h"), xd = F("exit_sign", "d"), above = F("exit_sign", "above_door_m");
            foreach (var q in L.cores)
            {
                float y = 2.3f + above + xh / 2; if (y0 + y + xh / 2 > ceil - 0.02f) continue;
                var p = L.W(q.near - q.dir * (c.partition / 2 + xd / 2 + 0.005f), q.doorV);
                if (!Polygon2D.Contains(L.inner, p)) continue;
                var rot = Quaternion.LookRotation(-q.dir * U3);
                var ctr = new Vector3(p.x, y0 + y, p.y);
                mb.Box(SExit, ctr, new Vector3(xw, xh, xd), rot);
                // 흰 사람 그림 대신 흰 띠(추정 단순화)
                var fc = ctr + rot * Vector3.forward * (xd / 2 + 0.002f);
                mb.Quad(SPlate, fc + rot * new Vector3(-xw * 0.12f, -xh * 0.3f, 0), fc + rot * new Vector3(xw * 0.12f, -xh * 0.3f, 0), fc + rot * new Vector3(xw * 0.12f, xh * 0.3f, 0), fc + rot * new Vector3(-xw * 0.12f, xh * 0.3f, 0), rot * Vector3.forward, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                st.exit++;
            }
            // 방 번호판: 기존 시설 이름 표지(TextMesh) 뒤 밝은 판
            float ph = F("plate", "h"), pd = F("plate", "d"), pad = F("plate", "pad");
            foreach (var pl in plates)
            {
                float w = PlateW(pl) + 2 * pad;
                var rot = Facing(pl.side);
                var ctr = new Vector3(pl.p.x, y0 + 1.6f, pl.p.y) - rot * Vector3.forward * (pd / 2 + 0.004f);
                mb.Box(SPlate, ctr, new Vector3(w, ph, pd), rot);
                st.plates++;
            }
            if (mb.TriangleCount == 0) return;
            st.floors++;
            var mesh = mb.ToMesh($"{L.code}_Corridor_{pre}F{L.floorNames[fi]}"); meshes.Add(mesh);
            var go = new GameObject($"{pre}CorridorProps_F{L.floorNames[fi]}"); go.transform.SetParent(root, false);
            go.transform.localPosition = mb.origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterials = Materials(); mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            // 캡처 시점: 건물에서 게시판이 있는 가장 긴 복도 층, 게시판 6 m 앞 복도 가운데에서 복도 길이 방향(게시판 쪽으로 조금 돌림)
            if (firstBoard.HasValue && !Views.Any(v => v.code == L.code && v.len >= len))
            {
                var (fs, fu) = firstBoard.Value;
                float dirU = fu - L.uStart > L.uEnd - fu ? 1 : -1, back = 6f;
                while (back > 2f && !Ok(L.W(fu - dirU * back, L.vc))) back -= 0.5f;
                var e = L.W(fu - dirU * back, L.vc - fs * c.corridor * 0.15f);
                var look = (dirU * U3 + new Vector3(L.v.x, 0, L.v.y) * fs * 0.3f).normalized;
                Views.RemoveAll(v => v.code == L.code);
                Views.Add(new View { code = L.code, len = len, eye = new Vector3(e.x, y0 + 1.6f, e.y), look = new Vector3(look.x, -0.08f, look.z).normalized });
            }
        }

        /// <summary>표지 글자 폭(m). TextMesh 렌더러 범위가 있으면 그것, 없으면 글꼴 advance × characterSize / 10.</summary>
        public static float PlatePad => F("plate", "pad");
        public static float PlateW(Plate p)
        {
            if (p.tm == null) return 0.4f;
            var r = p.tm.GetComponent<MeshRenderer>();
            var b = r != null ? r.bounds.size : Vector3.zero; float bw = Mathf.Max(b.x, b.z);
            if (bw > 0.02f) return bw;
            var f = p.tm.font; f.RequestCharactersInTexture(p.text, p.tm.fontSize);
            float adv = 0; foreach (char ch in p.text) if (f.GetCharacterInfo(ch, out var ci, p.tm.fontSize)) adv += ci.advance;
            return Mathf.Max(0.2f, adv * p.tm.characterSize / 10f);
        }

        public static string Summary(string code) => Last.TryGetValue(code, out var s) && s.floors > 0
            ? $"복도 소품(27단계, 추정): {s.floors}개 층, 소화기함 {s.ext}, 비상구 유도등 {s.exit}, 게시판 {s.boards}, 방 이름판 {s.plates}(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유"
            : null;
    }
}
