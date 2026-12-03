using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using MakeSchool.Buildings;
using MakeSchool.Data;
using MakeSchool.Geo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// BuildingAttachment를 현재 데이터의 벽에 맞춘다. 변은 번호가 아니라 기준을 잡았을 때의 양 끝 좌표로 찾는다.
    ///  - 후보: 같은 block_id의 외곽선에서 방향 차 15° 이하이고, 시작 모서리나 끝 모서리가 원래 자리에서 3 m 이하인 변
    ///  - 고르기: 두 모서리 이동량(각각 최대 3 m로 자름)의 합이 가장 작은 변. 0.25 m 안에서 비기면 모호한 것으로 보고 옮기지 않음
    ///  - 위치: 더 적게 움직인 모서리에서 잰 거리를 유지. 변 밖이면 못 찾은 것으로 봄
    /// 못 찾으면 부품은 그 자리에 두고 경고만 남긴다. 저장된 기준은 바꾸지 않으므로 데이터를 되돌리면 부품도 정확히 돌아온다.
    /// </summary>
    public static class AttachmentSync
    {
        public const string RootName = "[Attachments]";
        public const float MaxCornerMove = 3f, MaxAngle = 15f, Tie = 0.25f;

        public struct Anchor { public Vector3 pos; public Quaternion rot; public Vector2 a, b; public float cornerMove; }

        /// <summary>기준점을 찾는다. 실패하면 이유를 error에 쓴다.</summary>
        public static bool TryResolve(BuildingAttachment t, CampusModel m, out Anchor r, out string error)
        {
            r = default;
            var bd = m.Find(t.building);
            if (bd == null) { error = $"건물 '{t.building}' 없음"; return false; }
            var k = bd.blocks.Find(x => x.id == t.blockId);
            if (k == null) { error = bd.heldBlocks.Exists(x => x.id == t.blockId) ? $"블록 '{t.blockId}'가 보류(hold) 상태" : $"블록 '{t.blockId}' 없음"; return false; }
            if (!TryFloorY(k, t.floor, out float y)) { error = $"층 '{t.floor}' 없음 (지상 {k.floorsAbove}, 지하 {k.floorsBelow})"; return false; }
            if ((t.edgeEnd - t.edgeStart).magnitude < 0.01f) { error = "기준 변이 비어 있음"; return false; }

            var o = Polygon2D.Clean(k.Outline());
            var found = new List<(float score, Vector2 a, Vector2 b)>();
            for (int i = 0; i < o.Count; i++)
            {
                Vector2 a = o[i], b = o[(i + 1) % o.Count];
                if (Vector2.Angle(b - a, t.edgeEnd - t.edgeStart) > MaxAngle) continue;
                float da = (a - t.edgeStart).magnitude, db = (b - t.edgeEnd).magnitude;
                if (Mathf.Min(da, db) > MaxCornerMove) continue;
                found.Add((Mathf.Min(da, MaxCornerMove) + Mathf.Min(db, MaxCornerMove), a, b));
            }
            if (found.Count == 0) { error = $"맞는 변 없음 (방향 {MaxAngle}° 이하, 모서리 이동 {MaxCornerMove} m 이하)"; return false; }
            found.Sort((x, z) => x.score.CompareTo(z.score));
            if (found.Count > 1 && found[1].score - found[0].score < Tie) { error = "맞는 변이 둘 이상이라 모호함"; return false; }

            var e = found[0];
            float len = (e.b - e.a).magnitude, moveA = (e.a - t.edgeStart).magnitude, moveB = (e.b - t.edgeEnd).magnitude;
            float s = moveA <= moveB ? t.distance : len - ((t.edgeEnd - t.edgeStart).magnitude - t.distance);
            if (s < -0.01f || s > len + 0.01f) { error = $"변이 짧아져 거리 {s:0.0} m가 변(길이 {len:0.0} m) 밖"; return false; }
            Vector2 n = Polygon2D.OutwardNormal(e.a, e.b), p = e.a + (e.b - e.a) / len * s + n * t.outward;
            r = new Anchor
            {
                pos = new Vector3(p.x, y + t.height, p.y), rot = Quaternion.LookRotation(new Vector3(n.x, 0, n.y)) * Quaternion.Euler(0, t.yaw, 0),
                a = e.a, b = e.b, cornerMove = Mathf.Min(moveA, moveB),
            };
            error = null;
            return true;
        }

        public static bool TryFloorY(BlockSpec k, string floor, out float y)
        {
            y = 0;
            if (string.IsNullOrEmpty(floor)) return false;
            if (floor == "RF") { y = k.RoofSlabY; return true; }
            bool below = floor[0] == 'B';
            if (!int.TryParse(below ? floor.Substring(1) : floor.TrimEnd('F'), NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < 1) return false;
            if (n > (below ? k.floorsBelow : k.floorsAbove)) return false;
            y = k.FloorLevels()[below ? k.floorsBelow - n : k.floorsBelow + n - 1];
            return true;
        }

        /// <summary>부품들을 기준점에 맞추고 로그를 돌려준다. 위치가 이미 같으면 건드리지 않는다.</summary>
        public static List<string> Sync(IEnumerable<BuildingAttachment> items, CampusModel m)
        {
            var log = new List<string>();
            foreach (var t in items)
            {
                if (!TryResolve(t, m, out var r, out string error))
                {
                    string w = $"경고: 부품 '{t.name}' ({t.blockId} {t.floor}) 기준점을 못 찾음: {error}. 부품은 지우지 않고 그 자리에 둠";
                    log.Add(w); Debug.LogWarning("[MakeSchool] " + w, t);
                    continue;
                }
                float move = (t.transform.position - r.pos).magnitude;
                if (move < 1e-3f && Quaternion.Angle(t.transform.rotation, r.rot) < 0.05f) continue;
                t.transform.SetPositionAndRotation(r.pos, r.rot);
                EditorUtility.SetDirty(t.transform);
                log.Add($"부품 '{t.name}' ({t.blockId} {t.floor}): {move:0.00} m 옮김 (기준을 잡은 뒤 모서리 이동 {r.cornerMove:0.00} m)");
            }
            return log;
        }

        public static BuildingAttachment[] InOpenScene() => Object.FindObjectsByType<BuildingAttachment>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .OrderBy(t => t.building).ThenBy(t => t.blockId).ThenBy(t => t.name, System.StringComparer.Ordinal).ToArray();

        /// <summary>지금 놓인 자리에서 가장 가까운 벽을 기준으로 기록한다. blockId가 있으면 그 블록 안에서만 찾는다.</summary>
        public static void Capture(BuildingAttachment t, CampusModel m)
        {
            var bd = m.Find(t.building) ?? throw new System.InvalidOperationException($"건물 '{t.building}' 없음");
            Vector3 w = t.transform.position; var p = new Vector2(w.x, w.z);
            float best = float.MaxValue; BlockSpec bk = null; Vector2 ba = default, bb = default;
            foreach (var k in bd.blocks)
            {
                if (!string.IsNullOrEmpty(t.blockId) ? k.id != t.blockId : w.y < k.BottomY - 0.5f || w.y > k.TopY + 0.5f) continue;
                var o = Polygon2D.Clean(k.Outline());
                for (int i = 0; i < o.Count; i++)
                {
                    float d = Polygon2D.DistanceToSegment(p, o[i], o[(i + 1) % o.Count]);
                    if (d < best) { best = d; bk = k; ba = o[i]; bb = o[(i + 1) % o.Count]; }
                }
            }
            if (bk == null) throw new System.InvalidOperationException($"'{t.building}'에서 '{t.name}'에 맞는 블록을 찾지 못함");
            t.blockId = bk.id; t.edgeStart = ba; t.edgeEnd = bb;
            Vector2 dir = (bb - ba).normalized, n = Polygon2D.OutwardNormal(ba, bb);
            t.distance = Mathf.Clamp(Vector2.Dot(p - ba, dir), 0, (bb - ba).magnitude);
            t.outward = Vector2.Dot(p - ba, n);
            t.floor = bk.floorsBelow > 0 ? "B" + bk.floorsBelow : "1F";
            for (int f = bk.floorsBelow; f >= 1; f--) if (TryFloorY(bk, "B" + f, out float y) && y <= w.y + 0.01f) t.floor = "B" + f;
            for (int f = 1; f <= bk.floorsAbove; f++) if (TryFloorY(bk, f + "F", out float y) && y <= w.y + 0.01f) t.floor = f + "F";
            if (bk.RoofSlabY <= w.y + 0.01f) t.floor = "RF";
            TryFloorY(bk, t.floor, out float fy);
            t.height = w.y - fy;
            t.yaw = Mathf.DeltaAngle(Quaternion.LookRotation(new Vector3(n.x, 0, n.y)).eulerAngles.y, t.transform.eulerAngles.y);
            // 계산한 자리로 바로 확정해(반올림 차이 제거) 데이터를 바꿨다 되돌려도 씬 파일이 같게 한다
            if (TryResolve(t, m, out var r, out _)) t.transform.SetPositionAndRotation(r.pos, r.rot);
            EditorUtility.SetDirty(t);
        }

        [MenuItem("MakeSchool/부품/선택한 부품의 기준점 잡기 (지금 위치)", priority = 50)]
        static void CaptureSelected()
        {
            var m = CampusMenu.LoadModel();
            foreach (var go in Selection.gameObjects)
                if (go.TryGetComponent<BuildingAttachment>(out var t))
                {
                    Undo.RecordObject(t, "부품 기준점"); Capture(t, m);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                    EditorSceneManager.MarkSceneDirty(go.scene);
                    Debug.Log($"[MakeSchool] {t.name}: {t.blockId} {t.floor}, 변 {t.edgeStart}→{t.edgeEnd}, 거리 {t.distance:0.00}", t);
                }
        }

        [MenuItem("MakeSchool/부품/모든 부품을 기준점에 맞추기", priority = 51)]
        static void SyncMenu()
        {
            var log = Sync(InOpenScene(), CampusMenu.LoadModel());
            EditorSceneManager.MarkAllScenesDirty();
            Debug.Log("[MakeSchool] 부품 맞추기\n" + string.Join("\n", log));
        }

        public static void Append(StringBuilder sb, CampusModel m)
        {
            sb.AppendLine("## 8. 부착 부품");
            sb.AppendLine();
            var items = InOpenScene();
            if (items.Length == 0) { sb.AppendLine("씬에 부착 부품이 없습니다."); sb.AppendLine(); return; }
            sb.AppendLine("| 부품 | 블록 | 층 | 상태 |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var t in items)
                sb.AppendLine($"| {t.name} | {t.blockId} | {t.floor} | {(TryResolve(t, m, out var r, out string e) ? $"기준점 찾음 (모서리 이동 {r.cornerMove.ToString("0.00", CultureInfo.InvariantCulture)} m)" : "**못 찾음**: " + e)} |");
            sb.AppendLine();
        }
    }
}
