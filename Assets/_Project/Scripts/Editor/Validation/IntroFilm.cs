using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>
    /// 소개 영상(1920×1080, 30 fps, H.264) → Builds/Video/campus_intro.mp4 (git 제외). 프레임마다 시간을 1/30초씩 나아가며 렌더하므로 끊김이 없다.
    /// 소리·조작키 HUD는 넣지 않는다. 씬과 프리팹은 저장하지 않는다. 카메라 자리와 길이만 정한 값이고, 장면은 지금 모델 그대로다.
    /// 배치: -buildTarget Win64 -executeMethod MakeSchool.EditorTools.Validation.IntroFilm.Stills (장면마다 정지 화면) 또는 .Render
    /// </summary>
    public static class IntroFilm
    {
        const int W = 1920, H = 1080, Fps = 30;
        const float Cross = 0.5f, FadeInOut = 1f, Eye = 1.7f;
        static string OutDir => Path.Combine(ProjectPaths.RepoRoot, "Builds", "Video");

        /// <summary>카메라 열쇠 자리. y: 걷기 장면이면 바닥에서 눈높이를 더해 쓰므로 무시하고, 상공 장면이면 절대 높이.</summary>
        struct Key { public Vector3 p; public float pitch, yaw; public Key(float x, float y, float z, float pitch, float yaw) { p = new Vector3(x, y, z); this.pitch = pitch; this.yaw = yaw; } }

        class Shot
        {
            public string name; public float from, to, fov; public bool walk; public float startY; public Key[] keys; public string[] text; public bool title;
            public Vector3? lookAt; // 있으면 늘 이 점을 본다(상공 장면)
            public float[] ground; // 걷기 장면의 바닥 높이(경로를 따라 고르게 편 값)
        }

        static Shot[] Shots() => new[]
        {
            new Shot { name = "1_aerial", from = 0, to = 7, fov = 45, lookAt = new Vector3(5, 8, 0), title = true, text = new[] { "서일대학교 캠퍼스", "Unity로 만든 3D 캠퍼스" },
                keys = new[] { new Key(-165, 105, 120, 0, 0), new Key(-135, 108, 152, 0, 0), new Key(-98, 111, 178, 0, 0), new Key(-55, 114, 196, 0, 0) } },
            new Shot { name = "2_gate", from = 7, to = 14, fov = 65, walk = true, startY = 0.5f, text = new[] { "정문" },
                keys = new[] { new Key(8.5f, 0, 91, -2, 203), new Key(5.5f, 0, 84, -2, 201), new Key(2.3f, 0, 76.5f, -2, 199) } },
            new Shot { name = "3_stair", from = 14, to = 20, fov = 65, walk = true, startY = 0.5f, text = new[] { "대계단" },
                keys = new[] { new Key(8.2f, 0, 89.3f, -9, 113), new Key(12.8f, 0, 87.3f, -10, 113), new Key(19.5f, 0, 84.5f, -8, 113), new Key(25.5f, 0, 81.9f, -4, 110) } },
            new Shot { name = "4_bridge", from = 20, to = 28, fov = 70, walk = true, startY = 12.7f, text = new[] { "호천관 – 흥학관 브리지와 휴게 테라스" },
                keys = new[] { new Key(44.2f, 0, 78, 0, 181), new Key(44.2f, 0, 73.5f, 0, 190), new Key(44.2f, 0, 68.7f, 0, 212), new Key(43.3f, 0, 66.4f, 0, 226), new Key(41, 0, 65.9f, 0, 241), new Key(38, 0, 66, 0, 258), new Key(35.5f, 0, 66.3f, 0, 267) } },
            new Shot { name = "5_field", from = 28, to = 35, fov = 60, walk = true, startY = 12.2f, text = new[] { "운동장과 세종관" },
                keys = new[] { new Key(12, 0, -10, -3, 8), new Key(14.5f, 0, -5, -4, 30), new Key(18, 0, -1, -5, 55) } },
            new Shot { name = "6_piloti", from = 35, to = 40, fov = 70, walk = true, startY = 11.5f, text = new[] { "누리관 필로티" },
                keys = new[] { new Key(-59.4f, 0, -72.8f, -1, 23), new Key(-57.2f, 0, -67.7f, -1, 23), new Key(-55, 0, -62.6f, -1, 23) } },
            new Shot { name = "7_library", from = 40, to = 45, fov = 60, walk = true, startY = 15.7f, text = new[] { "도서관" },
                keys = new[] { new Key(-6, 0, -56, -8, 168), new Key(-5.2f, 0, -59, -18, 169), new Key(-4.5f, 0, -62, -30, 169) } },
            new Shot { name = "8_out", from = 45, to = 52, fov = 45, lookAt = new Vector3(5, 8, 0),
                text = new[] { "공개 자료와 사진을 바탕으로 만든 비상업 과제입니다.", "일부 치수와 모습은 추정입니다." },
                keys = new[] { new Key(-20, 62, 135, 0, 0), new Key(-32, 80, 165, 0, 0), new Key(-44, 98, 192, 0, 0), new Key(-58, 116, 222, 0, 0) } },
        };

        // ------------------------------------------------------------------ 카메라

        static float Ease(float u) { u = Mathf.Clamp01(u); const float a = 0.22f; float v = 1 / (1 - a); return u < a ? v * u * u / (2 * a) : u > 1 - a ? 1 - v * (1 - u) * (1 - u) / (2 * a) : v * (u - a / 2); }
        static float Cr(float a, float b, float c, float d, float t) => 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

        static Key At(Shot s, float u)
        {
            var k = s.keys; int n = k.Length - 1;
            // 열쇠 사이 거리에 비례해 시간을 나눠 걷는 빠르기를 고르게 한다
            var len = new float[n + 1]; for (int i = 1; i <= n; i++) len[i] = len[i - 1] + Mathf.Max(0.01f, Vector3.Distance(k[i].p, k[i - 1].p));
            float d = Mathf.Clamp01(u) * len[n]; int j = 0; while (j < n - 1 && d > len[j + 1]) j++;
            float t = (d - len[j]) / (len[j + 1] - len[j]);
            Key A = j > 0 ? k[j - 1] : Mirror(k[0], k[1]), B = k[j], C = k[j + 1], D = j + 2 <= n ? k[j + 2] : Mirror(k[n], k[n - 1]);
            return new Key(Cr(A.p.x, B.p.x, C.p.x, D.p.x, t), Cr(A.p.y, B.p.y, C.p.y, D.p.y, t), Cr(A.p.z, B.p.z, C.p.z, D.p.z, t), Cr(A.pitch, B.pitch, C.pitch, D.pitch, t), Cr(A.yaw, B.yaw, C.yaw, D.yaw, t));
        }
        static Key Mirror(Key a, Key b) => new(2 * a.p.x - b.p.x, 2 * a.p.y - b.p.y, 2 * a.p.z - b.p.z, 2 * a.pitch - b.pitch, 2 * a.yaw - b.yaw);

        /// <summary>경로를 따라 바닥을 내려 쏘아 재고, 계단 턱이 출렁이지 않게 앞뒤로 고르게 편다.</summary>
        static void Ground(Shot s)
        {
            const int n = 240; var raw = new float[n + 1]; float prev = s.startY;
            for (int i = 0; i <= n; i++)
            {
                var p = At(s, i / (float)n).p;
                if (!Physics.Raycast(new Vector3(p.x, prev + 1.2f, p.z), Vector3.down, out var hit, 40f)) throw new Exception($"[소개 영상] {s.name}: 바닥 없음 ({p.x:0.0}, {p.z:0.0})");
                raw[i] = prev = hit.point.y;
            }
            s.ground = new float[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float sum = 0, w = 0; for (int j = -18; j <= 18; j++) { float g = Mathf.Exp(-j * j / 100f); sum += g * raw[Mathf.Clamp(i + j, 0, n)]; w += g; }
                s.ground[i] = sum / w;
            }
            Debug.Log($"[소개 영상] {s.name}: 바닥 Y {raw[0]:0.00} → {raw[n]:0.00} (최저 {raw.Min():0.00}, 최고 {raw.Max():0.00})");
        }

        static void Place(Camera c, Shot s, float time)
        {
            // 교차 전환 동안에도 카메라가 멈추지 않도록 앞뒤 반씩 넓힌 구간을 쓴다
            float a = s.from - Cross / 2, b = s.to + Cross / 2, u = Ease((time - a) / (b - a)); var k = At(s, u); var p = k.p;
            if (s.walk) { float g = u * (s.ground.Length - 1); int i = Mathf.Min((int)g, s.ground.Length - 2); p.y = Mathf.Lerp(s.ground[i], s.ground[i + 1], g - i) + Eye; }
            c.fieldOfView = s.fov; c.transform.position = p;
            c.transform.rotation = s.lookAt is Vector3 at ? Quaternion.LookRotation(at - p) : Quaternion.Euler(k.pitch, k.yaw, 0);
        }

        /// <summary>카메라가 지나는 길에 막힌 것이 있는지 본다(충돌체 기준). 화면으로 보는 확인을 대신하지는 않는다.</summary>
        static void CheckPath(Camera c, Shot s)
        {
            var bad = new SortedDictionary<string, int>(); Vector3? last = null; Quaternion turn = default; float fastest = 0;
            for (float t = s.from - Cross / 2; t <= s.to + Cross / 2; t += 1f / Fps)
            {
                Place(c, s, t); var p = c.transform.position;
                foreach (var h in Physics.OverlapSphere(p, 0.35f)) { bad.TryGetValue(h.name, out int n); bad[h.name] = n + 1; }
                if (last is Vector3 q && Physics.Linecast(q, p, out var hit)) { string k = "지나감:" + hit.collider.name; bad.TryGetValue(k, out int n); bad[k] = n + 1; }
                if (last != null) fastest = Mathf.Max(fastest, Quaternion.Angle(turn, c.transform.rotation) * Fps);
                last = p; turn = c.transform.rotation;
            }
            Debug.Log($"[소개 영상] {s.name}: 막힘 " + (bad.Count == 0 ? "없음" : string.Join(", ", bad.Select(x => $"{x.Key}×{x.Value}"))) + $", 가장 빠른 회전 {fastest:0}도/초");
        }

        static (Camera cam, Shot[] shots, bool async) Open()
        {
            EditorSceneManager.OpenScene(ProjectPaths.CampusScene, OpenSceneMode.Single);
            bool async = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
            QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "PC"), true);
            CampusLighting.SetSun(MakeSchool.Lighting.SunController.Preset.SpringEquinox1200);
            MakeSchool.Lighting.SsaoGate.Set(false); // 실행 중처럼 밖에서는 끔
            Physics.SyncTransforms();
            var go = new GameObject("__film_cam") { hideFlags = HideFlags.HideAndDontSave }; var c = go.AddComponent<Camera>();
            c.enabled = false; c.clearFlags = CameraClearFlags.Skybox; c.nearClipPlane = 0.05f; c.farClipPlane = (float)CampusLighting.Cfg()["camera_far_clip_m"]; c.aspect = (float)W / H; c.useOcclusionCulling = false;
            CampusLighting.EnablePost(c);
            var shots = Shots(); foreach (var s in shots) { if (s.walk) Ground(s); CheckPath(c, s); }
            return (c, shots, async);
        }

        static void Close(Camera c, bool async) { MakeSchool.Lighting.SsaoGate.Restore(); ShaderUtil.allowAsyncCompilation = async; UnityEngine.Object.DestroyImmediate(c.gameObject); }

        /// <summary>두 배 크기로 그려 줄인다(가장자리·먼 창틀이 덜 반짝이게).</summary>
        static Color32[] Frame(Camera c, int w, int h, Texture2D buf)
        {
            var big = RenderTexture.GetTemporary(w * 2, h * 2, 24, RenderTextureFormat.ARGB32); var small = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            c.targetTexture = big; c.Render(); c.targetTexture = null; big.filterMode = FilterMode.Bilinear; Graphics.Blit(big, small);
            var prev = RenderTexture.active; RenderTexture.active = small; buf.ReadPixels(new Rect(0, 0, w, h), 0, 0); RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(big); RenderTexture.ReleaseTemporary(small);
            return buf.GetPixels32();
        }

        // ------------------------------------------------------------------ 자막

        class Overlay { public int x, y, w, h; public Color32[] px; }

        /// <summary>왼쪽 아래 자막 상자(반투명 어두운 바탕 + 흰 글자)를 그림 하나로 만든다. 화면을 넘으면 실패시킨다.</summary>
        static Overlay Caption(Shot s)
        {
            var lines = s.text.Select((t, i) => (t, px: s.title ? (i == 0 ? 92 : 44) : s.text.Length > 1 ? 46 : 56, bold: !s.title || i == 0)).Select(l => Line(l.t, l.px, l.bold)).ToList();
            const int padX = 40, padY = 26, gap = 18, margin = 72;
            int w = lines.Max(l => l.w) + padX * 2, h = lines.Sum(l => l.h) + gap * (lines.Count - 1) + padY * 2;
            if (margin + w > W - margin || margin + h > H - margin) throw new Exception($"[소개 영상] 자막이 화면을 넘음: {s.text[0]} ({w}×{h})");
            var o = new Overlay { x = margin, y = margin, w = w, h = h, px = Enumerable.Repeat(new Color32(13, 16, 22, 158), w * h).ToArray() };
            int top = h - padY;
            foreach (var l in lines)
            {
                for (int y = 0; y < l.h; y++) for (int x = 0; x < l.w; x++)
                {
                    float a = l.a[y * l.w + x]; if (a <= 0) continue; int i = (top - l.h + y) * w + padX + x; var b = o.px[i]; float ba = b.a / 255f, oa = a + ba * (1 - a);
                    byte M(byte v) => (byte)Mathf.RoundToInt((250 * a + v * ba * (1 - a)) / oa);
                    o.px[i] = new Color32(M(b.r), M(b.g), M(b.b), (byte)Mathf.RoundToInt(oa * 255));
                }
                top -= l.h + gap;
            }
            Debug.Log($"[소개 영상] {s.name}: 자막 상자 {w}×{h}"); return o;
        }

        /// <summary>내장 글꼴(에디터에서는 한글을 OS 글꼴로 그림)의 한 줄을 덮임 값으로 그린다.</summary>
        static (int w, int h, float[] a) Line(string text, int px, bool bold)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var style = bold ? FontStyle.Bold : FontStyle.Normal;
            font.RequestCharactersInTexture(text, px, style); var src = font.material.mainTexture;
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); Graphics.Blit(src, rt);
            var prev = RenderTexture.active; RenderTexture.active = rt; var full = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true); full.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); full.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            var p = full.GetPixels(); bool useA = p.Max(c => c.a) > 0.5f && p.Min(c => c.a) < 0.1f;
            var ci = text.Select(ch => font.GetCharacterInfo(ch, out var i, px, style) ? i : throw new Exception($"[소개 영상] 글꼴에 '{ch}' 없음")).ToList();
            int w = ci.Sum(i => i.advance) + 4, hi = ci.Max(i => i.maxY), lo = ci.Min(i => i.minY), h = hi - lo; var a = new float[w * h]; int pen = 0;
            foreach (var i in ci)
            {
                int gw = i.maxX - i.minX, gh = i.maxY - i.minY;
                for (int y = 0; y < gh; y++) for (int x = 0; x < gw; x++)
                {
                    float u = (x + 0.5f) / gw, v = (y + 0.5f) / gh; var uv = Vector2.Lerp(Vector2.Lerp(i.uvBottomLeft, i.uvBottomRight, u), Vector2.Lerp(i.uvTopLeft, i.uvTopRight, u), v);
                    var q = full.GetPixelBilinear(uv.x, uv.y); int tx = pen + i.minX + x, ty = i.minY - lo + y; if (tx >= 0 && tx < w) a[ty * w + tx] = Mathf.Max(a[ty * w + tx], Mathf.Clamp01(useA ? q.a : q.r));
                }
                pen += i.advance;
            }
            UnityEngine.Object.DestroyImmediate(full); return (w, h, a);
        }

        /// <summary>자막을 얹는다(strength 0~1). 화면 크기가 다르면(정지 화면) 줄여 얹는다.</summary>
        static void Put(Color32[] f, int w, int h, Overlay o, float strength)
        {
            if (strength <= 0) return; float k = w / (float)W;
            for (int y = 0; y < (int)(o.h * k); y++) for (int x = 0; x < (int)(o.w * k); x++)
            {
                var c = o.px[Mathf.Min(o.h - 1, (int)(y / k)) * o.w + Mathf.Min(o.w - 1, (int)(x / k))]; int i = ((int)(o.y * k) + y) * w + (int)(o.x * k) + x;
                f[i] = Color32.Lerp(f[i], new Color32(c.r, c.g, c.b, 255), c.a / 255f * strength);
            }
        }

        static float CaptionAlpha(Shot s, float t)
        {
            // 장면이 다 바뀐 뒤 나타나고, 다음 전환 전에 사라진다
            float a = s.from + (s.from == 0 ? 0.8f : Cross / 2), b = s.to - (s.to >= 52 ? FadeInOut : Cross / 2);
            return Mathf.Clamp01(Mathf.Min((t - a) / 0.4f, (b - t) / 0.4f));
        }

        // ------------------------------------------------------------------ 실행

        /// <summary>장면마다 시작·가운데·끝(사이 포함 5장)을 640×360으로 한 줄씩 모은 시트를 저장한다.</summary>
        public static void Stills()
        {
            var (c, shots, async) = Open(); const int w = 640, h = 360, n = 5; var buf = new Texture2D(w, h, TextureFormat.RGBA32, false); Directory.CreateDirectory(OutDir);
            try
            {
                for (int part = 0; part < 4; part++)
                {
                    var sheet = new Texture2D(w * n / 2 + w / 2, h * 4, TextureFormat.RGBA32, false); // 장면 둘: 장면마다 3+2장
                    for (int r = 0; r < 2; r++)
                    {
                        var s = shots[part * 2 + r]; var o = Caption(s);
                        for (int i = 0; i < n; i++)
                        {
                            float t = Mathf.Lerp(s.from, s.to, i / (n - 1f)); Place(c, s, t); if (i == 0) for (int q = 0; q < 2; q++) Frame(c, w, h, buf);
                            var f = Frame(c, w, h, buf); Put(f, w, h, o, i == 2 ? 1 : 0);
                            sheet.SetPixels32(i % 3 * w, h * 4 - h * (r * 2 + i / 3 + 1), w, h, f);
                        }
                    }
                    File.WriteAllBytes(Path.Combine(OutDir, $"stills_{part + 1}.png"), sheet.EncodeToPNG());
                }
            }
            finally { Close(c, async); }
        }

        [MenuItem("MakeSchool/검증/소개 영상 만들기 (Builds/Video)", priority = 65)]
        public static void Render()
        {
            var (c, shots, async) = Open(); Directory.CreateDirectory(OutDir); string file = Path.Combine(OutDir, "campus_intro.mp4"), tmp = Path.Combine(OutDir, "campus_intro.part.mp4"); if (File.Exists(tmp)) File.Delete(tmp);
            var buf = new Texture2D(W, H, TextureFormat.RGBA32, false); var caps = shots.Select(Caption).ToArray(); int total = Mathf.RoundToInt(shots.Last().to * Fps), warmed = -1; var sw = System.Diagnostics.Stopwatch.StartNew();
            var video = new VideoTrackEncoderAttributes(new H264EncoderAttributes { gopSize = Fps * 2, numConsecutiveBFrames = 2, profile = VideoEncodingProfile.H264High })
            { frameRate = new MediaRational(Fps), width = W, height = H, targetBitRate = 12000000 };
            try
            {
                using (var enc = new MediaEncoder(tmp, video))
                    for (int i = 0; i < total; i++)
                    {
                        float t = i / (float)Fps; int k = Array.FindIndex(shots, s => t < s.to); int other = -1; float mix = 0; // 전환: 경계 앞뒤 0.25초
                        if (k + 1 < shots.Length && t > shots[k].to - Cross / 2) { other = k + 1; mix = (t - (shots[k].to - Cross / 2)) / Cross; }
                        else if (k > 0 && t < shots[k].from + Cross / 2) { other = k; k--; mix = (t - (shots[k].to - Cross / 2)) / Cross; }
                        int newest = Mathf.Max(k, other); if (newest > warmed) { Place(c, shots[newest], t); for (int q = 0; q < 2; q++) Frame(c, W, H, buf); warmed = newest; } // 새 장면 첫 렌더 예열
                        Place(c, shots[k], t); var f = Frame(c, W, H, buf); Put(f, W, H, caps[k], CaptionAlpha(shots[k], t));
                        if (other >= 0)
                        {
                            Place(c, shots[other], t); var g = Frame(c, W, H, buf); Put(g, W, H, caps[other], CaptionAlpha(shots[other], t)); mix = Mathf.SmoothStep(0, 1, mix);
                            for (int j = 0; j < f.Length; j++) f[j] = Color32.Lerp(f[j], g[j], mix);
                        }
                        float light = Mathf.SmoothStep(0, 1, Mathf.Min(t / FadeInOut, (total - 1 - i) / (float)Fps / FadeInOut));
                        if (light < 1) for (int j = 0; j < f.Length; j++) f[j] = Color32.Lerp(new Color32(0, 0, 0, 255), f[j], light);
                        buf.SetPixels32(f); if (!enc.AddFrame(buf)) throw new Exception($"[소개 영상] 프레임 {i} 추가 실패");
                        if (i % 150 == 0) Debug.Log($"[소개 영상] {i}/{total} 프레임, {sw.Elapsed.TotalSeconds:0}초");
                    }
                if (File.Exists(file)) File.Delete(file); File.Move(tmp, file);
                Debug.Log($"[소개 영상] 완성 {file}, {total / (float)Fps:0.0}초, {new FileInfo(file).Length / 1048576f:0.0} MB, 렌더 {sw.Elapsed.TotalMinutes:0.0}분");
            }
            finally { Close(c, async); }
        }
    }
}
