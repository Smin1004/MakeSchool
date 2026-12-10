using System;
using MakeSchool.Lighting;
using NUnit.Framework;
using UnityEngine;

namespace MakeSchool.Tests
{
    /// <summary>
    /// 태양 위치 계산을 공개된 표와 비교한다.
    /// 비교값 출처: timeanddate.com의 서울 월별 일출·일몰·남중 표
    ///   https://www.timeanddate.com/sun/south-korea/seoul?month=3&amp;year=2026 (6월, 12월도 같은 주소 형식), 2026-12-04 조회.
    ///   표의 시각은 서울 현지 시각(분 단위), 방위는 정수 도, 남중 고도는 0.1도 단위로 적혀 있다.
    /// 표는 서울(캠퍼스에서 약 10 km, 페이지에 좌표는 적혀 있지 않음) 기준이라 캠퍼스 좌표와 위도·경도가 약간 다르다.
    /// 그 차이로 남중 고도는 0.1도 미만, 시각은 1분 안팎 달라질 수 있어 시각 허용 오차를 2분으로 둔다. 각도 허용 오차는 1도.
    /// 일출·일몰은 표준 정의(기하학적 고도 −0.833도, 굴절 34'과 해 반지름 16')로 찾는다.
    /// </summary>
    public class SunPositionTests
    {
        const double Lat = 37.5866911, Lon = 127.0976238;

        static SunPosition.Result At(DateTime kst) => SunPosition.Compute(kst.AddHours(-9), Lat, Lon);

        /// <summary>그날 최고 고도의 시각(KST)과 겉보기 고도.</summary>
        static (DateTime t, double alt) Noon(int m, int d)
        {
            var best = (t: DateTime.MinValue, alt: -90.0);
            for (var t = new DateTime(2026, m, d, 11, 0, 0); t < new DateTime(2026, m, d, 14, 0, 0); t = t.AddSeconds(20))
            {
                double a = At(t).apparentElevation;
                if (a > best.alt) best = (t, a);
            }
            return best;
        }

        /// <summary>기하학적 고도가 −0.833도를 지나는 시각(KST)과 그때 방위. rising이면 오전에서 찾는다.</summary>
        static (DateTime t, double az) Horizon(int m, int d, bool rising)
        {
            var start = new DateTime(2026, m, d, rising ? 3 : 15, 0, 0);
            double prev = At(start).elevation + 0.833;
            for (var t = start.AddSeconds(10); t < start.AddHours(7); t = t.AddSeconds(10))
            {
                double h = At(t).elevation + 0.833;
                if ((prev < 0) != (h < 0)) return (t, At(t).azimuth);
                prev = h;
            }
            Assert.Fail("일출·일몰을 찾지 못함"); return default;
        }

        static void Time(DateTime got, int h, int min, string what) =>
            Assert.LessOrEqual(Math.Abs((got - new DateTime(got.Year, got.Month, got.Day, h, min, 30)).TotalMinutes), 2.0, $"{what}: 계산 {got:HH:mm:ss}, 표 {h:00}:{min:00}");

        // (월, 일, 일출 시:분, 일출 방위, 일몰 시:분, 일몰 방위, 남중 시:분, 남중 고도) — timeanddate.com 표 값
        [TestCase(3, 20, 6, 36, 90, 18, 43, 271, 12, 39, 52.3)]
        [TestCase(3, 21, 6, 34, 89, 18, 44, 271, 12, 39, 52.7)]
        [TestCase(6, 21, 5, 11, 59, 19, 56, 301, 12, 33, 75.9)]
        [TestCase(12, 21, 7, 42, 119, 17, 17, 241, 12, 29, 29.0)]
        public void MatchesPublishedSeoulTable(int m, int d, int rh, int rmin, int raz, int sh, int smin, int saz, int nh, int nmin, double nalt)
        {
            var noon = Noon(m, d);
            Assert.AreEqual(nalt, noon.alt, 1.0, "남중 고도");
            Time(noon.t, nh, nmin, "남중");
            var rise = Horizon(m, d, true); var set = Horizon(m, d, false);
            Assert.AreEqual(raz, rise.az, 1.0, "일출 방위"); Time(rise.t, rh, rmin, "일출");
            Assert.AreEqual(saz, set.az, 1.0, "일몰 방위"); Time(set.t, sh, smin, "일몰");
        }

        [Test]
        public void DirectionFollowsPlusZNorth()
        {
            var noon = At(new DateTime(2026, 3, 20, 12, 39, 0));
            var dir = SunPosition.Direction(noon.apparentElevation, noon.azimuth);
            Assert.Less(dir.z, -0.5f, "한낮의 해는 남쪽(−Z)");
            var morning = At(new DateTime(2026, 3, 20, 9, 0, 0));
            Assert.Greater(SunPosition.Direction(morning.apparentElevation, morning.azimuth).x, 0.3f, "오전의 해는 동쪽(+X)");
        }

        [Test]
        public void ControllerPointsTheLightAwayFromTheSun()
        {
            var go = new GameObject("sun", typeof(Light));
            try
            {
                var s = go.AddComponent<SunController>();
                s.SetPreset(SunController.Preset.WinterSolstice1200);
                Assert.Less(go.transform.forward.y, 0, "빛은 아래로");
                Assert.Greater(go.transform.forward.z, 0, "남쪽 해에서 북쪽으로 비춤");
                Assert.AreEqual(Math.Sin(s.last.apparentElevation * Math.PI / 180), -go.transform.forward.y, 1e-4);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
    }
}
