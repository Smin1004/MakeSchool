using System;
using UnityEngine;

namespace MakeSchool.Lighting
{
    /// <summary>
    /// 날짜·시각에서 태양의 고도와 방위를 계산한다.
    /// 공식: NOAA Global Monitoring Laboratory의 태양 위치 계산식(NOAA Solar Calculator 스프레드시트,
    /// https://gml.noaa.gov/grad/solcalc/calcdetails.html). 이 식은 Jean Meeus, "Astronomical Algorithms"(1991)에 바탕을 둔다.
    /// 대기 굴절 보정도 같은 출처의 근사식을 쓴다. NOAA가 밝힌 정확도는 위도 ±72° 안에서 약 1분(시각) 수준이다.
    /// 방위는 북쪽 0°에서 시계방향(동 90°), 고도는 지평선 0°에서 위쪽 +.
    /// </summary>
    public static class SunPosition
    {
        public struct Result
        {
            /// <summary>굴절 보정 없는 기하학적 고도.</summary>
            public double elevation;
            /// <summary>대기 굴절을 더한 겉보기 고도.</summary>
            public double apparentElevation;
            public double azimuth, declination, equationOfTimeMin;
        }

        static double Rad(double d) => d * Math.PI / 180.0;
        static double Deg(double r) => r * 180.0 / Math.PI;

        /// <param name="utc">UTC 시각 (Kind와 무관하게 UTC로 해석)</param>
        /// <param name="latitude">북위 +</param>
        /// <param name="longitude">동경 +</param>
        public static Result Compute(DateTime utc, double latitude, double longitude)
        {
            double jd = utc.ToOADate() + 2415018.5; // OADate 0 = 1899-12-30 00:00
            double t = (jd - 2451545.0) / 36525.0;

            double l0 = (280.46646 + t * (36000.76983 + t * 0.0003032)) % 360.0;
            double m = 357.52911 + t * (35999.05029 - 0.0001537 * t);
            double e = 0.016708634 - t * (0.000042037 + 0.0000001267 * t);
            double c = Math.Sin(Rad(m)) * (1.914602 - t * (0.004817 + 0.000014 * t))
                     + Math.Sin(Rad(2 * m)) * (0.019993 - 0.000101 * t)
                     + Math.Sin(Rad(3 * m)) * 0.000289;
            double trueLong = l0 + c;
            double omega = 125.04 - 1934.136 * t;
            double lambda = trueLong - 0.00569 - 0.00478 * Math.Sin(Rad(omega));
            double eps0 = 23.0 + (26.0 + (21.448 - t * (46.815 + t * (0.00059 - t * 0.001813))) / 60.0) / 60.0;
            double eps = eps0 + 0.00256 * Math.Cos(Rad(omega));
            double decl = Deg(Math.Asin(Math.Sin(Rad(eps)) * Math.Sin(Rad(lambda))));

            double y = Math.Pow(Math.Tan(Rad(eps / 2)), 2);
            double eot = 4 * Deg(y * Math.Sin(2 * Rad(l0)) - 2 * e * Math.Sin(Rad(m)) + 4 * e * y * Math.Sin(Rad(m)) * Math.Cos(2 * Rad(l0))
                                 - 0.5 * y * y * Math.Sin(4 * Rad(l0)) - 1.25 * e * e * Math.Sin(2 * Rad(m)));

            double minutesUtc = utc.TimeOfDay.TotalMinutes;
            double tst = (minutesUtc + eot + 4 * longitude) % 1440.0;
            if (tst < 0) tst += 1440.0;
            double ha = tst / 4.0 < 0 ? tst / 4.0 + 180 : tst / 4.0 - 180;

            double phi = Rad(latitude), dr = Rad(decl);
            double cosZ = Math.Sin(phi) * Math.Sin(dr) + Math.Cos(phi) * Math.Cos(dr) * Math.Cos(Rad(ha));
            double zen = Deg(Math.Acos(Math.Max(-1, Math.Min(1, cosZ))));
            double elev = 90 - zen;

            double azCos = (Math.Sin(phi) * Math.Cos(Rad(zen)) - Math.Sin(dr)) / (Math.Cos(phi) * Math.Sin(Rad(zen)));
            double azA = Deg(Math.Acos(Math.Max(-1, Math.Min(1, azCos))));
            double az = ha > 0 ? (azA + 180) % 360 : (540 - azA) % 360;

            return new Result { elevation = elev, apparentElevation = elev + Refraction(elev), azimuth = az, declination = decl, equationOfTimeMin = eot };
        }

        /// <summary>대기 굴절 근사 (도). 출처: 위와 같은 NOAA 계산식.</summary>
        public static double Refraction(double h)
        {
            if (h > 85) return 0;
            double tn = Math.Tan(Rad(h)), s;
            if (h > 5) s = 58.1 / tn - 0.07 / Math.Pow(tn, 3) + 0.000086 / Math.Pow(tn, 5);
            else if (h > -0.575) s = 1735 + h * (-518.2 + h * (103.4 + h * (-12.79 + h * 0.711)));
            else s = -20.772 / tn;
            return s / 3600.0;
        }

        /// <summary>태양 쪽을 가리키는 단위 벡터. +X 동, +Y 위, +Z 북.</summary>
        public static Vector3 Direction(double elevationDeg, double azimuthDeg)
        {
            double el = Rad(elevationDeg), az = Rad(azimuthDeg);
            return new Vector3((float)(Math.Cos(el) * Math.Sin(az)), (float)Math.Sin(el), (float)(Math.Cos(el) * Math.Cos(az)));
        }
    }
}
