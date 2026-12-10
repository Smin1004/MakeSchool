# 표면 텍스처 출처와 라이선스

- 출처는 ambientCG(https://ambientcg.com)만 썼다. 모두 **CC0 1.0 Universal**(퍼블릭 도메인 헌정, https://docs.ambientcg.com/license/)이다.
- 받은 날짜: 2026-12-09(23단계 2종과 25단계 6종은 2026-12-10). 해상도: 1K(1024×1024) JPG. 23단계 압축 파일(Bark012 10.3 MB, ScatteredLeaves007 7.8 MB)과 25단계 압축 파일(Plaster001 7.4 MB, Bricks105 4.8 MB, Tiles010 4.3 MB, Metal027 6.3 MB, OfficeCeiling001 7.2 MB, Tiles043 6.3 MB)도 같은 방식으로 저장소 밖에서 풀고 두 장만 옮겼다(압축 안에 실행 파일·스크립트 없음, `.blend`는 열지 않음).
- 받은 압축 파일(`<id>_1K-JPG.zip`)은 저장소 밖 빈 폴더에 따로 풀었다. 압축 파일에는 이미지(jpg·png) 말고 `.blend`·`.usdc`·`.mtlx`·`.tres`(재질·장면 파일)가 있었다. 실행 파일(.exe 등)이나 스크립트 파일은 없었다. `.blend`는 안에 스크립트를 담을 수 있는 형식이라 열지 않았고, **색(`_Color.jpg`)과 OpenGL 노멀(`_NormalGL.jpg`) 이미지 두 장만** 이 폴더로 옮겼다.
- 색은 텍스처 원색을 쓰지 않는다. 생성기(`SurfaceTextures`)가 받은 색 이미지에서 밝기만 남긴 무채색 이미지(`<id>_1K_Luminance.png`, 파생물, 같은 CC0)를 만들고, 그 평균을 재질의 지정 색(입면은 `material_palette.json`, 바닥은 그레이박스 대표색)에 맞춰 틴트한다. 어디에 붙이는지는 `Data/texture_defaults.json`.
- 이미지 파일은 Git LFS로 관리한다(`.gitattributes`의 `*.jpg`).

| 에셋 id | 재질 종류 | 출처 URL | 라이선스 | 받은 날짜 | 쓴 파일 |
|---|---|---|---|---|---|
| Asphalt031 | 아스팔트(도로) | https://ambientcg.com/view?id=Asphalt031 | CC0 1.0 | 2026-12-09 | `Asphalt031_1K-JPG_Color.jpg`, `Asphalt031_1K-JPG_NormalGL.jpg` |
| PavingStones152 | 보도블록(보도) | https://ambientcg.com/view?id=PavingStones152 | CC0 1.0 | 2026-12-09 | `PavingStones152_1K-JPG_Color.jpg`, `PavingStones152_1K-JPG_NormalGL.jpg` |
| Grass004 | 잔디(대운동장) | https://ambientcg.com/view?id=Grass004 | CC0 1.0 | 2026-12-09 | `Grass004_1K-JPG_Color.jpg`, `Grass004_1K-JPG_NormalGL.jpg` |
| Ground037 | 흙·풀 섞인 땅(지형) | https://ambientcg.com/view?id=Ground037 | CC0 1.0 | 2026-12-09 | `Ground037_1K-JPG_Color.jpg`, `Ground037_1K-JPG_NormalGL.jpg` |
| Concrete034 | 노출 콘크리트(옹벽, 노출콘크리트 입면) | https://ambientcg.com/view?id=Concrete034 | CC0 1.0 | 2026-12-09 | `Concrete034_1K-JPG_Color.jpg`, `Concrete034_1K-JPG_NormalGL.jpg` |
| Tiles143 | 석재(석재풍 패널·벽 입면) | https://ambientcg.com/view?id=Tiles143 | CC0 1.0 | 2026-12-09 | `Tiles143_1K-JPG_Color.jpg`, `Tiles143_1K-JPG_NormalGL.jpg` |
| Bark012 | 나무 줄기·가지 수피(23단계) | https://ambientcg.com/view?id=Bark012 | CC0 1.0 | 2026-12-10 | `Bark012_1K-JPG_Color.jpg`, `Bark012_1K-JPG_NormalGL.jpg` |
| ScatteredLeaves007 | 나무·관목 잎 덩어리(23단계, 밝기만 써서 녹색 틴트) | https://ambientcg.com/view?id=ScatteredLeaves007 | CC0 1.0 | 2026-12-10 | `ScatteredLeaves007_1K-JPG_Color.jpg`, `ScatteredLeaves007_1K-JPG_NormalGL.jpg` |
| Plaster001 | 도장 콘크리트(외벽 기본값·재질 글 '도장', 실내 벽, 25단계) | https://ambientcg.com/view?id=Plaster001 | CC0 1.0 | 2026-12-10 | `Plaster001_1K-JPG_Color.jpg`, `Plaster001_1K-JPG_NormalGL.jpg` |
| Tiles010 | 외장 타일(재질 글 '타일', 25단계) | https://ambientcg.com/view?id=Tiles010 | CC0 1.0 | 2026-12-10 | `Tiles010_1K-JPG_Color.jpg`, `Tiles010_1K-JPG_NormalGL.jpg` |
| Bricks105 | 벽돌(재질 글 '벽돌', 25단계) | https://ambientcg.com/view?id=Bricks105 | CC0 1.0 | 2026-12-10 | `Bricks105_1K-JPG_Color.jpg`, `Bricks105_1K-JPG_NormalGL.jpg` |
| Metal027 | 금속 패널(재질 글 '금속'·'패널', 25단계) | https://ambientcg.com/view?id=Metal027 | CC0 1.0 | 2026-12-10 | `Metal027_1K-JPG_Color.jpg`, `Metal027_1K-JPG_NormalGL.jpg` |
| OfficeCeiling001 | 실내 600 mm 격자 천장 텍스(25단계) | https://ambientcg.com/view?id=OfficeCeiling001 | CC0 1.0 | 2026-12-10 | `OfficeCeiling001_1K-JPG_Color.jpg`, `OfficeCeiling001_1K-JPG_NormalGL.jpg` |
| Tiles043 | 실내 바닥 데코타일·테라조풍 타일(25단계) | https://ambientcg.com/view?id=Tiles043 | CC0 1.0 | 2026-12-10 | `Tiles043_1K-JPG_Color.jpg`, `Tiles043_1K-JPG_NormalGL.jpg` |

25단계에 외벽 재질 6종(노출 콘크리트·도장 콘크리트·타일·벽돌·석재·금속 패널)을 모두 갖췄다. 타일·벽돌은 아직 입면 자료에 나오지 않아 P0 면별 재질 자료(`Data/facade_materials.json`)가 오면 쓴다.
