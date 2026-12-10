using UnityEngine;

namespace MakeSchool.Buildings
{
    /// <summary>
    /// 입면 공용 모듈(창호·문·난간·커튼월·캐노피) 인스턴스의 앵커. 생성기가 채우며 손으로 고치지 않는다.
    /// 메시는 Shared/Facade의 공용 메시를 같이 쓰고, 위치는 블록·층·변·변 위 거리로 정해진다.
    /// </summary>
    public class FacadeModule : MonoBehaviour
    {
        /// <summary>window, curtain, door_glass, door_steel, canopy, railing</summary>
        public string kind;
        /// <summary>공용 메시 이름 (Shared/Facade/FacadeModules_Generated.asset 안)</summary>
        public string module;
        public string blockId;
        /// <summary>층 이름 (1, 2, B1 …). 계단 난간은 빈 값</summary>
        public string floor;
        /// <summary>외곽선 변 번호 (-2 = 원통, -1 = 변 없음)</summary>
        public int edge = -1;
        /// <summary>변 시작점에서 모듈 왼쪽 끝까지 거리 (m)</summary>
        public float s;
        public float width, height;
        /// <summary>근거 (관측 면·데이터 문장·가정)</summary>
        [TextArea] public string basis;
    }
}
