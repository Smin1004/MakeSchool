using System.Globalization;
using System.Linq;
using System.Text;
using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>지형 자료 점검: SRTM 점 vs 관측만의 보간, 관측점 통과 여부, 관측이 모자란 구역.</summary>
    public static class TerrainReport
    {
        static string F(float v, string fmt = "0.0") => float.IsNaN(v) ? "–" : v.ToString(fmt, CultureInfo.InvariantCulture);

        /// <summary>관측 제어점에서 지형 함수 값이 관측과 다른 최대값 (단 경계 1 m 안 제외).</summary>
        public static float MaxObservedError(TerrainModel t)
        {
            float worst = 0;
            for (int i = 0; i < t.observedCount; i++)
            {
                var c = t.controls[i]; var p = new Vector2(c.x, c.z);
                if (t.platforms.Any(q => Polygon2D.DistanceToEdges(q.poly, p) < 1f)) continue;
                worst = Mathf.Max(worst, Mathf.Abs(t.BaseHeight(c.x, c.z) - c.y));
            }
            return worst;
        }

        public static void Append(StringBuilder sb, CampusModel m, TerrainModel t)
        {
            sb.AppendLine("## 6. 지형 자료: SRTM과 관측");
            sb.AppendLine();
            sb.AppendLine($"- 관측 제어점 {t.observedCount}개에서 지형 함수와 관측의 최대 차: {F(MaxObservedError(t), "0.000")} m (관측을 지나는지 확인. 지형 함수 기준이며 1 m 격자 메시의 보간 차이는 포함하지 않음)");
            sb.AppendLine($"- SRTM 점 {t.demPointsUsed}개 사용. 캠퍼스 경계 안에서는 쓰지 않음");
            sb.AppendLine();
            sb.AppendLine("### 캠퍼스 경계 +30 m 안의 SRTM 점 vs 관측만의 보간");
            sb.AppendLine();
            sb.AppendLine($"대상: 이전 규칙(관측에서 20 m 이상, SRTM에 편차 {F(t.demBias, "+0.0;-0.0")} m 하나를 더함)이 지형에 넣던 점. 관측 보간은 SRTM을 빼고 관측점만으로 만든 TIN의 값이고, \"–\"는 관측점들의 볼록 범위 밖이라 보간값이 없다는 뜻이다.");
            sb.AppendLine();
            sb.AppendLine("| (x, z) | 가장 가까운 관측 m | 이전 SRTM Y | 관측만의 보간 Y | 이전 − 관측 | 지금 원경식 Y | 지금 지형 Y | 지금 SRTM 사용 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var r in t.srtmRows.OrderBy(r => float.IsNaN(r.obsY) ? 999f : r.oldY - r.obsY))
                sb.AppendLine($"| ({F(r.p.x, "0")}, {F(r.p.y, "0")}) | {F(r.nearest)} | {F(r.oldY)} | {F(r.obsY)} | {F(r.oldY - r.obsY, "+0.0;-0.0")} | {F(r.farY)} | {F(t.BaseHeight(r.p.x, r.p.y))} | {(r.used ? "예" : "아니오")} |");
            sb.AppendLine();

            var campus = m.areas.Find(a => a.role == "campus_boundary");
            if (campus == null) return;
            sb.AppendLine("### 관측이 모자란 구역 (캠퍼스 경계 안)");
            sb.AppendLine();
            sb.AppendLine("가장 가까운 관측 제어점까지의 거리(2 m 표본, 건물 안과 운동장 단 제외). 먼 곳의 높이는 관측 사이를 직선으로 이은 값이라 실제 둔덕·옹벽이 빠질 수 있다. 값을 만들어 채우지 않았다.");
            sb.AppendLine();
            Rect b = Polygon2D.Bounds(campus.footprint);
            int total = 0, over10 = 0, over15 = 0; var cells = new System.Collections.Generic.SortedDictionary<(int, int), (int n, float max)>();
            for (float x = b.xMin + 1; x < b.xMax; x += 2)
                for (float z = b.yMin + 1; z < b.yMax; z += 2)
                {
                    var p = new Vector2(x, z);
                    if (!Polygon2D.Contains(campus.footprint, p) || t.TryPlatform(p, out _)) continue;
                    if (m.buildings.Any(q => q.blocks.Any(k => !SupportCheck.IsElevated(q, k) && Polygon2D.Contains(k.Outline(), p)))) continue;
                    float d = float.MaxValue;
                    for (int i = 0; i < t.observedCount; i++) d = Mathf.Min(d, (new Vector2(t.controls[i].x, t.controls[i].z) - p).magnitude);
                    total++;
                    if (d > 10) over10++;
                    if (d <= 15) continue;
                    over15++;
                    var key = (Mathf.FloorToInt(x / 20) * 20, Mathf.FloorToInt(z / 20) * 20);
                    cells.TryGetValue(key, out var v); cells[key] = (v.n + 1, Mathf.Max(v.max, d));
                }
            sb.AppendLine($"- 표본 {total * 4} ㎡ 중 10 m 넘게 떨어진 곳 {over10 * 4} ㎡, 15 m 넘게 떨어진 곳 {over15 * 4} ㎡");
            foreach (var c in cells)
                sb.AppendLine($"- X {c.Key.Item1}…{c.Key.Item1 + 20}, Z {c.Key.Item2}…{c.Key.Item2 + 20}: 15 m 넘는 면적 {c.Value.n * 4} ㎡, 최대 {F(c.Value.max)} m");
            sb.AppendLine();
        }
    }
}
