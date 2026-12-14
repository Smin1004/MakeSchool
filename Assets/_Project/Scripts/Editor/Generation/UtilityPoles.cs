using System.Collections.Generic;
using System.IO;
using System.Linq;
using MakeSchool.Data;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 28단계(P0 e8c5d78): 86길 전신주(environment.json street_furniture kind utility_pole, 위치·밑동 높이 추정)와 가공선(power_lines, 이웃 기둥 사이).
    /// 높이·굵기·전선 수·처짐·변압기 크기는 미확보 → shape_defaults utility_pole(추정). 변압기는 transformer가 "있음"인 기둥만.
    /// </summary>
    public static class UtilityPoles
    {
        static Vector3 V(Vector2 p, float y) => new(p.x, y, p.y);

        public static void Build(Transform parent, TerrainModel t, List<Mesh> meshes, List<string> log)
        {
            var env = JObject.Parse(File.ReadAllText("Assets/_Project/Data/environment.json"));
            var cfg = JObject.Parse(File.ReadAllText("Assets/_Project/Data/shape_defaults.json"))["utility_pole"] as JObject;
            if (cfg == null) { log.Add("전신주: shape_defaults utility_pole 없음 → 만들지 않음"); return; }
            float H = cfg["height_m"].Value<float>(), d0 = cfg["base_d_m"].Value<float>(), d1 = cfg["top_d_m"].Value<float>(), arm = cfg["crossarm_m"].Value<float>(), sag = cfg["sag_ratio"].Value<float>();
            int wires = cfg["wires"].Value<int>(); float td = cfg["transformer_d_m"].Value<float>(), th = cfg["transformer_h_m"].Value<float>();
            var poles = new Dictionary<string, (Vector2 p, float y, bool tr)>();
            foreach (JObject o in (env["street_furniture"] as JArray ?? new JArray()).OfType<JObject>())
            {
                if ((string)o["kind"] != "utility_pole" || o["located"]?.Value<bool>() != true) continue;
                var p = new Vector2(o["x"].Value<float>(), o["z"].Value<float>());
                float y = o["y"]?.Value<float>() ?? t.SurfaceHeight(p.x, p.y);
                poles[(string)o["id"]] = (p, y, ((string)o["transformer"] ?? "").StartsWith("있음"));
            }
            if (poles.Count == 0) return;
            // 전선이 이어지는 방향(이웃 기둥 평균)으로 완금을 직각으로 둔다
            var lines = (env["power_lines"] as JArray ?? new JArray()).OfType<JObject>().Select(l => (l["poles"] as JArray ?? new JArray()).Select(x => (string)x).Where(poles.ContainsKey).ToList()).Where(l => l.Count >= 2).ToList();
            var dirs = poles.Keys.ToDictionary(k => k, _ => Vector2.zero);
            foreach (var l in lines) for (int i = 0; i + 1 < l.Count; i++) { var dd = (poles[l[i + 1]].p - poles[l[i]].p).normalized; dirs[l[i]] += dd; dirs[l[i + 1]] += dd; }
            var mb = new MeshBuilder(4); // 0 콘크리트 기둥, 1 짙은 금속(완금·변압기·전선), 2 노랑·검정 보호대, 3 흰 애자
            int trN = 0;
            foreach (var (id, (p, y, tr)) in poles)
            {
                // 밑동: 기록 높이와 지형 중 낮은 쪽에서 0.3 m 아래부터(뜨지 않게)
                float yb = Mathf.Min(y, t.Height(p.x, p.y)) - 0.3f;
                int n = 16; // 브레인: 사각 기둥으로 보임 → 16각 원기둥, 위로 갈수록 가늘게
                for (int i = 0; i < n; i++)
                {
                    float a0 = 2 * Mathf.PI * i / n, a1 = 2 * Mathf.PI * (i + 1) / n;
                    Vector2 c0 = new(Mathf.Cos(a0), Mathf.Sin(a0)), c1 = new(Mathf.Cos(a1), Mathf.Sin(a1));
                    Vector3 b0 = V(p + c0 * d0 / 2, yb), b1 = V(p + c1 * d0 / 2, yb), u0 = V(p + c0 * d1 / 2, y + H), u1 = V(p + c1 * d1 / 2, y + H);
                    var nn = new Vector3(Mathf.Cos((a0 + a1) / 2), 0, Mathf.Sin((a0 + a1) / 2));
                    mb.Quad(0, b1, b0, u0, u1, nn, new Vector2(1, 0), Vector2.zero, new Vector2(0, H), new Vector2(1, H));
                    mb.Quad(0, b0, b1, u1, u0, nn, Vector2.zero, new Vector2(1, 0), new Vector2(1, H), new Vector2(0, H));
                }
                var dir = dirs[id].sqrMagnitude > 1e-4f ? dirs[id].normalized : Vector2.right; var side = new Vector2(-dir.y, dir.x);
                var rot = Quaternion.LookRotation(new Vector3(side.x, 0, side.y));
                mb.Box(1, V(p, y + H - 0.4f), new Vector3(0.09f, 0.09f, arm), rot);                       // 완금(ㄱ형강, 추정)
                foreach (float e in new[] { -1f, 1f }) mb.Box(1, V(p + side * e * arm * 0.25f, y + H - 0.62f), new Vector3(0.04f, 0.5f, 0.04f), Quaternion.LookRotation(new Vector3(side.x, 0, side.y)) * Quaternion.Euler(e * 40f, 0, 0)); // 완금 받침대
                for (int w = 0; w < wires; w++)
                {
                    float off = wires == 1 ? 0 : Mathf.Lerp(-arm / 2 + 0.15f, arm / 2 - 0.15f, (float)w / (wires - 1));
                    var ip = p + side * off;
                    mb.Box(3, V(ip, y + H - 0.28f), new Vector3(0.11f, 0.14f, 0.11f), Quaternion.identity);      // 애자(자기, 추정)
                    mb.Box(3, V(ip, y + H - 0.19f), new Vector3(0.15f, 0.04f, 0.15f), Quaternion.identity);
                }
                mb.Box(2, V(p, y + 0.6f), new Vector3(d0 + 0.04f, 1.2f, d0 + 0.04f), Quaternion.identity); // 밑동 보호대(관측: 노랑·검정, 일부 기둥)
                if (tr) { mb.Box(1, V(p + dir * (d0 / 2 + td / 2), y + H - 3f), new Vector3(td, th, td), Quaternion.identity); trN++; }
            }
            // 전선: 완금 위 wires 가닥, 처짐 = 경간 × sag(포물선, 8조각)
            int spans = 0; float total = 0;
            foreach (var l in lines)
                for (int i = 0; i + 1 < l.Count; i++)
                {
                    var (pa, ya, _) = poles[l[i]]; var (pb, yb2, _) = poles[l[i + 1]];
                    Vector2 sa = new Vector2(-dirs[l[i]].normalized.y, dirs[l[i]].normalized.x), sb = new Vector2(-dirs[l[i + 1]].normalized.y, dirs[l[i + 1]].normalized.x);
                    float span = (pb - pa).magnitude; spans++; total += span;
                    for (int w = 0; w < wires; w++)
                    {
                        float off = wires == 1 ? 0 : Mathf.Lerp(-arm / 2 + 0.15f, arm / 2 - 0.15f, (float)w / (wires - 1));
                        Vector3 A = V(pa + sa * off, ya + H - 0.17f), B = V(pb + sb * off, yb2 + H - 0.17f);
                        Vector3 prev = A;
                        for (int s = 1; s <= 8; s++)
                        {
                            float u = s / 8f; var q = Vector3.Lerp(A, B, u); q.y -= 4 * sag * span * u * (1 - u);
                            var dv = q - prev; mb.Box(1, (prev + q) / 2, new Vector3(0.025f, 0.025f, dv.magnitude), Quaternion.LookRotation(dv)); prev = q;
                        }
                    }
                }
            var mesh = mb.ToMesh("UtilityPoles_86gil"); meshes.Add(mesh);
            var go = new GameObject("UtilityPoles_86gil"); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] {
                GreyboxMaterials.Get("PoleConcrete", new Color(0.62f, 0.62f, 0.60f), 0.15f, kind: "concrete"),
                GreyboxMaterials.Get("PoleMetal", new Color(0.12f, 0.12f, 0.13f), 0.3f),
                GreyboxMaterials.Get("HumpYellow", new Color(0.85f, 0.70f, 0.10f), 0.2f),
                GreyboxMaterials.Get("Insulator", new Color(0.88f, 0.88f, 0.86f), 0.6f) };
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            log.Add($"전신주(28단계, P0 e8c5d78): {poles.Count}개(위치·밑동 높이 P0 추정, 높이 {H} m·굵기 {d0}~{d1} m 추정), 변압기 {trN}개(P0 관측 기둥만), 가공선 {spans}경간 {total:0} m × {wires}가닥(처짐 {sag * 100:0.0}%, 추정), 충돌체 없음");
        }
    }
}
