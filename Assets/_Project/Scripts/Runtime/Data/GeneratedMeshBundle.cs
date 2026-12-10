using UnityEngine;

namespace MakeSchool.Data
{
    /// <summary>생성기가 만든 메시들을 하위 에셋으로 담는 컨테이너 (재생성 시 GUID 유지).</summary>
    public class GeneratedMeshBundle : ScriptableObject
    {
        [TextArea] public string generatorNote;
    }
}
