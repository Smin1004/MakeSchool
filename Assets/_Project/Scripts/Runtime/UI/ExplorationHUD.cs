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

        /// <summary>32단계: 왼쪽 아래 조작키 안내(항상 표시). FirstPersonController·Interactor·이 HUD의 실제 키와 같게.</summary>
        public static readonly (string key, string what)[] Controls =
        {
            ("W A S D", "걷기"), ("Shift", "달리기"), ("마우스", "둘러보기 (화면 클릭: 마우스 잡기)"), ("Space", "점프"),
            ("E", "문 열기·닫기"), ("M", "지도 켜기·끄기"), ("F", "비행 켜기·끄기 (비행 중 E 위 · Q 아래)"), ("Esc", "마우스 풀기"), ("Alt+F4", "끝내기"),
        };

        Texture2D _panel;
        GUIStyle _nameStyle, _keyStyle, _textStyle;

        /// <summary>화면 높이 1080 기준 배율(작은 창에서도 비율 유지, 최소 0.75).</summary>
        static float Scale => Mathf.Max(0.75f, Screen.height / 1080f);

        void Styles()
        {
            if (_panel == null) { _panel = new Texture2D(1, 1); _panel.SetPixel(0, 0, Color.white); _panel.Apply(); }
            float s = Scale;
            _nameStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _nameStyle.fontSize = Mathf.RoundToInt(34 * s); _nameStyle.normal.textColor = Color.white;
            _keyStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            _keyStyle.fontSize = Mathf.RoundToInt(15 * s); _keyStyle.normal.textColor = new Color(1f, 0.86f, 0.45f);
            _textStyle ??= new GUIStyle(GUI.skin.label);
            _textStyle.fontSize = Mathf.RoundToInt(15 * s); _textStyle.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
        }

        /// <summary>반투명 어두운 바탕(어느 배경에서도 글자가 읽히게).</summary>
        void Panel(Rect r, float alpha)
        {
            var c = GUI.color; GUI.color = new Color(0.05f, 0.06f, 0.08f, alpha); GUI.DrawTexture(r, _panel); GUI.color = c;
        }

        /// <summary>건물 이름 상자(화면 위 가운데). 글자 폭에 맞춘 반투명 바탕.</summary>
        public Rect NameRect(string label)
        {
            Styles(); float s = Scale; var size = _nameStyle.CalcSize(new GUIContent(label));
            float w = size.x + 48 * s, h = size.y + 18 * s;
            return new Rect(Screen.width / 2f - w / 2, 18 * s, w, h);
        }

        /// <summary>한 줄 높이: 한글·영문이 든 글자의 실제 높이(GUIStyle 여백 포함). lineHeight만 쓰면 한글 아래가 잘림.</summary>
        float Line() => Mathf.Ceil(Mathf.Max(_textStyle.CalcSize(new GUIContent("가Ay(")).y, _keyStyle.CalcSize(new GUIContent("가Ay(")).y)) + 2 * Scale;

        /// <summary>조작키 상자(왼쪽 아래). 이름 상자(위 가운데)·지도(오른쪽 위)와 겹치지 않음.</summary>
        public Rect ControlsRect()
        {
            Styles(); float s = Scale, line = Line(), kw = 0, tw = 0;
            foreach (var (k, t) in Controls) { kw = Mathf.Max(kw, _keyStyle.CalcSize(new GUIContent(k)).x); tw = Mathf.Max(tw, _textStyle.CalcSize(new GUIContent(t)).x); }
            float w = kw + tw + 34 * s, h = line * Controls.Length + 16 * s;
            return new Rect(14 * s, Screen.height - h - 14 * s, w, h);
        }

        void OnGUI()
        {
            Styles(); float s = Scale;
            if (!string.IsNullOrEmpty(Label))
            {
                var r = NameRect(Label); Panel(r, 0.62f);
                var sh = new Rect(r.x + 2, r.y + 2, r.width, r.height); var c = _nameStyle.normal.textColor;
                _nameStyle.normal.textColor = new Color(0, 0, 0, 0.8f); GUI.Label(sh, Label, _nameStyle); _nameStyle.normal.textColor = c; // 그림자
                GUI.Label(r, Label, _nameStyle);
            }
            {
                var r = ControlsRect(); Panel(r, 0.55f);
                float line = Line(), kw = 0;
                foreach (var (k, _) in Controls) kw = Mathf.Max(kw, _keyStyle.CalcSize(new GUIContent(k)).x);
                for (int i = 0; i < Controls.Length; i++)
                {
                    float y = r.y + 8 * s + i * line;
                    GUI.Label(new Rect(r.x + 12 * s, y, kw + 4, line), Controls[i].key, _keyStyle);
                    GUI.Label(new Rect(r.x + 22 * s + kw, y, r.width - kw - 26 * s, line), Controls[i].what, _textStyle);
                }
            }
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
