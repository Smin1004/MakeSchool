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
    /// 28단계 보도 무늬·연석 도색·점자블록. 자리는 P0 streetview_features paving/* (관측: 사용자 제공 거리뷰 1·2),
    /// 무늬(0.3 m 사각 블록, 밝은 회색 + 짙은 회색·붉은·노란 블록 드문드문)는 사진 설명대로, 블록 크기·섞는 비율·반경은 추정.
    /// </summary>
    public static class StreetPaving
    {
        const string Json = ProjectPaths.Data + "/streetview_features.json";
        const string Png = ProjectPaths.Greybox + "/GatePaving_Pattern.png";
        public const float RedW = 0.25f, Radius = 14f, BlockM = 0.3f, TileM = 4.8f, TactileW = 0.3f;
        const int Seed = 28, Px = 32; // 블록 하나 32 px → 16 블록 = 512 px

        public class Spot { public string id, note; public Vector2 p; }
        static List<Spot> _spots;
        public static void Reset() { _spots = null; _mat = null; StairTopZone = null; }

        /// <summary>28단계: 대계단 위 끝 단 + 유리 브리지 아래 광장(TerraceBridge.AddLanding이 정함). 이 안 지형·단 덮개는 보도 무늬 포장.</summary>
        public static List<Vector2> StairTopZone;
        public static bool InZone(Vector2 p) => StairTopZone != null && Geo.Polygon2D.Contains(StairTopZone, p);

        /// <summary>캠퍼스 안 보도 포장 관측 자리(캠퍼스 밖·필로티 바닥 제외).</summary>
        public static List<Spot> Spots()
        {
            if (_spots != null) return _spots;
            _spots = new List<Spot>();
            string full = Path.Combine(ProjectPaths.RepoRoot, Json); if (!File.Exists(full)) return _spots;
            foreach (JObject o in (JArray)JObject.Parse(File.ReadAllText(full))["items"])
            {
                string id = (string)o["id"], note = (string)o["note"] ?? "";
                if (!id.StartsWith("paving/") || o["located"]?.Value<bool>() != true || note.Contains("참고만") || !note.Contains("블록")) continue;
                if (!note.Contains("회색")) continue; // 회색 블록 무늬로 적힌 곳만(필로티 붉은 벽돌 바닥은 따로)
                var p = o["points"][0]; _spots.Add(new Spot { id = id, note = note, p = new Vector2(p["x"].Value<float>(), p["z"].Value<float>()) });
            }
            return _spots;
        }

        public static Spot Near(Vector2 q, float r = Radius) => Spots().Where(s => (s.p - q).magnitude <= r).OrderBy(s => (s.p - q).magnitude).FirstOrDefault();

        static Material _mat;
        public static Material Pattern()
        {
            if (_mat != null) return _mat;
            int n = Mathf.RoundToInt(TileM / BlockM), W = n * Px;
            var rnd = new System.Random(Seed); var px = new Color32[W * W];
            Color32 baseC = new(216, 210, 198, 255), dark = new(104, 100, 96, 255), red = new(154, 92, 76, 255), yel = new(200, 170, 92, 255), grout = new(168, 162, 150, 255); // 바탕 = 따뜻한 밝은 베이지 회색 #D8D2C6(브레인, 거리뷰 1·2 판독, 추정)
            for (int by = 0; by < n; by++)
                for (int bx = 0; bx < n; bx++)
                {
                    double r = rnd.NextDouble(); int v = rnd.Next(-8, 9);
                    Color32 c = r < 0.07 ? dark : r < 0.10 ? red : r < 0.115 ? yel : new Color32((byte)(baseC.r + v), (byte)(baseC.g + v), (byte)(baseC.b + v), 255);
                    for (int y = 0; y < Px; y++)
                        for (int x = 0; x < Px; x++)
                        {
                            int nz = rnd.Next(-5, 6); // 블록 안 미세 노이즈(질감)
                            var q = x < 1 || y < 1 ? grout : c;
                            px[(by * Px + y) * W + bx * Px + x] = new Color32((byte)Mathf.Clamp(q.r + nz, 0, 255), (byte)Mathf.Clamp(q.g + nz, 0, 255), (byte)Mathf.Clamp(q.b + nz, 0, 255), 255);
                        }
                }
            var t = new Texture2D(W, W, TextureFormat.RGBA32, false); t.SetPixels32(px); t.Apply();
            ProjectPaths.EnsureFolder(ProjectPaths.Greybox);
            string full = Path.Combine(ProjectPaths.RepoRoot, Png); var bytes = t.EncodeToPNG(); Object.DestroyImmediate(t);
            if (!File.Exists(full) || !File.ReadAllBytes(full).SequenceEqual(bytes)) File.WriteAllBytes(full, bytes);
            AssetDatabase.ImportAsset(Png, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(Png);
            ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None;
            ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Repeat; ti.filterMode = FilterMode.Bilinear; ti.textureCompression = TextureImporterCompression.Compressed; ti.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Png);
            var m = GreyboxMaterials.Get("GatePaving", Color.white, 0.05f, kind: "none");
            var sc = Vector2.one / TileM;
            m.SetTexture("_BaseMap", tex); m.mainTexture = tex; m.SetTextureScale("_BaseMap", sc); m.mainTextureScale = sc; m.SetTextureOffset("_BaseMap", Vector2.zero); var warm = new Color(1f, 0.97f, 0.92f); m.SetColor("_BaseColor", warm); m.color = warm; // 그늘의 하늘빛에 푸르게 보이지 않게 약간 따뜻하게(추정)
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            return _mat = m;
        }

        /// <summary>보행 띠가 관측 자리 반경 안을 지나면 무늬 재질.</summary>
        public static bool UsePattern(PathSpec l) => l.group != "roads" && Enumerable.Range(0, l.points.Count).Any(i => Near(l.P(i)) != null);

        /// <summary>연석 조각의 서브메시: 0 회색, 1 노랑, 2 빨강(관측 메모에 "빨강·노랑"이면 1 m마다 번갈아).</summary>
        public static int CurbSub(Vector2 q)
        {
            var s = Near(q, 10f); if (s == null || !s.note.Contains("연석")) return 0;
            if (s.note.Contains("빨강") && Mathf.FloorToInt((q.x + q.y) / 1f) % 2 == 0) return 2;
            return s.note.Contains("노랑") ? 1 : 0;
        }
        public static Material[] CurbMaterials => new[] { GreyboxMaterials.Get("RoadCurb", new Color(0.66f, 0.65f, 0.62f), 0.1f), GreyboxMaterials.Get("CurbYellow", new Color(0.88f, 0.72f, 0.12f), 0.25f), GreyboxMaterials.Get("CurbRed", new Color(0x9A / 255f, 0x4A / 255f, 0x3E / 255f), 0.2f) };

        /// <summary>점자블록 줄(노랑, 폭 0.3 m)과 끝의 점형 블록(0.6 m 사각), 차도 가장자리 붉은 띠. 땅 위 0.03 m.</summary>
        public static void Build(Transform root, CampusModel m, TerrainModel t, List<Mesh> meshes, List<string> log)
        {
            if (Spots().Count == 0) return;
            var mb = new MeshBuilder(2); var notes = new List<string>();
            var roads = m.paths.Where(l => l.group == "roads").ToList();
            Vector2 KerbPoint(Vector2 from, out Vector2 roadDir)
            {
                float best = float.MaxValue; Vector2 bp = from; roadDir = Vector2.right;
                foreach (var r in roads)
                {
                    float half = t.paths.Width(r) / 2;
                    for (int i = 0; i + 1 < r.points.Count; i++)
                    {
                        Vector2 a = r.P(i), b = r.P(i + 1), d = (b - a).normalized; float u = Mathf.Clamp01(Vector2.Dot(from - a, b - a) / (b - a).sqrMagnitude);
                        Vector2 c = a + (b - a) * u, off = from - c; float dist = off.magnitude - half;
                        if (dist < best && dist > 0) { best = dist; bp = c + off.normalized * (half + 0.35f); roadDir = d; }
                    }
                }
                return bp;
            }
            float Y(Vector2 p) => t.SurfaceHeight(p.x, p.y) + 0.03f; // 지형 삼각형 보간 차이에 묻히지 않게
            void Strip(int sub, Vector2 a, Vector2 b, float w, float lift = 0)
            {
                float L = (b - a).magnitude; if (L < 0.1f) return; Vector2 d = (b - a) / L, nn = new(-d.y, d.x);
                int k = Mathf.Max(1, Mathf.CeilToInt(L / 0.5f));
                for (int i = 0; i < k; i++)
                {
                    Vector2 p0 = a + d * (L * i / k), p1 = a + d * (L * (i + 1) / k);
                    Vector2 l0 = p0 + nn * w / 2, r0 = p0 - nn * w / 2, l1 = p1 + nn * w / 2, r1 = p1 - nn * w / 2;
                    mb.Quad(sub, new Vector3(r0.x, Y(r0) + lift, r0.y), new Vector3(l0.x, Y(l0) + lift, l0.y), new Vector3(l1.x, Y(l1) + lift, l1.y), new Vector3(r1.x, Y(r1) + lift, r1.y), Vector3.up, r0, l0, l1, r1);
                    mb.Quad(sub, new Vector3(r0.x, Y(r0) + lift, r0.y), new Vector3(r1.x, Y(r1) + lift, r1.y), new Vector3(l1.x, Y(l1) + lift, l1.y), new Vector3(l0.x, Y(l0) + lift, l0.y), Vector3.up, r0, r1, l1, l0);
                }
            }
            // 점자블록 시작점: 관측 메모가 가리키는 곳 = 흰 매스 유리 출입구(campus_local 후보 출입구 중 메모에 "유리 출입구"), 대계단 아래 끝, 흥학관 모서리 자리
            var starts = new List<(string, Vector2)>();
            foreach (var s in Spots())
            {
                if (!s.note.Contains("점자")) continue;
                if (s.note.Contains("유리 출입구"))
                    foreach (var e in m.buildings.SelectMany(b => b.entrances).Where(e => (e.note ?? "").Contains("유리 출입구") && (e.pos - s.p).magnitude < Radius)) starts.Add(($"{s.id} 유리 출입구", e.pos));
                if (s.note.Contains("대계단"))
                    foreach (var st in t.stairs.Where(st => st.id == "stairs/grand").Take(1)) starts.Add(($"{s.id} 대계단 아래", st.ya <= st.yb ? st.a : st.b));
                if (starts.All(x => !x.Item1.StartsWith(s.id))) starts.Add((s.id, s.p));
            }
            foreach (var (name, p0) in starts)
            {
                var k = KerbPoint(p0, out var rd);
                Strip(0, p0, k, TactileW);
                var nn = new Vector2(-rd.y, rd.x);
                Strip(0, k - rd * 0.3f, k + rd * 0.3f, 0.6f); // 연석 앞 점형 블록
                notes.Add($"{name} → 연석 ({k.x:0.0}, {k.y:0.0}) {(k - p0).magnitude:0.0} m");
            }
            // 차도 가장자리 붉은 띠(메모에 "붉은 띠"): 관측 자리 반경 안 도로 가장자리 안쪽 0.5 m
            int redM = 0;
            foreach (var s in Spots().Where(s => s.note.Contains("붉은 띠")))
                foreach (var r in roads)
                {
                    float half = t.paths.Width(r) / 2;
                    for (int i = 0; i + 1 < r.points.Count; i++)
                    {
                        Vector2 a = r.P(i), b = r.P(i + 1), d = (b - a).normalized, nn = new(-d.y, d.x); float L = (b - a).magnitude;
                        for (float u = 0; u < L; u += 1f)
                        {
                            Vector2 c = a + d * u, c1 = a + d * Mathf.Min(u + 1f, L);
                            foreach (float e in new[] { 1f, -1f })
                            {
                                Vector2 q0 = c + nn * e * (half - RedW / 2), q1 = c1 + nn * e * (half - RedW / 2);
                                if ((q0 - s.p).magnitude > Radius * 0.8f) continue;
                                if ((q0 - s.p).magnitude > (c - s.p).magnitude) continue; // 관측 자리 쪽 가장자리만
                                Strip(1, q0, q1, RedW); redM++;
                            }
                        }
                    }
                }
            // P0 4c26906·e8c5d78: 도로 sidewalk_m(관측·추정 폭) — 그 쪽 차도 가장자리 바깥으로 붉은 도색 보도 + 가운데 노란 점자블록 줄(거리뷰 4: 향군회관 앞).
            // 쪽(north/south/east/west)은 구간 방향의 법선 중 그 방위 쪽. 점자블록 줄 위치(가운데)는 추정
            float swM = 0; var swNotes = new List<string>(); float curbW = RoadMarkings.JCfg.Load().curbW;
            try
            {
                var env = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText("Assets/_Project/Data/environment.json"));
                foreach (var ro in (env["roads"] as Newtonsoft.Json.Linq.JArray ?? new Newtonsoft.Json.Linq.JArray()).OfType<Newtonsoft.Json.Linq.JObject>())
                {
                    if (ro["sidewalk_m"] is not Newtonsoft.Json.Linq.JObject sw) continue;
                    var r = roads.FirstOrDefault(x => x.id == (string)ro["osm_id"]); if (r == null) continue;
                    float half = t.paths.Width(r) / 2;
                    foreach (var prop in sw.Properties())
                    {
                        float w = prop.Value.Value<float>(); if (w <= 0) continue;
                        Vector2 want = prop.Name switch { "north" => Vector2.up, "south" => Vector2.down, "east" => Vector2.right, _ => Vector2.left };
                        float len = 0;
                        for (int i = 0; i + 1 < r.points.Count; i++)
                        {
                            Vector2 a = r.P(i), b = r.P(i + 1), d = (b - a).normalized, nn = new(-d.y, d.x);
                            if (Vector2.Dot(nn, want) < 0) nn = -nn;
                            if (Vector2.Dot(nn, want) < 0.7f) continue; // 그 방위를 향하지 않는 구간(꺾인 가지)은 뺌
                            Vector2 c0 = a + nn * (half + curbW + w / 2), c1 = b + nn * (half + curbW + w / 2);
                            Strip(1, c0, c1, w, 0.005f); Strip(0, c0, c1, TactileW, 0.012f); len += (b - a).magnitude;
                        }
                        swM += len; swNotes.Add($"{ro["osm_id"]} {prop.Name} {w} m × {len:0} m");
                    }
                }
            }
            catch (System.Exception ex) { swNotes.Add("environment.json sidewalk_m 읽기 실패: " + ex.Message); }
            if (swNotes.Count > 0) log.Add($"도로 보도(28단계, P0 sidewalk_m): {string.Join(", ", swNotes)} — 붉은 도색(#9A4A3E, 추정) + 가운데 노란 점자블록 줄(위치 추정)");
            if (mb.TriangleCount > 0)
            {
                var mesh = mb.ToMesh("StreetTactile"); meshes.Add(mesh);
                var go = new GameObject("StreetTactile"); go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { GreyboxMaterials.Get("TactileYellow", new Color(0.92f, 0.74f, 0.10f), 0.2f), GreyboxMaterials.Get("RoadRedBand", new Color(0x9A / 255f, 0x4A / 255f, 0x3E / 255f), 0.15f) };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            }
            log.Add($"보도 무늬·점자블록(28단계, 자리 관측·치수 추정): 무늬 자리 {Spots().Count}곳(반경 {Radius} m 안 보행 띠는 0.3 m 회색 블록 + 짙은 회색 7%·붉은 3%·노란 1.5%), 점자블록 줄 {starts.Count}개({string.Join("; ", notes)}), 차도 가장자리 붉은 띠(폭 {RedW} m, 바랜 적갈색 #9A4A3E) 약 {redM} m, 연석 도색은 관측 자리 10 m 안");
        }
    }
}
