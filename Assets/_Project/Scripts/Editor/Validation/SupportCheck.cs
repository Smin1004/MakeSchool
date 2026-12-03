using System.Collections.Generic;
using System.Linq;
using MakeSchool.Data;
using MakeSchool.EditorTools.Generation;
using MakeSchool.Geo;
using UnityEngine;

namespace MakeSchool.EditorTools.Validation
{
    /// <summary>
    /// "지지 블록 없는 옥탑" 검사. 지면이 아니라 다른 블록 위에 서는 블록(rooftop 등)의 외곽선이
    /// 아래 몸통 외곽선으로 얼마나 덮이는지 잰다. 덮이지 않으면 몸통에 구멍이 있다는 뜻이므로 데이터를 고쳐야 하며,
    /// 생성기는 이를 벽 연장 등으로 가리지 않는다.
    /// </summary>
    public static class SupportCheck
    {
        public const float MinCoverage = 0.95f;
        const float SampleStep = 0.5f;
        const float LevelTolerance = 0.15f;

        public class Entry
        {
            public string building, block, kind, supportedBy;
            public float areaM2, coverage;      // coverage 0~1
            public bool supportedByMissing;     // supported_by가 가리키는 블록이 없음
            /// <summary>옥탑 1층 Y − 지지 블록 지붕 슬래브 Y. 양수면 떠 있고 음수면 파묻힘. 지지 블록이 없으면 NaN.</summary>
            public float levelGap = float.NaN;
            public bool LevelOk => Mathf.Abs(levelGap) <= LevelTolerance;
            public bool Ok => coverage >= MinCoverage && !supportedByMissing && LevelOk;
            public override string ToString() =>
                $"지지 부족: {building}/{block} ({kind}) 면적 {areaM2:0} ㎡ 중 {coverage * 100f:0}%만 아래 블록이 받침"
                + (supportedByMissing ? $", supported_by '{supportedBy}' 블록 없음" : "")
                + (LevelOk ? "" : float.IsNaN(levelGap) ? ", 지지 블록을 찾지 못함" : $", 1층 Y와 지지 슬래브 차 {levelGap:+0.00;-0.00} m");
        }

        /// <summary>1층이 건물 1층보다 1 m 넘게 높고 지하가 없으면 '올라선' 블록으로 본다.</summary>
        public static bool IsElevated(BuildingSpec b, BlockSpec k) =>
            k.kind == "rooftop" || (k.floorsBelow == 0 && k.groundFloorY > b.groundFloorY + 1f);

        /// <summary>블록의 몸통이 p를 덮는가. 고리의 빈 안쪽은 덮지 않는다.</summary>
        public static bool Covers(BlockSpec k, Vector2 p) => Polygon2D.Contains(Polygon2D.Clean(k.Outline()), p)
            && !(k.IsRing && (p - k.center).magnitude < ShapeDefaults.InnerRadius(k));

        /// <summary>k를 실제로 받칠 수 있는 블록: 자기 바닥까지 올라오고 지면부터 서 있는 것 (옥탑 위 옥탑도 허용).</summary>
        public static List<BlockSpec> Supporters(BuildingSpec b, BlockSpec k)
        {
            if (!string.IsNullOrEmpty(k.supportedBy))
            {
                var s = b.blocks.Find(o => o.id == k.supportedBy);
                return s == null ? new List<BlockSpec>() : new List<BlockSpec> { s };
            }
            return b.blocks.Where(o => o != k && o.groundFloorY < k.groundFloorY - 0.5f
                && Mathf.Abs(o.RoofSlabY - k.groundFloorY) <= LevelTolerance).ToList();
        }

        public static List<Entry> Run(CampusModel m)
        {
            var res = new List<Entry>();
            foreach (var b in m.buildings)
                foreach (var k in b.blocks)
                {
                    if (!IsElevated(b, k)) continue;
                    var poly = Polygon2D.Clean(k.Outline());
                    if (poly.Count < 3) continue;
                    var supBlocks = Supporters(b, k);
                    Rect r = Polygon2D.Bounds(poly);
                    int total = 0, hit = 0;
                    for (float x = r.xMin + SampleStep * 0.5f; x < r.xMax; x += SampleStep)
                        for (float z = r.yMin + SampleStep * 0.5f; z < r.yMax; z += SampleStep)
                        {
                            var p = new Vector2(x, z);
                            if (!Covers(k, p)) continue;
                            total++;
                            if (supBlocks.Any(s => Covers(s, p))) hit++;
                        }
                    res.Add(new Entry
                    {
                        building = b.code, block = k.id, kind = k.kind, supportedBy = k.supportedBy,
                        areaM2 = Polygon2D.Area(poly) - (k.IsRing ? Polygon2D.Area(Polygon2D.Circle(k.center, ShapeDefaults.InnerRadius(k), poly.Count)) : 0), coverage = total > 0 ? (float)hit / total : 0f,
                        levelGap = supBlocks.Count > 0 ? k.groundFloorY - supBlocks.OrderBy(o => Mathf.Abs(o.RoofSlabY - k.groundFloorY)).First().RoofSlabY : float.NaN,
                        supportedByMissing = !string.IsNullOrEmpty(k.supportedBy) && b.blocks.Find(o => o.id == k.supportedBy) == null,
                    });
                }
            return res;
        }
    }
}
