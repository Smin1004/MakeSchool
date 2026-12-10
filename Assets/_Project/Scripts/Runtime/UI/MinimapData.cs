using UnityEngine;

namespace MakeSchool.UI
{
    /// <summary>미니맵: 데이터 외곽선으로 그린 텍스처(위 = 북)와 그 텍스처가 덮는 월드 범위 (x, z).</summary>
    public class MinimapData : ScriptableObject
    {
        public Texture2D texture;
        public Rect world;

        /// <summary>월드 (x, z) → 텍스처 안 0~1 좌표 (u 오른쪽 = 동, v 위 = 북).</summary>
        public Vector2 ToUV(Vector2 xz) => new((xz.x - world.xMin) / world.width, (xz.y - world.yMin) / world.height);
    }
}
