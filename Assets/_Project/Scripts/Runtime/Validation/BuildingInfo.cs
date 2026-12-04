using System;
using System.Collections.Generic;
using UnityEngine;

namespace MakeSchool.Validation
{
    /// <summary>생성된 외관 프리팹 루트에 붙는 데이터 요약 (검증 라벨·보고용).</summary>
    public class BuildingInfo : MonoBehaviour
    {
        public string code;
        public string displayName;
        public string schema;
        public float groundFloorY;
        public List<BlockInfo> blocks = new();
        /// <summary>지상 블록 외곽선 (x, z). 화면의 건물 이름 표시에 쓴다.</summary>
        public List<Ring> outlines = new();
        [Serializable] public class Ring { public List<Vector2> pts = new(); }
        [TextArea] public string generatedFrom;

        [Serializable]
        public class BlockInfo
        {
            public string id, kind, conf;
            public int floorsAbove, floorsBelow;
            public float groundFloorY, roofSlabY, topY, bottomY, floorHeight;
            public Vector3 labelPos;
        }

#if UNITY_EDITOR
        public static bool showLabels = true;
        void OnDrawGizmos()
        {
            if (!showLabels) return;
            foreach (var b in blocks)
            {
                string t = $"{code}/{b.id}\n지상{b.floorsAbove} 지하{b.floorsBelow} · 층고 {b.floorHeight:0.00}\n1F Y {b.groundFloorY:0.0} (해발 {b.groundFloorY + Geo.CampusGeo.DatumM:0.0})\n최고 Y {b.topY:0.0} (해발 {b.topY + Geo.CampusGeo.DatumM:0.0}) · H {b.topY - b.groundFloorY:0.0}m";
                UnityEditor.Handles.Label(transform.TransformPoint(b.labelPos), t);
            }
        }
#endif
    }
}
