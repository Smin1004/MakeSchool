using System;
using System.Collections.Generic;
using UnityEngine;

namespace MakeSchool.Data
{
    /// <summary>검증 도구가 만든 정문 → 목적지 격자 경로 (walk_routes.json). 보행 테스트 입력.</summary>
    [Serializable]
    public class WalkRoutes
    {
        public List<Route> routes = new();

        [Serializable]
        public class Route
        {
            public string name;
            public float gapToTarget;            // 마지막 칸에서 목적지까지 수평 거리
            public List<Vector2> points = new(); // (x, z)
        }
    }
}
