using System.Linq;
using System.Collections.Generic;
using System.IO;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>
    /// 검증 캡처: 탑뷰 직교 렌더 + 데이터 외곽선 래스터 오버레이(파랑 OSM, 빨강 VWorld 보정안, 초록 생성기 블록),
    /// 1인칭 시점(눈높이 1.6 m) 렌더. 위성사진은 쓰지 않는다(라이선스). 위성 대조는 브라우저 화면 비교로만.
    /// </summary>
    public static class CampusCapture
    {
        public static readonly Color OsmColor = new(0.15f, 0.45f, 1f), CorrColor = new(1f, 0.15f, 0.1f), BlockColor = new(0.1f, 0.85f, 0.2f);

        public static string OutDir => Path.Combine(ProjectPaths.DocsP1, "screenshots");

        public static List<string> CaptureAll(CampusModel m)
        {
            Directory.CreateDirectory(OutDir);
            // 첫 렌더에서 셰이더가 비동기 컴파일 중이면 물체가 빠질 수 있어 동기 컴파일 + 예열 렌더
            bool asyncPrev = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var files = new List<string>();
            // 캠퍼스 범위 (건물 블록 외곽 + 여유 20 m)
            var pts = new List<Vector2>();
            foreach (var b in m.buildings) { foreach (var k in b.blocks) pts.AddRange(k.Outline()); pts.AddRange(b.footprintOsm); }
            Rect r = Polygon2D.Bounds(pts);
            r = Rect.MinMaxRect(Mathf.Floor(r.xMin - 20), Mathf.Floor(r.yMin - 20), Mathf.Ceil(r.xMax + 20), Mathf.Ceil(r.yMax + 20));
            for (int i = 0; i < 2; i++) TopView(m, r, 2, "__warmup.png", overlay: false);
            File.Delete(Path.Combine(OutDir, "__warmup.png"));
            files.Add(TopView(m, r, 6, "topview_campus_overlay.png", overlay: true));
            files.Add(TopView(m, r, 6, "topview_campus_plain.png", overlay: false));

            CampusLighting.SetSun(MakeSchool.Lighting.SunController.Preset.SpringEquinox1200);
            var terrain = CampusMenu.LoadTerrain(m);
            Vector3 Eye(float x, float z) => new(x, terrain.SurfaceHeight(x, z) + 1.6f, z);
            files.Add(FirstPerson(Eye(1.6f, 80.5f), new Vector3(0, 180, 0), "fp_maingate_south.png"));
            files.Add(FirstPerson(Eye(1.6f, 80.5f), new Vector3(0, 125, 0), "fp_maingate_heunghak.png"));
            files.Add(FirstPerson(Eye(0f, -20f), new Vector3(0, 20, 0), "fp_playground_north.png"));
            files.Add(FirstPerson(Eye(0f, -76f), new Vector3(-5, 180, 0), "fp_library_north.png"));
            files.Add(FirstPerson(new Vector3(-150, 90, 140), new Vector3(25, 135, 0), "aerial_northwest.png", 50));
            files.Add(FirstPerson(Eye(0f, -20f), new Vector3(-25, 20, 0), "fp_playground_sky.png")); // 24단계 구름층 확인
            files.Add(FirstPerson(new Vector3(30, 75, 30), new Vector3(22, 233, 0), "aerial_west_apartments.png", 50)); // 27단계 주변 아파트 창 격자
            // 28단계: 대계단(아래에서 위 끝 쪽), 흥학관 테라스(테라스 위 눈높이, 동쪽 브리지 방향), 브리지 안(호천관 쪽 끝에서 남쪽), 거리뷰 2 자리에서 올려다봄
            files.Add(FirstPerson(Eye(10.5f, 88.2f), new Vector3(-6, 112, 0), "fp_grand_stair.png", 75));
            files.Add(FirstPerson(new Vector3(30f, 11.3f + 1.6f, 66.8f), new Vector3(0, 85, 0), "fp_heunghak_terrace.png", 75, occlusion: false));
            files.Add(FirstPerson(new Vector3(44.2f, 10.65f + 1.6f, 84.3f), new Vector3(3, 180, 0), "fp_bridge_inside.png", 75, occlusion: false));
            files.Add(FirstPerson(new Vector3(44.2f, 11.3f + 1.6f, 69.5f), new Vector3(3, 0, 0), "fp_bridge_north.png", 75, occlusion: false)); // 브리지 안에서 호천관 쪽(문짝은 실내 씬에 있어 이 캡처에는 없음)
            files.Add(FirstPerson(new Vector3(2.0f, 2.1f, 87f), new Vector3(-22, 100, 0), "fp_sv2_lookup.png", 75));
            files.Add(FirstPerson(Eye(4.0f, 70.0f) + Vector3.up * 1.5f, new Vector3(30, 45, 0), "fp_gate_paving.png", 75)); // 28단계 보도 무늬·점자블록·연석 도색
            // 31단계: 지덕관 북문(경사로, 벽을 따라 동쪽으로 내려감, 추정)과 남문(1층과 같은 높이, 보조 출입구)
            files.Add(FirstPerson(Eye(-8.9f, -20.5f), new Vector3(5, 193, 0), "fp_jideok_north_ramp.png", 75));
            files.Add(FirstPerson(Eye(-34.9f, -85.6f), new Vector3(0, 0, 0), "fp_jideok_south_door.png", 75));
            files.Add(FirstPerson(new Vector3(-66.0f, 9.5f + 1.6f, -78.0f), new Vector3(2, 22, 0), "fp_nuri_pilotis.png", 75)); // 28단계 누리관 필로티(P0 e8c5d78)
            files.Add(FirstPerson(Eye(-58.6f, -70.9f), new Vector3(0, 23.5f, 0), "fp_nuri_passage.png", 75)); // 28단계 누리관 필로티 통로 안, 남쪽 입구에서 북쪽(P0 099c097, 거리뷰 3 방향)
            files.Add(FirstPerson(Eye(-68.0f, -75.5f) + Vector3.up * 1.6f, new Vector3(-6, 262, 0), "fp_86gil_poles.png", 75)); // 28단계 86길 전신주·가공선·향군회관·남쪽 보도
            // 28단계 규칙 f: 사람 눈높이(1.6 m) 계단 캡처. 대계단은 fp_grand_stair.
            //  - 문 앞 계단(규칙 b): 계단 아래 끝에서 바깥으로 4 m 물러나 문 쪽을 봄(단 수 많은 순)
            //  - 자료 출입구 계단 obs/seoil_porch(서일관 북쪽 현관 포치 앞): 계단 아래 5 m 북쪽에서 남쪽
            //  - 운동장: 운동장 옹벽(흥학관 남서쪽 ~ 동아리관, 높이차 약 12 m)을 지나는 보행 경로·계단 자료가 없어 계단이 없음 → 운동장 남쪽 끝 높이차 calc/16 아래에서 남쪽, 옹벽은 정문 쪽에서 올려다봄
            foreach (var ap in MakeSchool.EditorTools.Generation.EntranceApproach.All.OrderByDescending(q => q.steps).Take(3))
            {
                var at = ap.foot + ap.dir * 4f; var look = -ap.dir;
                files.Add(FirstPerson(new Vector3(at.x, terrain.SurfaceHeight(at.x, at.y) + 1.6f, at.y), new Vector3(-8, Mathf.Atan2(look.x, look.y) * Mathf.Rad2Deg, 0), $"fp_entr_stair_{ap.code}_{ap.entrance}.png", 75));
            }
            files.Add(FirstPerson(Eye(14.4f, -26.5f), new Vector3(-6, 180, 0), "fp_entr_stair_seoil_porch.png", 75));
            files.Add(FirstPerson(Eye(20.5f, -21.5f), new Vector3(-4, 180, 0), "fp_pitch_south_step.png", 75));
            files.Add(FirstPerson(Eye(-2.0f, 40.0f), new Vector3(-18, 200, 0), "fp_pitch_wall.png", 75));
            // 22단계 건물명 간판: 간판마다 벽 앞 25 m, 간판보다 4 m 아래에서 올려다봄
            foreach (var sg in MakeSchool.EditorTools.Generation.BuildingSigns.Last.Values.OrderBy(x => x.code))
            {
                // 앞에 다른 건물이 있으면 그 앞까지만 물러남(최소 6 m)
                float dist = Physics.Raycast(sg.center + sg.normal * 0.3f, (sg.normal * 25f + Vector3.down * 4f).normalized, out var hit, 25.3f) ? Mathf.Max(6f, hit.distance - 1f) : 25f;
                var eye = sg.center + (sg.normal * 25f + Vector3.down * 4f).normalized * dist;
                files.Add(FirstPerson(eye, Quaternion.LookRotation(sg.center - eye).eulerAngles, $"sign_{sg.code}.png", 40));
            }
            // 같은 정문 남쪽 시점의 춘분 09시·16시
            CampusLighting.SetSun(MakeSchool.Lighting.SunController.Preset.SpringEquinox0900);
            files.Add(FirstPerson(Eye(1.6f, 80.5f), new Vector3(0, 180, 0), "fp_maingate_south_0900.png"));
            CampusLighting.SetSun(MakeSchool.Lighting.SunController.Preset.SpringEquinox1600);
            files.Add(FirstPerson(Eye(1.6f, 80.5f), new Vector3(0, 180, 0), "fp_maingate_south_1600.png"));
            CampusLighting.SetSun(MakeSchool.Lighting.SunController.Preset.SpringEquinox1200);
            ShaderUtil.allowAsyncCompilation = asyncPrev;
            Debug.Log("[MakeSchool] 캡처 저장:\n" + string.Join("\n", files));
            return files;
        }

        /// <summary>내부 씬을 잠깐 열어 1층 로비→복도와 계단실을 찍는다.</summary>
        public static void CaptureInteriors()
        {
            foreach (var kv in MakeSchool.EditorTools.Generation.InteriorGenerator.Last)
            {
                var L = kv.Value; string path = MakeSchool.EditorTools.Generation.InteriorGenerator.ScenePath(kv.Key);
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                float y = L.levels[System.Math.Max(0, L.lobbyFloor)] + 1.6f;
                var (e, dirU) = MakeSchool.EditorTools.Generation.InteriorGenerator.CorridorView(L); // 계단실·원통 밖, 복도가 더 길게 트인 쪽을 봄
                var core = L.cores.Find(q => q.dir > 0) ?? (L.cores.Count > 0 ? L.cores[0] : null);
                DynamicGI.UpdateEnvironment();
                for (int w = 0; w < 2; w++) FirstPerson(new Vector3(e.x, y, e.y), Quaternion.LookRotation(new Vector3(dirU.x, 0, dirU.y)).eulerAngles, "__warmup.png", 70, occlusion: false); // 씬을 막 연 뒤 첫 렌더는 결과가 달라질 수 있어 예열
                File.Delete(Path.Combine(OutDir, "__warmup.png"));
                FirstPerson(new Vector3(e.x, y, e.y), Quaternion.LookRotation(new Vector3(dirU.x, 0, dirU.y)).eulerAngles, $"interior_{kv.Key}_1f_corridor.png", 70, occlusion: false);
                if (core != null)
                {
                    Vector2 p = L.W(core.near - core.dir * 2.5f, core.doorV);
                    FirstPerson(new Vector3(p.x, y, p.y), Quaternion.LookRotation(new Vector3(L.u.x, 0, L.u.y) * core.dir).eulerAngles, $"interior_{kv.Key}_1f_stair.png", 70, occlusion: false);
                }
                // 22단계 가구: 강의실 1장, 도서관 서가 1장 (건물 순서대로 처음 나온 방)
                foreach (var v in MakeSchool.EditorTools.Generation.InteriorFurniture.Views.Where(v => v.code == kv.Key && (v.type == "lecture" || v.type == "stacks")))
                {
                    string file = v.type == "lecture" ? "interior_lecture.png" : "interior_library_stacks.png";
                    if (!_furnitureShots.Add(file)) continue;
                    FirstPerson(v.eye, Quaternion.LookRotation(v.look).eulerAngles, file, 70, occlusion: false);
                    Debug.Log($"[MakeSchool] {file}: {v.code} {v.room}");
                }
                // 27단계 복도 소품: 처음 나온 건물의 소화기함 근처 복도 1장
                foreach (var v in MakeSchool.EditorTools.Generation.CorridorProps.Views.Where(v => v.code == kv.Key))
                {
                    if (!_furnitureShots.Add("interior_corridor_props.png")) continue;
                    FirstPerson(v.eye, Quaternion.LookRotation(v.look).eulerAngles, "interior_corridor_props.png", 70, occlusion: false);
                    Debug.Log($"[MakeSchool] interior_corridor_props.png: {v.code}");
                }
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
            _furnitureShots.Clear();
        }
        static readonly HashSet<string> _furnitureShots = new();

        static Camera TempCamera()
        {
            var go = new GameObject("__capture_cam") { hideFlags = HideFlags.HideAndDontSave };
            var c = go.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.Skybox; c.nearClipPlane = 0.05f; c.farClipPlane = (float)CampusLighting.Cfg()["camera_far_clip_m"];
            CampusLighting.EnablePost(c);
            return c;
        }

        static Texture2D Render(Camera c, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            c.targetTexture = rt;
            MakeSchool.Lighting.SsaoGate.Set(MakeSchool.Lighting.SsaoGate.Indoors(c.transform.position)); // 실행 중처럼 SSAO는 실내에서만
            try { c.Render(); } finally { MakeSchool.Lighting.SsaoGate.Restore(); }
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; c.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }

        public static string TopView(CampusModel m, Rect r, float ppm, string file, bool overlay)
        {
            var c = TempCamera();
            try
            {
                c.orthographic = true;
                c.orthographicSize = r.height * 0.5f;
                c.aspect = r.width / r.height;
                c.transform.position = new Vector3(r.center.x, 400, r.center.y);
                c.transform.rotation = Quaternion.Euler(90, 0, 0); // 화면 위 = 북(+Z), 오른쪽 = 동(+X)
                c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.white;
                int w = Mathf.RoundToInt(r.width * ppm), h = Mathf.RoundToInt(r.height * ppm);
                var tex = Render(c, w, h);
                if (overlay)
                {
                    // 10 m 격자 (옅게), 원점 축
                    for (float x = Mathf.Ceil(r.xMin / 10) * 10; x <= r.xMax; x += 10) Line(tex, r, ppm, new Vector2(x, r.yMin), new Vector2(x, r.yMax), new Color(0, 0, 0, 0.12f), 1);
                    for (float z = Mathf.Ceil(r.yMin / 10) * 10; z <= r.yMax; z += 10) Line(tex, r, ppm, new Vector2(r.xMin, z), new Vector2(r.xMax, z), new Color(0, 0, 0, 0.12f), 1);
                    Line(tex, r, ppm, new Vector2(0, r.yMin), new Vector2(0, r.yMax), new Color(0, 0, 0, 0.4f), 1);
                    Line(tex, r, ppm, new Vector2(r.xMin, 0), new Vector2(r.xMax, 0), new Color(0, 0, 0, 0.4f), 1);
                    foreach (var b in m.buildings)
                    {
                        Poly(tex, r, ppm, b.footprintOsm, OsmColor, 2);
                        Poly(tex, r, ppm, b.footprintCorrected, CorrColor, 2);
                        foreach (var k in b.blocks) Poly(tex, r, ppm, k.Outline(), BlockColor, 1);
                        foreach (var e in b.entrances) Dot(tex, r, ppm, e.pos, e.IsCandidate ? Color.gray : Color.yellow, 4);
                        if (!float.IsNaN(b.marker.x)) Dot(tex, r, ppm, b.marker, Color.magenta, 3);
                    }
                    tex.Apply();
                }
                string path = Path.Combine(OutDir, file);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                return path;
            }
            finally { Object.DestroyImmediate(c.gameObject); }
        }

        public static string FirstPerson(Vector3 pos, Vector3 euler, string file, float fov = 60f, int w = 1920, int h = 1080, bool occlusion = true)
        {
            var c = TempCamera();
            try
            {
                c.useOcclusionCulling = occlusion; // 실내 캡처는 실행 중 실내처럼 끔(InteriorPortal)
                c.fieldOfView = fov; c.transform.position = pos; c.transform.rotation = Quaternion.Euler(euler);
                c.aspect = (float)w / h;
                var tex = Render(c, w, h);
                string path = Path.Combine(OutDir, file);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                return path;
            }
            finally { Object.DestroyImmediate(c.gameObject); }
        }

        // ---- raster helpers
        static Vector2 Px(Rect r, float ppm, Vector2 p) => new((p.x - r.xMin) * ppm, (p.y - r.yMin) * ppm);

        static void Poly(Texture2D t, Rect r, float ppm, List<Vector2> p, Color c, int width)
        {
            if (p == null || p.Count < 2) return;
            for (int i = 0; i < p.Count; i++) Line(t, r, ppm, p[i], p[(i + 1) % p.Count], c, width);
        }

        static void Line(Texture2D t, Rect r, float ppm, Vector2 a, Vector2 b, Color c, int width)
        {
            Vector2 pa = Px(r, ppm, a), pb = Px(r, ppm, b);
            int n = Mathf.CeilToInt((pb - pa).magnitude) + 1;
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = Vector2.Lerp(pa, pb, (float)i / n);
                for (int dx = -(width / 2); dx <= width / 2; dx++)
                    for (int dy = -(width / 2); dy <= width / 2; dy++) Blend(t, (int)p.x + dx, (int)p.y + dy, c);
            }
        }

        static void Dot(Texture2D t, Rect r, float ppm, Vector2 p, Color c, int rad)
        {
            Vector2 q = Px(r, ppm, p);
            for (int dx = -rad; dx <= rad; dx++) for (int dy = -rad; dy <= rad; dy++)
                    if (dx * dx + dy * dy <= rad * rad) Blend(t, (int)q.x + dx, (int)q.y + dy, c);
        }

        static void Blend(Texture2D t, int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= t.width || y >= t.height) return;
            t.SetPixel(x, y, Color.Lerp(t.GetPixel(x, y), new Color(c.r, c.g, c.b, 1), c.a));
        }
    }
}
