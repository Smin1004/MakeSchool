using System.Collections.Generic;
using MakeSchool.Geo;
using MakeSchool.Interiors;
using MakeSchool.Player;
using MakeSchool.Validation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MakeSchool.UI
{
    /// <summary>
    /// 탐방 화면 표시: 건물 근처나 실내에서 건물 이름(데이터의 공식 명칭), 실내에서는 층도. M 키로 미니맵(데이터 외곽선) 토글.
    /// </summary>
    public class ExplorationHUD : MonoBehaviour
    {
        public MinimapData minimap;
        [Tooltip("건물 외곽선에서 이 거리 안이면 이름을 띄움 (m)")] public float nearDistance = 8f;
        public bool showMap;
        public string Label { get; private set; } = "";

        BuildingInfo[] _buildings;
        Texture2D _arrow;

        void Start() => _buildings = FindObjectsByType<BuildingInfo>(FindObjectsSortMode.None);

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) showMap = !showMap;
            Label = Compute(transform.position);
        }

        /// <summary>위치 p에서 띄울 글: 실내면 "이름 · 층", 근처면 "이름", 아니면 "".</summary>
        public string Compute(Vector3 p)
        {
            foreach (var portal in FindObjectsByType<InteriorPortal>(FindObjectsSortMode.None))
                if (portal.inside && portal.levels.Count > 0)
                {
                    int f = 0;
                    for (int i = 0; i < portal.levels.Count; i++) if (portal.levels[i] <= p.y + 0.5f) f = i;
                    return $"{portal.displayName} · {FloorText(portal.floorNames[f])}";
                }
            if (_buildings == null) _buildings = FindObjectsByType<BuildingInfo>(FindObjectsSortMode.None);
            string best = ""; float bd = nearDistance; var q = new Vector2(p.x, p.z);
            foreach (var b in _buildings)
                foreach (var r in b.outlines)
                {
                    if (r.pts.Count < 3) continue;
                    float d = Polygon2D.Contains(r.pts, q) ? 0 : Polygon2D.DistanceToEdges(r.pts, q);
                    if (d <= bd) { bd = d; best = b.displayName; }
                }
            return best;
        }

        public static string FloorText(string name) => name.StartsWith("B") ? $"지하 {name.Substring(1)}층" : $"{name}층";

        void OnGUI()
        {
            var style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            if (!string.IsNullOrEmpty(Label)) GUI.Box(new Rect(Screen.width / 2 - 180, 20, 360, 44), Label, style);
            var hint = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            GUI.Label(new Rect(16, Screen.height - 30, 600, 24), "WASD 이동 · Shift 달리기 · E 문 열기 · M 지도", hint);
            if (!showMap || minimap == null || minimap.texture == null) return;
            float size = Mathf.Min(Screen.height * 0.6f, 520), x0 = Screen.width - size - 16, y0 = 16;
            float h = size * minimap.world.height / minimap.world.width;
            GUI.DrawTexture(new Rect(x0, y0, size, h), minimap.texture);
            var uv = minimap.ToUV(new Vector2(transform.position.x, transform.position.z));
            var at = new Vector2(x0 + uv.x * size, y0 + (1 - uv.y) * h);
            if (_arrow == null) _arrow = Arrow();
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(transform.eulerAngles.y, at); // 화면 위 = 북, 시계방향 = 방위
            GUI.DrawTexture(new Rect(at.x - 10, at.y - 10, 20, 20), _arrow);
            GUI.matrix = m;
        }

        static Texture2D Arrow()
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    // 위(북)를 가리키는 삼각형. 텍스처 y는 아래에서 위
                    float fy = y / 31f, half = (fy) * 0.5f;
                    bool inside = Mathf.Abs(x / 31f - 0.5f) <= (1 - fy) * 0.45f && fy > 0.05f;
                    t.SetPixel(x, y, inside ? new Color(0.9f, 0.15f, 0.1f, 1) : new Color(0, 0, 0, 0));
                }
            t.Apply();
            return t;
        }
    }
}
