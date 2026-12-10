using UnityEngine;

namespace MakeSchool.Geo
{
    /// <summary>
    /// 캠퍼스 좌표계 (브레인 확정, 2026-12-02).
    /// 원점 37.5866911 N, 127.0976238 E · +X 동, +Y 위, +Z 북 · 1u = 1m · Y = 해발 − 40.0.
    /// 위경도 ↔ 로컬 변환은 Reference/README.md의 식 하나만 쓴다 (국소 접평면, 등장방형).
    /// </summary>
    public static class CampusGeo
    {
        public const double OriginLat = 37.5866911;
        public const double OriginLon = 127.0976238;
        /// <summary>m / deg lon at lat0 (N·cos(lat0)·π/180)</summary>
        public const double KX = 88323.1143;
        /// <summary>m / deg lat at lat0 (M·π/180)</summary>
        public const double KZ = 110988.6703;
        /// <summary>프로젝트 기준고도: Y = 해발(m) − DatumM.</summary>
        public const float DatumM = 40.0f;

        public static Vector2 LatLonToXZ(double lat, double lon)
            => new Vector2((float)((lon - OriginLon) * KX), (float)((lat - OriginLat) * KZ));

        public static void XZToLatLon(Vector2 xz, out double lat, out double lon)
        {
            lon = OriginLon + xz.x / KX;
            lat = OriginLat + xz.y / KZ;
        }

        public static float ElevToY(float elevM) => elevM - DatumM;
        public static float YToElev(float y) => y + DatumM;

        /// <summary>(x,z) 평면 점을 Unity 월드 좌표로.</summary>
        public static Vector3 XZ(Vector2 p, float y) => new Vector3(p.x, y, p.y);
    }
}
