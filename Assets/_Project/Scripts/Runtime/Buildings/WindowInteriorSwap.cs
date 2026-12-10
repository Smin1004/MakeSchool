using UnityEngine;

namespace MakeSchool.Buildings
{
    /// <summary>
    /// 24단계: 건물 외관 프리팹의 창 유리를 "가짜 실내(interior mapping)" 재질로 둔다.
    /// 그 건물의 실내 씬이 로드되면(InteriorStreamer) 원래 유리 재질로 되돌리고, 내리면 다시 가짜 실내로 바꾼다.
    /// </summary>
    public class WindowInteriorSwap : MonoBehaviour
    {
        public string code;
        public Material[] fake = new Material[0], plain = new Material[0];

        public void ShowReal(bool real)
        {
            var from = real ? fake : plain; var to = real ? plain : fake;
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < m.Length; i++)
                {
                    int k = System.Array.IndexOf(from, m[i]);
                    if (k >= 0) { m[i] = to[k]; changed = true; }
                }
                if (changed) r.sharedMaterials = m;
            }
        }

        public static void Set(string code, bool real)
        {
            foreach (var s in FindObjectsByType<WindowInteriorSwap>(FindObjectsSortMode.None))
                if (s.code == code) s.ShowReal(real);
        }
    }
}
