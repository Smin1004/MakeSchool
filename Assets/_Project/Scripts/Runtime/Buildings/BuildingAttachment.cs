using UnityEngine;

namespace MakeSchool.Buildings
{
    /// <summary>
    /// 손으로 만든 부품(캐노피, 외부 계단, 난간 등)을 생성 건물의 벽에 붙이는 기준점.
    /// 부품은 생성 프리팹 밖의 별도 프리팹이고, 씬의 [Attachments] 아래에 둔다.
    /// 재생성은 이 오브젝트의 위치·회전만 기준점에 맞추고, 지우거나 다른 값을 바꾸지 않는다.
    /// </summary>
    public class BuildingAttachment : MonoBehaviour
    {
        [Tooltip("예: B03_Sejong")] public string building;
        [Tooltip("예: B03_Sejong#174")] public string blockId;
        [Tooltip("1F, 2F, … / B1, B2, … / RF = 지붕 슬래브")] public string floor = "1F";

        [Header("기준을 잡았을 때의 변 (밖에서 봤을 때가 아니라 위에서 볼 때 반시계 순서)")]
        public Vector2 edgeStart;
        public Vector2 edgeEnd;
        [Tooltip("edgeStart에서 변을 따라 잰 거리 m")] public float distance;

        [Header("기준점에서의 차이")]
        [Tooltip("층 바닥에서 위로 m")] public float height;
        [Tooltip("벽에서 바깥으로 m")] public float outward;
        [Tooltip("바깥 방향에서 돌린 각도 (Y축)")] public float yaw;
    }
}
