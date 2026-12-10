using System.Collections.Generic;
using MakeSchool.Data;
using UnityEngine;

namespace MakeSchool.Validation
{
    /// <summary>
    /// 데이터 외곽선 기즈모 오버레이 (에디터 전용 표시, 빌드에는 그리지 않음).
    /// 파랑 = OSM 원본 footprint, 빨강 = VWorld 보정안 footprint_corrected, 초록 = 생성기 입력 blocks.
    /// 위성사진은 라이선스상 임포트하지 않는다. 위성 대조는 브라우저 화면 비교로만.
    /// </summary>
    [ExecuteAlways]
    public class FootprintOverlay : MonoBehaviour
    {
        public TextAsset campusJson;
        public TextAsset vworldJson;
        public bool showOsm = true, showCorrected = true, showBlocks = true, showSurroundings = false, showEntrances = true, showSpots = true;
        [Tooltip("외곽선을 그릴 높이. NaN 대신 이 값 이상이면 각 블록 지붕 높이에 그림")]
        public float drawY = 60f;
        public bool drawAtRoof = true;

        CampusModel _model; int _hash;

        public CampusModel Model
        {
            get
            {
                if (campusJson == null) return null;
                int h = campusJson.text.GetHashCode();
                if (_model == null || h != _hash)
                {
                    try { _model = CampusDataLoader.Load(campusJson.text, vworldJson != null ? vworldJson.text : null); _hash = h; }
                    catch (System.Exception e) { Debug.LogException(e); _model = null; }
                }
                return _model;
            }
        }

#if UNITY_EDITOR
        void OnDrawGizmos()
        {
            var m = Model; if (m == null) return;
            foreach (var b in m.buildings)
            {
                float top = drawY;
                if (drawAtRoof) foreach (var k in b.blocks) top = Mathf.Max(top, k.TopY + 0.5f);
                if (showOsm) Ring(b.footprintOsm, drawAtRoof ? top + 0.2f : drawY, new Color(0.2f, 0.5f, 1f));
                if (showCorrected) Ring(b.footprintCorrected, drawAtRoof ? top + 0.4f : drawY + 0.2f, new Color(1f, 0.25f, 0.2f));
                if (showBlocks) foreach (var k in b.blocks) Ring(k.Outline(), (drawAtRoof ? k.TopY : drawY) + 0.6f, new Color(0.2f, 1f, 0.3f));
                if (showEntrances)
                    foreach (var e in b.entrances)
                    {
                        Gizmos.color = Color.yellow;
                        float y = float.IsNaN(e.groundY) ? b.groundFloorY : e.groundY;
                        Gizmos.DrawWireSphere(new Vector3(e.pos.x, y + 0.5f, e.pos.y), 0.5f);
                        Gizmos.DrawLine(new Vector3(e.pos.x, y, e.pos.y), new Vector3(e.pos.x, y + 3f, e.pos.y));
                    }
                if (!float.IsNaN(b.marker.x))
                {
                    UnityEditor.Handles.Label(new Vector3(b.marker.x, top + 2f, b.marker.y), b.code);
                }
            }
            if (showSurroundings)
                foreach (var s in m.surroundings) Ring(s.footprint, drawY, new Color(0.6f, 0.6f, 0.6f));
            if (showSpots)
            {
                Gizmos.color = new Color(1f, 0.6f, 0f);
                foreach (var s in m.spots)
                {
                    var p = new Vector3(s.pos.x, s.y, s.pos.y);
                    Gizmos.DrawWireCube(p, Vector3.one * 0.6f);
                    UnityEditor.Handles.Label(p + Vector3.up, $"{s.name}\nY {s.y:0.0}");
                }
            }
        }

        static void Ring(List<Vector2> p, float y, Color c)
        {
            if (p == null || p.Count < 2) return;
            Gizmos.color = c;
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count];
                Gizmos.DrawLine(new Vector3(a.x, y, a.y), new Vector3(b.x, y, b.y));
            }
        }
#endif
    }
}
