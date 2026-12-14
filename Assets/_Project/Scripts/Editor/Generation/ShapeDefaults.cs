using System.IO;
using MakeSchool.Data;
using Newtonsoft.Json.Linq;

namespace MakeSchool.EditorTools.Generation
{
    /// <summary>shape_defaults.json: 데이터에서 미확보(-1)인 치수에 쓰는 임시값. 실측이 아니다.</summary>
    public static class ShapeDefaults
    {
        static JObject Read() => JObject.Parse(File.ReadAllText(Path.Combine(ProjectPaths.RepoRoot, ProjectPaths.ShapeDefaultsJson)));
        public static float RingThickness => Read()["ring_thickness_m"].Value<float>();
        public static float RecessInset => Read()["recess_inset_m"].Value<float>();
        public static float TerraceInset => Read()["terrace_inset_m"].Value<float>();
        public static float PilotisInset => Read()["pilotis_inset_m"].Value<float>();

        /// <summary>고리 안쪽 반지름. 미확보면 바깥 반지름 − 임시 두께.</summary>
        public static float InnerRadius(BlockSpec k) => k.innerRadius > 0 ? k.innerRadius : UnityEngine.Mathf.Max(k.radius - RingThickness, k.radius * 0.1f);
    }
}
