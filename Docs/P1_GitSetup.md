# Git 설정 (P1) — LFS와 Unity Smart Merge

`.gitattributes`는 저장소에 들어 있지만, **merge 드라이버와 LFS 훅은 각 PC의 로컬 git 설정**이라 클론할 때마다 한 번 해야 합니다.

## 1. Git LFS

```powershell
git lfs install --local
```

- 대상: 이미지(png, jpg, tga, psd, tif, exr, hdr, webp …), 3D(fbx, obj, glb …), 오디오·영상(wav, mp3, ogg, mp4 …), 폰트, `LightingData.asset`. 목록은 `.gitattributes`.
- 예외: `Reference/*.webp`는 P0에서 일반 blob으로 커밋되었으므로 LFS 대상에서 뺐습니다.
- 확인: `git check-attr -a Assets/foo.png` → `filter: lfs`.

## 2. UnityYAMLMerge (Smart Merge)

`.gitattributes`가 `*.unity`, `*.prefab`, `*.asset`, `*.mat`, `*.meta` 등에 `merge=unityyamlmerge`를 지정합니다. 드라이버를 등록하지 않으면 git은 일반 텍스트 병합으로 대체합니다.

리포지토리 루트에서 (Unity 6000.0.66f2 기본 설치 경로 기준):

```powershell
git config --local merge.unityyamlmerge.name "Unity SmartMerge (UnityYAMLMerge)"
```

```powershell
git config --local merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.0.66f2/Editor/Data/Tools/UnityYAMLMerge.exe' merge -h -p --force %O %B %A %A"
```

```powershell
git config --local merge.unityyamlmerge.recursive binary
```

- `%O` 공통 조상, `%B` 상대 브랜치, `%A` 현재 브랜치(결과도 여기에 씀).
- 자동 병합이 안 되는 충돌은 파일에 충돌 표식이 남습니다. 씬 충돌은 4장 소유 규칙(씬은 한 번에 한 워커)으로 피하는 것이 원칙입니다.
- 에디터 버전을 바꾸면 경로의 버전 폴더도 바꿔야 합니다.

## 3. Unity 에디터 쪽 설정 (이미 프로젝트에 저장됨)

- Asset Serialization: **Force Text** (`ProjectSettings/EditorSettings.asset`의 `m_SerializationMode: 2`)
- Version Control Mode: Visible Meta Files
