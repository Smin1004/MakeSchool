using System.Collections.Generic;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>
    /// 외곽선의 변을 번호가 아니라 양 끝 좌표로 찾는다 (부착 부품, 물린 층 공용).
    /// 방향 차 15° 이하이고 시작이나 끝 모서리 중 하나가 3 m 이내인 변 중, 두 모서리 이동량(각각 최대 3 m)의 합이 가장 작은 것.
    /// 0.25 m 안에서 비기면 모호한 것으로 보고 고르지 않는다.
    /// </summary>
    public static class EdgeFinder
    {
        public const float MaxCornerMove = 3f, MaxAngle = 15f, Tie = 0.25f;

        /// <param name="eitherDirection">true면 (b, a) 순서로 적힌 변도 찾는다.</param>
        /// <param name="moveA">찾은 변의 시작 모서리가 움직인 거리 (eitherDirection으로 뒤집힌 경우 b 기준).</param>
        public static bool TryFind(IList<Vector2> outline, Vector2 a, Vector2 b, bool eitherDirection, out int index, out float moveA, out float moveB, out string error)
        {
            index = -1; moveA = moveB = 0; error = null;
            if ((b - a).magnitude < 0.01f) { error = "기준 변이 비어 있음"; return false; }
            float best = float.MaxValue, second = float.MaxValue;
            for (int i = 0; i < outline.Count; i++)
                for (int r = 0; r < (eitherDirection ? 2 : 1); r++)
                {
                    Vector2 p = r == 0 ? a : b, q = r == 0 ? b : a, u = outline[i], v = outline[(i + 1) % outline.Count];
                    if (Vector2.Angle(v - u, q - p) > MaxAngle) continue;
                    float da = (u - p).magnitude, db = (v - q).magnitude;
                    if (Mathf.Min(da, db) > MaxCornerMove) continue;
                    float s = Mathf.Min(da, MaxCornerMove) + Mathf.Min(db, MaxCornerMove);
                    if (s < best) { second = best; best = s; index = i; moveA = da; moveB = db; }
                    else second = Mathf.Min(second, s);
                }
            if (index < 0) { error = $"맞는 변 없음 (방향 {MaxAngle}° 이하, 모서리 이동 {MaxCornerMove} m 이하)"; return false; }
            if (second - best < Tie) { index = -1; error = "맞는 변이 둘 이상이라 모호함"; return false; }
            return true;
        }
    }
}
