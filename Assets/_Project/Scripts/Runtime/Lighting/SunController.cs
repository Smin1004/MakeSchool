using System;
using UnityEngine;

namespace MakeSchool.Lighting
{
    /// <summary>
    /// 캠퍼스 원점(37.5866911 N, 127.0976238 E)에서 한국 표준시(UTC+9) 날짜·시각의 태양 방향으로 이 Light를 돌린다.
    /// 프리셋 날짜는 춘분·하지·동지 무렵의 날(2026-03-20, 06-21, 12-21)이며, 절기의 정확한 시각을 따로 확인한 것은 아니다.
    /// 해가 지평선 아래면 빛을 끈다.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Light))]
    public class SunController : MonoBehaviour
    {
        public enum Preset { Custom, SpringEquinox0900, SpringEquinox1200, SpringEquinox1600, SummerSolstice1200, WinterSolstice1200 }

        public Preset preset = Preset.SpringEquinox1200;
        public int year = 2026, month = 3, day = 20, hour = 12, minute = 0;
        public double latitude = 37.5866911, longitude = 127.0976238;
        [Tooltip("해가 떠 있을 때 빛 세기")] public float intensity = 1.5f;

        public SunPosition.Result last;

        public static (int m, int d, int h) PresetTime(Preset p) => p switch
        {
            Preset.SpringEquinox0900 => (3, 20, 9),
            Preset.SpringEquinox1200 => (3, 20, 12),
            Preset.SpringEquinox1600 => (3, 20, 16),
            Preset.SummerSolstice1200 => (6, 21, 12),
            Preset.WinterSolstice1200 => (12, 21, 12),
            _ => (0, 0, 0),
        };

        public void SetPreset(Preset p)
        {
            preset = p;
            if (p != Preset.Custom) { var (mm, dd, hh) = PresetTime(p); year = 2026; month = mm; day = dd; hour = hh; minute = 0; }
            Apply();
        }

        void OnEnable() => SetPreset(preset);
        void OnValidate() => SetPreset(preset);

        public void Apply()
        {
            var kst = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
            last = SunPosition.Compute(kst.AddHours(-9), latitude, longitude);
            var dir = SunPosition.Direction(last.apparentElevation, last.azimuth);
            transform.rotation = Quaternion.LookRotation(-dir); // 빛은 해에서 땅 쪽으로
            var light = GetComponent<Light>();
            light.intensity = last.apparentElevation > 0 ? intensity : 0f;
        }
    }
}
