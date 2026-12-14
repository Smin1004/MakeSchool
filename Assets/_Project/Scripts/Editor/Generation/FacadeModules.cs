using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MakeSchool.Buildings;
using MakeSchool.Data;
using UnityEditor;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 입면 공용 모듈(P3): 창호(프레임·유리·멀리언), 문(유리문·철문), 난간, 커튼월(멀리언 격자), 출입구 캐노피.
    /// 메시는 크기·분할별로 한 번만 만들어 Shared/Facade/FacadeModules_Generated.asset에 두고 모든 건물이 같이 쓴다.
    /// 로컬 좌표: x = 벽을 따라(0~폭), y = 위(0~높이), z = 벽 바깥쪽(0 = 벽면). 모듈 치수는 facade_defaults.json의 추정(임시)값.
    /// 인스턴스는 LOD0에만 두고 정적 배칭(BatchingStatic)으로 묶는다. 충돌체는 없다.
    /// </summary>
    public static class FacadeModules
    {
        public const string Dir = ProjectPaths.Root + "/Shared/Facade";
        public const string BundlePath = Dir + "/FacadeModules_Generated.asset";
        public const int SubFrame = 0, SubGlass = 1;

        public class Dims
        {
            public float frame, frameDepth, glassOff, liteMax, liteMullion, mullionW, mullionD, doorStile, doorRail,
                canopyDepth, canopyThick, canopySide, canopyGap, railH, railSpacing, railPost, railRail, railInset,
                recess, winFrame, winFrameDepth, sillOut, sillThick, sillSide;
            public static Dims Load()
            {
                var d = FacadeConfig.Defaults; float F(string k) => (float)d[k];
                return new Dims
                {
                    frame = F("frame_m"), frameDepth = F("frame_depth_m"), glassOff = F("glass_offset_m"), liteMax = F("window_lite_max_m"), liteMullion = F("window_mullion_m"),
                    mullionW = F("mullion_width_m"), mullionD = F("mullion_depth_m"), doorStile = F("door_stile_m"), doorRail = F("door_bottom_rail_m"),
                    canopyDepth = F("canopy_depth_m"), canopyThick = F("canopy_thickness_m"), canopySide = F("canopy_side_m"), canopyGap = F("canopy_gap_m"),
                    railH = F("railing_height_m"), railSpacing = F("railing_post_spacing_m"), railPost = F("railing_post_m"), railRail = F("railing_rail_m"), railInset = F("railing_inset_m"),
                    recess = F("window_recess_m"), winFrame = F("window_frame_m"), winFrameDepth = F("window_frame_depth_m"), sillOut = F("window_sill_out_m"), sillThick = F("window_sill_thick_m"), sillSide = F("window_sill_side_m"),
                };
            }
        }

        static GeneratedMeshBundle _bundle;
        static Dictionary<string, Mesh> _assets;
        static readonly HashSet<string> _used = new();
        /// <summary>전체 재생성 밖(테스트 등)에서 새로 만든 공용 메시. DiscardScratch()로 지운다.</summary>
        static readonly List<Mesh> _scratch = new();
        static bool _session;
        public static Dims D => _dims ??= Dims.Load();
        static Dims _dims;
        /// <summary>이번 생성에서 놓은 모듈 수 (종류별)</summary>
        public static readonly Dictionary<string, int> Placed = new();

        /// <summary>전체 재생성 시작. 끝에서 End()가 쓰지 않은 공용 메시를 지운다.</summary>
        public static void Begin() { _session = true; _dims = Dims.Load(); Open(); _used.Clear(); Placed.Clear(); }

        static void Open()
        {
            ProjectPaths.EnsureFolder(Dir);
            _bundle = BuildingGenerator.LoadOrCreateBundle(BundlePath);
            _assets = new Dictionary<string, Mesh>();
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(BundlePath))
                if (o is Mesh m && !_assets.TryAdd(m.name, m)) Object.DestroyImmediate(m, true);
        }

        public static string End()
        {
            if (!_session || _bundle == null) return "";
            int removed = 0;
            foreach (var kv in _assets.ToList()) if (!_used.Contains(kv.Key)) { Object.DestroyImmediate(kv.Value, true); _assets.Remove(kv.Key); removed++; }
            EditorUtility.SetDirty(_bundle); AssetDatabase.SaveAssets(); _session = false;
            return $"입면 공용 모듈: 공용 메시 {_used.Count}개(삼각형 {_assets.Values.Sum(m => m.triangles.Length / 3)}), 인스턴스 " + string.Join(", ", Placed.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}")) + (removed > 0 ? $", 쓰지 않는 메시 {removed}개 지움" : "");
        }

        /// <summary>이름이 같은 공용 메시가 있으면 내용만 바꿔(파일 ID 유지) 쓰고, 없으면 만든다.</summary>
        public static Mesh Get(string name, System.Action<MeshBuilder> build, int subs = 2)
        {
            if (_bundle == null || _assets == null) Open();
            if (_used.Contains(name) && _assets.TryGetValue(name, out var have)) return have;
            var mb = new MeshBuilder(subs); build(mb);
            var tmp = mb.ToMesh(name);
            if (_assets.TryGetValue(name, out var e)) { BuildingGenerator.CopyMesh(tmp, e); Object.DestroyImmediate(tmp); EditorUtility.SetDirty(e); }
            else { AssetDatabase.AddObjectToAsset(tmp, _bundle); _assets[name] = e = tmp; if (!_session) _scratch.Add(tmp); }
            _used.Add(name);
            return e;
        }

        /// <summary>재생성 밖에서 새로 만든 공용 메시를 지운다 (시험 건물이 공용 묶음에 남지 않게).</summary>
        public static void DiscardScratch()
        {
            foreach (var m in _scratch) if (m != null) { _assets?.Remove(m.name); _used.Remove(m.name); Object.DestroyImmediate(m, true); }
            _scratch.Clear();
            if (_bundle != null) { EditorUtility.SetDirty(_bundle); AssetDatabase.SaveAssets(); }
        }

        static string Cm(float v) => Mathf.RoundToInt(v * 100).ToString(CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- 모듈 메시

        /// <summary>창: 바깥 테두리(유리 둘레 밖으로 frame 폭, 벽에서 frameDepth 돌출) + 유리(벽면 + glassOff) + 세로 멀리언(cols−1개). sideFrames=false면 곡면 띠창 조각(위아래 테두리만).</summary>
        public static Mesh Window(float w, float h, int cols, bool sideFrames)
        {
            var d = D;
            return Get($"Window_w{Cm(w)}_h{Cm(h)}_c{cols}{(sideFrames ? "" : "_curve")}", mb =>
            {
                Glass(mb, 0, 0, w, h, d.glassOff);
                float x0 = sideFrames ? -d.frame : 0, x1 = sideFrames ? w + d.frame : w;
                Box(mb, SubFrame, new Vector3(x0, -d.frame, 0), new Vector3(x1, 0, d.frameDepth));
                Box(mb, SubFrame, new Vector3(x0, h, 0), new Vector3(x1, h + d.frame, d.frameDepth));
                if (sideFrames)
                {
                    Box(mb, SubFrame, new Vector3(-d.frame, 0, 0), new Vector3(0, h, d.frameDepth));
                    Box(mb, SubFrame, new Vector3(w, 0, 0), new Vector3(w + d.frame, h, d.frameDepth));
                }
                for (int i = 1; i < cols; i++)
                {
                    float x = w * i / cols;
                    Box(mb, SubFrame, new Vector3(x - d.liteMullion / 2, 0, 0), new Vector3(x + d.liteMullion / 2, h, d.frameDepth * 0.6f));
                }
            });
        }

        /// <summary>
        /// 25단계 들인 창(벽 개구부 안): 원점 = 개구부 안쪽 깊이 recess의 면. 테두리(winFrame 폭, winFrameDepth 두께)는 유리 둘레 밖으로 개구부를 채우고,
        /// 유리는 테두리 두께 가운데, 창턱은 개구부 아래에서 벽면 밖으로 sillOut만큼 나온다. 치수는 facade_defaults의 추정(임시)값.
        /// </summary>
        public static Mesh RecessedWindow(float w, float h, int cols)
        {
            var d = D; float f = d.winFrame, fd = d.winFrameDepth;
            return Get($"WindowR_w{Cm(w)}_h{Cm(h)}_c{cols}_r{Cm(d.recess)}", mb =>
            {
                Glass(mb, 0, 0, w, h, fd * 0.5f);
                Box(mb, SubFrame, new Vector3(-f, -f, 0), new Vector3(w + f, 0, fd));
                Box(mb, SubFrame, new Vector3(-f, h, 0), new Vector3(w + f, h + f, fd));
                Box(mb, SubFrame, new Vector3(-f, 0, 0), new Vector3(0, h, fd));
                Box(mb, SubFrame, new Vector3(w, 0, 0), new Vector3(w + f, h, fd));
                for (int i = 1; i < cols; i++)
                {
                    float x = w * i / cols;
                    Box(mb, SubFrame, new Vector3(x - d.liteMullion / 2, 0, 0), new Vector3(x + d.liteMullion / 2, h, fd * 0.8f));
                }
                // 창턱: 윗면은 개구부 밑면보다 1 cm 위(개구부 밑면과 겹쳐 깜빡이지 않게), 벽 밖으로 sillOut
                Box(mb, SubFrame, new Vector3(-f - d.sillSide, -f - d.sillThick, fd), new Vector3(w + f + d.sillSide, -f + 0.01f, d.recess + d.sillOut));
            });
        }

        /// <summary>커튼월 한 층 한 벽: 유리 + 세로 멀리언 cols+1개 + 층 바닥 가로대. curve면 가로대만(곡면 조각).</summary>
        public static Mesh Curtain(float w, float h, int cols, bool curve)
        {
            var d = D;
            return Get($"Curtain_w{Cm(w)}_h{Cm(h)}_c{cols}{(curve ? "_curve" : "")}", mb =>
            {
                Glass(mb, 0, 0, w, h, d.glassOff);
                Box(mb, SubFrame, new Vector3(0, 0, 0), new Vector3(w, d.mullionW, d.mullionD));
                if (curve) return;
                for (int c = 0; c <= cols; c++)
                {
                    float x = Mathf.Clamp(w * c / cols, d.mullionW / 2, w - d.mullionW / 2);
                    Box(mb, SubFrame, new Vector3(x - d.mullionW / 2, 0, 0), new Vector3(x + d.mullionW / 2, h, d.mullionD));
                }
            });
        }

        /// <summary>출입문(양여닫이): 문틀(옆·위) + 가운데 선대 + 아래 막대. glass면 유리문, 아니면 철문(문짝도 테두리 재질).</summary>
        public static Mesh Door(float w, float h, bool glass)
        {
            var d = D;
            return Get($"Door{(glass ? "Glass" : "Steel")}_w{Cm(w)}_h{Cm(h)}", mb =>
            {
                if (glass) Glass(mb, 0, 0, w, h, d.glassOff);
                else mb.Quad(SubFrame, new Vector3(0, 0, d.glassOff), new Vector3(w, 0, d.glassOff), new Vector3(w, h, d.glassOff), new Vector3(0, h, d.glassOff), Vector3.forward, Vector2.zero, new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h));
                Box(mb, SubFrame, new Vector3(-d.frame, 0, 0), new Vector3(0, h, d.frameDepth));
                Box(mb, SubFrame, new Vector3(w, 0, 0), new Vector3(w + d.frame, h, d.frameDepth));
                Box(mb, SubFrame, new Vector3(-d.frame, h, 0), new Vector3(w + d.frame, h + d.frame, d.frameDepth));
                Box(mb, SubFrame, new Vector3(w / 2 - d.doorStile / 2, 0, 0), new Vector3(w / 2 + d.doorStile / 2, h, d.frameDepth * 0.6f));
                Box(mb, SubFrame, new Vector3(0, 0, 0), new Vector3(w, d.doorRail, d.frameDepth * 0.6f));
            });
        }

        /// <summary>캐노피: 벽에서 depth만큼 나온 판(두께 thick). 원점 = 왼쪽 아래 벽면.</summary>
        public static Mesh Canopy(float w, float depth, float thick) =>
            Get($"Canopy_w{Cm(w)}_d{Cm(depth)}_t{Cm(thick)}", mb => Box(mb, 0, new Vector3(0, 0, 0), new Vector3(w, thick, depth), bottom: true), 1);

        /// <summary>난간: x 0→len 동안 y가 0→rise로 오르는 기둥(간격 railSpacing) + 손스침. 원점 = 시작 끝 바닥.</summary>
        public static Mesh Railing(float len, float rise)
        {
            var d = D;
            return Get($"Railing_l{Cm(len)}_r{Cm(rise)}", mb =>
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(len / d.railSpacing));
                float hp = d.railPost / 2;
                for (int i = 0; i <= n; i++)
                {
                    float x = Mathf.Clamp(len * i / n, hp, len - hp), y = rise * x / len;
                    Box(mb, 0, new Vector3(x - hp, y, -hp), new Vector3(x + hp, y + d.railH, hp), bottom: false, back: true);
                }
                // 손스침: 기울어진 각기둥 (위·아래·양옆)
                float hr = d.railRail / 2;
                Vector3 A(float x, float dy, float z) => new(x, rise * x / len + d.railH + dy, z);
                var sl = new Vector3(len, rise, 0).normalized; var upN = Vector3.Cross(sl, Vector3.forward).normalized; if (upN.y < 0) upN = -upN;
                Q(mb, 0, A(0, hr, -hr), A(0, hr, hr), A(len, hr, hr), A(len, hr, -hr), upN);
                Q(mb, 0, A(0, -hr, hr), A(0, -hr, -hr), A(len, -hr, -hr), A(len, -hr, hr), -upN);
                Q(mb, 0, A(0, -hr, hr), A(len, -hr, hr), A(len, hr, hr), A(0, hr, hr), Vector3.forward);
                Q(mb, 0, A(len, -hr, -hr), A(0, -hr, -hr), A(0, hr, -hr), A(len, hr, -hr), Vector3.back);
            }, 1);
        }

        static void Glass(MeshBuilder mb, float x0, float y0, float x1, float y1, float z) =>
            Q(mb, SubGlass, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), Vector3.forward);

        static void Q(MeshBuilder mb, int s, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) =>
            mb.Quad(s, a, b, c, d, n, new Vector2(a.x + a.z, a.y), new Vector2(b.x + b.z, b.y), new Vector2(c.x + c.z, c.y), new Vector2(d.x + d.z, d.y));

        /// <summary>상자. 벽에 붙는 뒷면(z = min)은 back일 때만, 밑면은 bottom일 때만.</summary>
        static void Box(MeshBuilder mb, int s, Vector3 lo, Vector3 hi, bool bottom = true, bool back = false)
        {
            Vector3 P(int x, int y, int z) => new(x == 0 ? lo.x : hi.x, y == 0 ? lo.y : hi.y, z == 0 ? lo.z : hi.z);
            Q(mb, s, P(0, 0, 1), P(1, 0, 1), P(1, 1, 1), P(0, 1, 1), Vector3.forward);
            Q(mb, s, P(0, 1, 0), P(0, 1, 1), P(1, 1, 1), P(1, 1, 0), Vector3.up);
            Q(mb, s, P(0, 0, 0), P(0, 0, 1), P(0, 1, 1), P(0, 1, 0), Vector3.left);
            Q(mb, s, P(1, 0, 1), P(1, 0, 0), P(1, 1, 0), P(1, 1, 1), Vector3.right);
            if (bottom) Q(mb, s, P(0, 0, 1), P(0, 0, 0), P(1, 0, 0), P(1, 0, 1), Vector3.down);
            if (back) Q(mb, s, P(1, 0, 0), P(0, 0, 0), P(0, 1, 0), P(1, 1, 0), Vector3.back);
        }

        // ---------------------------------------------------------------- 배치

        /// <summary>
        /// 벽(변 a→b, 바깥 법선 n) 위 s0~s1, 높이 y0에 모듈을 놓는다. 벽면은 inset만큼 안으로 들어간 면(물린 층).
        /// origin은 프리팹 루트(월드 좌표), 결과 오브젝트는 parent 아래 로컬 좌표.
        /// </summary>
        public static GameObject PlaceOnWall(Transform parent, Vector3 origin, Mesh mesh, Material[] mats, Vector2 a, Vector2 b, float s0, float s1, float y0, float inset, FacadeModule anchor, string name)
        {
            Vector2 dir = (b - a).normalized, n = Geo.Polygon2D.OutwardNormal(a, b);
            var rot = Quaternion.LookRotation(new Vector3(n.x, 0, n.y), Vector3.up);
            // LookRotation의 로컬 +x가 변 방향과 반대면 s1 쪽 끝에서 시작 (모듈은 좌우 대칭)
            bool fwd = Vector3.Dot(rot * Vector3.right, new Vector3(dir.x, 0, dir.y)) > 0;
            var p = a + dir * (fwd ? s0 : s1) - n * inset;
            return Place(parent, new Vector3(p.x, y0, p.y) - origin, rot, mesh, mats, anchor, name);
        }

        /// <summary>
        /// parent 아래 모듈 인스턴스들을 재질별 하위 메시 하나씩인 메시 하나로 합친다(블록마다 draw call을 재질 수만큼으로 줄임).
        /// 인스턴스 오브젝트는 렌더러만 빼고 남겨 앵커(`FacadeModule`: 블록·층·변·s, 공용 메시 이름)를 그대로 둔다.
        /// </summary>
        public static MeshRenderer Merge(Transform parent, string meshName)
        {
            var filters = parent.GetComponentsInChildren<MeshFilter>(true).Where(f => f.transform != parent && f.sharedMesh != null).ToList();
            var order = new List<Material>(); var groups = new Dictionary<Material, List<CombineInstance>>();
            var toParent = parent.worldToLocalMatrix; int verts = 0;
            foreach (var f in filters)
            {
                var r = f.GetComponent<MeshRenderer>(); var mats = r.sharedMaterials; var m = f.sharedMesh;
                for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                {
                    if (!groups.TryGetValue(mats[s], out var g)) { groups[mats[s]] = g = new List<CombineInstance>(); order.Add(mats[s]); }
                    g.Add(new CombineInstance { mesh = m, subMeshIndex = s, transform = toParent * f.transform.localToWorldMatrix });
                }
                verts += m.vertexCount;
            }
            var fmt = verts > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            var parts = order.Select(mt => { var pm = new Mesh { indexFormat = fmt }; pm.CombineMeshes(groups[mt].ToArray(), true, true); return pm; }).ToList();
            var merged = new Mesh { name = meshName, indexFormat = fmt };
            merged.CombineMeshes(parts.Select(pm => new CombineInstance { mesh = pm, transform = Matrix4x4.identity }).ToArray(), false, false);
            merged.RecalculateBounds();
            foreach (var pm in parts) Object.DestroyImmediate(pm);
            foreach (var f in filters) { Object.DestroyImmediate(f.GetComponent<MeshRenderer>()); Object.DestroyImmediate(f); }
            parent.gameObject.AddComponent<MeshFilter>().sharedMesh = merged;
            var mr = parent.gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterials = order.ToArray();
            GameObjectUtility.SetStaticEditorFlags(parent.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            return mr;
        }

        public static GameObject Place(Transform parent, Vector3 localPos, Quaternion rot, Mesh mesh, Material[] mats, FacadeModule anchor, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localRotation = rot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            // 32단계: 난간은 막는다(이전에는 그리기만 해서 테라스 가장자리를 넘어 떨어지고 다시 못 올라오는 일방통행이 생김). 얇은 상자 충돌체, 높이는 최소 1 m
            if (anchor.kind == "railing")
            {
                var bc = go.AddComponent<BoxCollider>(); var bb = mesh.bounds;
                bc.center = new Vector3(bb.center.x, Mathf.Max(bb.center.y, bb.min.y + 0.5f), bb.center.z);
                bc.size = new Vector3(Mathf.Max(bb.size.x, 0.05f), Mathf.Max(bb.size.y, 1f), Mathf.Max(bb.size.z, 0.08f));
            }
            var fm = go.AddComponent<FacadeModule>();
            fm.kind = anchor.kind; fm.module = mesh.name; fm.blockId = anchor.blockId; fm.floor = anchor.floor; fm.edge = anchor.edge; fm.s = anchor.s; fm.width = anchor.width; fm.height = anchor.height; fm.basis = anchor.basis;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            Placed[anchor.kind] = Placed.TryGetValue(anchor.kind, out int c) ? c + 1 : 1;
            return go;
        }
    }
}
