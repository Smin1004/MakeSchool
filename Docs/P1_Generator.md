# P1 생성기 사용법 — 그레이박스 캠퍼스

목표: **실제 서일대학교를 현실과 최대한 똑같이.** P1 산출물은 데이터(`Reference/`)에서 다시 만들 수 있는 그레이박스입니다. 수치를 손으로 고치지 말고 데이터를 고친 뒤 재생성합니다.

## 한 번에 재생성

Unity 메뉴 **`MakeSchool/전체 재생성`**

1. `Reference/`의 `campus_local.json`, `vworld_measurements.json`, `terrain_dem30m.json`, `environment.json`을 `Assets/_Project/Data/`로 복사
2. 지형(메시) + 옹벽 + 주변 블록 생성
3. 건물 11개 외관 프리팹 생성 (`Buildings/<코드>/Prefabs/<코드>_Exterior.prefab`)
4. `Scenes/Campus_Main.unity` 조립 (생성기가 관리하는 루트만 다시 만듦)
5. `Docs/P1/validation_report.md` 작성

개별 단계는 `MakeSchool/1 …` ~ `4 …` 메뉴. 캡처는 `MakeSchool/검증/탑뷰·1인칭 캡처` → `Docs/P1/screenshots/`.

명령줄(에디터가 열려 있을 때):

```powershell
unity command script eval --project-path <프로젝트 경로> 'MakeSchool.EditorTools.CampusMenu.RegenerateAll();'
```

에디터를 닫은 상태에서 배치 모드로 (GPU가 필요하므로 `-nographics`는 쓰지 않음. `GenerateFromCurrentData`는 데이터 복사 없이 재생성 + 캡처):

```powershell
& "C:/Program Files/Unity/Hub/Editor/6000.0.66f2/Editor/Unity.exe" -batchmode -quit -projectPath <프로젝트 경로> -executeMethod MakeSchool.EditorTools.CampusMenu.GenerateFromCurrentData -logFile regen.log
```

새 클론을 처음 GUI로 열면 "URP Material upgrade" 대화상자(OK만 있음)가 떠서 CLI 명령이 멈춥니다. 먼저 배치 모드로 한 번 열면 뜨지 않습니다.

## 입력 데이터

| 파일 | 쓰는 곳 |
|---|---|
| `campus_local.json` `buildings[].blocks[]` | 건물 매스. 필드: `block_id`, `kind`, `shape`(prism/cylinder), `footprint`(CCW), `center`+`radius_m`, `ground_floor_y`, `floors_above/below`, `floor_height_m`, `basement_floor_height_m`, `parapet_m`, `top_y`, `lowest_ground_y` |
| `campus_local.json` `entrances`, `surrounding_buildings`, `areas` | 출입구 마커·지형 제어점, 주변 블록(OSM `height_m` 있는 것만), 운동장 면 |
| `vworld_measurements.json` `spot_elevations`, `profiles` | 지형 제어점 (관측) |
| `environment.json` `roads`, `paths`, `stairs`, `slope_edges` | 지형 제어점: OSM 점 위치에서 읽은 관측 지형 Y, 급경사 점의 위·아래 Y(건물이 덮은 단차 제외) |
| `environment.json` `roads`, `paths`, `stairs` + `Assets/_Project/Data/path_widths.json` | 도로·보도 띠와 계단. 폭·단 높이는 `path_widths.json` 한 곳의 **추정(임시)** 값 |
| `terrain_dem30m.json` (SRTM) | 캠퍼스 밖 원경만(아래 "SRTM 원경" 참고). 추정 |
| `Assets/_Project/Data/terrain_platforms.json` | 운동장 단(해발 52.0)의 외곽선 참조와 구간별 처리, 세종관 제어점 |

로더(`CampusDataLoader`)는 필드 이름 별칭을 허용하고, `meta.elevation_datum_m`이 40.0이 아니면 Y를 보정합니다. 해발(`*_elev_m`) 필드가 있으면 그것을 우선합니다.

## 좌표계

원점 37.5866911 N, 127.0976238 E · +X 동, +Y 위, +Z 북 · 1u = 1 m · **Y = 해발 − 40.0** (`CampusGeo`).

## 건물 생성 규칙 (`BuildingGenerator`)

- 블록마다 독립 매스. 프리팹 루트 = 블록 외곽 bbox 중심, 건물 1층 Y. 구조: 루트(`BuildingInfo`, `LODGroup`) → `LOD0` → 블록 → (P3에서 LOD1·2 추가).
- 층: 지하층(`floors_below × basement_floor_height_m`, 갈색 재질)부터 지상층까지 층마다 벽 띠, 각 층 바닥에 0.3 m 어두운 띠(층 구분선).
- 지붕 슬래브 = `top_y − parapet_m`. 지상층 높이는 1층~슬래브를 층수로 균등 분배(관측 지붕고 우선).
- 파라펫: 바깥면·안쪽면(두께 0.25 m)·상단.
- 지붕 슬래브 = `top_y − parapet_m` (P0가 관측 지붕고를 슬래브로 봄). 옥탑의 `ground_floor_y`는 받치는 블록(`supported_by`)의 슬래브 Y이며, 생성기는 옥탑 바닥을 데이터 값 그대로 둔다. 0.15 m 넘게 어긋나거나 받침 비율이 95% 미만이면 보정하지 않고 경고한다.
- 외곽선은 `footprint`(P0가 정리한 것)만 쓴다. `footprint_measured`는 검증 보고서의 거리 비교에만 읽는다. 블록은 순서가 아니라 `block_id`로 찾는다.
- 폭이 파라펫 두께(0.25 m)보다 좁은 곳은 그 꼭짓점의 파라펫 두께를 0으로 하고 로그에 남긴다.
- `mass_status: "hold"` 블록은 압출하지 않고 검증 보고서의 "보류 블록"에만 적는다. 필드가 없으면 include.
  - 예외: `kind: "portico"`인 보류 블록은 속이 찬 매스 대신 **지붕판 + 기둥**으로 만든다. 지붕판은 `roof_slab_y − 두께` ~ `top_y`, 기둥은 다른 블록과 맞닿지 않은 바깥 변을 따라 1층 바닥 −0.3 m부터 지붕판 아래까지. 기둥 간격·지름·안쪽 들임·지붕판 두께는 `shape_defaults.json`의 `portico`(추정(임시)). 입면 규칙은 붙이지 않는다.
- `earth_bermed` 변(흙에 묻히는 벽): 그 변의 지상층 벽도 생성 지형 높이(변 바깥 0.8 m의 최저값) 아래는 지하 벽 재질로 칠한다. 지형이 없으면 데이터의 `1층 바닥 + ground_above_floor_max_m`.
- 지하층 벽은 변마다 바깥 0.8 m 지형의 최저값에서 나눈다. 그 위(밖에서 보이는 부분)는 지상 벽 재질(입면 색이 있으면 그 색), 아래(땅속)는 지하 재질. 기초 스커트는 지하 재질 그대로.
- 기초 스커트(지면에 서는 블록만): 블록 바닥보다 지면(`lowest_ground_y` 또는 생성 지형)이 낮으면 지면 아래 0.5 m까지 벽 연장.
- 감기 방향: 면마다 원하는 법선으로 삼각형 순서를 맞춰서, 데이터 감기(CCW)와 Unity 앞면(시계) 규칙 차이에 영향받지 않음.
- 메시는 `Models/<코드>_Exterior_Generated.asset`의 하위 에셋. 재생성해도 프리팹·메시 에셋 GUID 유지 → 씬 참조 유지.
- **주의**: 이 프리팹은 재생성 때 덮어씁니다. 손 작업은 생성 프리팹 밖의 부착 부품으로 둡니다(아래 "부착 부품").

### 새 모양 (`BlockShapes`, 값은 P0 데이터에서만)

| 모양 | 데이터 | 규칙 |
|---|---|---|
| 박공 | `block.roof` = `type: gable`, `eave_y`, `ridge_y`, `ridge_from`, `ridge_to`, `conf` | 슬래브 = `eave_y`, 최고 = `ridge_y`, 파라펫 0. 용마루는 외곽선까지 연장하고, 용마루에서 가장 먼 꼭짓점이 처마 높이가 되게 양쪽에 평면 하나씩. 외곽선이 직사각형이 아니면 일부 벽이 처마보다 높아지며 로그에 남김. `roof`가 없으면 평지붕 |
| 고리 | `shape: ring`, `center`, `outer_radius_m`, `inner_radius_m` | 안쪽이 빈 원통. 받침 검사도 고리 부분만 셈 |
| 물린 층 | `block.recess_bands[]` = `y0`, `y1`, `edges[]`(`edge`, `x0`, `z0`, `x1`, `z1`), `inset_m` | 적힌 변만 그 Y 구간에서 안으로 물리고 바닥·천장 면을 만듦. 변은 `EdgeFinder`로 좌표를 보고 찾으며(부착 부품과 같은 규칙, 방향이 반대로 적혀도 됨), 두 모서리가 모두 3 m 안이어야 함 |
| 후보 출입구 | `entrances[].status: candidate` | 마커(`Entrance_n_Candidate`)만. 지형 제어점·보행 목적지로 쓰지 않음 |

- `inner_radius_m`이나 `inset_m`이 −1이면 `Assets/_Project/Data/shape_defaults.json`의 **추정(임시)** 값을 씁니다. 실측이 아니며 보고서 0절과 4절에 표시됩니다.
- 변을 못 찾거나, 한쪽 모서리만 맞거나, Y 구간이 겹치거나, 물리면 외곽선이 꼬이면 만들지 않고 경고합니다.
- 1층이 물린 곳의 빈 공간은 보행 격자에서 여전히 건물 안으로 셉니다(실제 컨트롤러는 들어갈 수 있음).

## 입면 v2 (`FacadePlan`, `FacadeBuilder`, P3)

- 입력: `Data/facade_rules.json`(P0, 출처는 `facade_rules_source.json`). **관측 면만** 적용하고 placeholder 면은 층 구분선만 둔다. 다른 면을 복사하지 않는다.
- 문장으로 된 관측을 이렇게만 읽는다:
  - `curtain_wall`이 있고 위치를 한정하는 말(저층·중앙·가운데·모서리·남쪽·북쪽·현관·맨 아래·일부·안쪽·최상)이 없으면 그 벽 전체를 커튼월로 만든다.
  - 그렇지 않고 `window_type`이 있으면 층마다 창을 낸다. `bays`가 있으면 그 수만큼 나누고, `-1`이면 가로 띠창 하나로 단순화한다.
  - 둘 다 없으면 색만 칠한다.
  - 층 번호가 있는 띠(`bands`)만 그 층에 적용하고, 층을 모르는 띠는 적용하지 않는다.
  - 한 변에 위치를 모르는 구역이 둘 이상이면 그 변에는 적용하지 않는다.
- 벽은 좌표로 찾는다(`EdgeFinder`). 못 찾으면 경고만 한다. 면·구역마다 어떻게 처리했는지는 보고서 4절 "입면" 표에 있다.
- 창은 벽에서 조금 띄운 유리판과 테두리이고, 커튼월은 유리판과 멀리언이다. 충돌체가 없고 벽을 뚫지 않는다. 물린 층에서는 물린 벽 앞에 붙는다.
- 치수(`facade_defaults.json`)와 색(`material_palette.json`, color_note를 보고 고른 대표색)은 **추정(임시)**이다.

### 공용 입면 모듈 (`FacadeModules`, 19단계)

- 창호(프레임·유리·멀리언), 커튼월 멀리언 격자, 문(유리문·철문), 출입구 캐노피, 난간을 **크기·분할별 공용 메시**로 만들어 `Shared/Facade/FacadeModules_Generated.asset` 한 곳에 둔다. 같은 크기는 메시 하나를 같이 쓰고, 이번 실행에서 쓰지 않은 메시는 지운다.
- 인스턴스는 `FacadeModule` 컴포넌트에 앵커(블록 id, 층, 변 번호, 변 위 거리 s, 폭·높이)와 근거 문장을 남긴다. 충돌체 없음, BatchingStatic·OccludeeStatic.
- 배치: `FacadeBuilder`가 낸 창·커튼월 자리(`Placement`)에 그대로 놓는다. 관측 면은 관측 배열(bays, 띠창, 커튼월), placeholder 면은 모듈 없이 기존 규칙(층 구분선)만. 창 한 칸이 `window_lite_max_m`보다 넓으면 멀리언으로 나눈다(추정).
- **문:** 출입구 메모 또는 같은 면 관측 구역의 `entrance` 글에 "유리"가 있으면 유리문, "철문"이 있으면 철문. 둘 다 없으면 문을 두지 않는다(B01·B03·B04·B08·B09). 다른 블록과 맞닿지 않은 변 중 출입구에서 2.5 m 안쪽 변에만 둔다(B05와 B08 일부는 가까운 변이 없어 안 둠). 문 크기는 실내 설정의 출입구 폭·높이. 철문 모듈은 만들어 두었으나 쓰는 데이터가 아직 없다.
- **캐노피:** 출입구 메모에 "캐노피"가 있거나, 구역 글에 "캐노피 출입구"가 있고 위치(왼쪽·오른쪽·옆)를 따로 말하지 않을 때만 문 위에 둔다. 깊이·두께는 추정(임시). 현재 호천관 1곳.
- **난간:** 외부 계단은 전체 높이차 1 m 넘는 곳만 양옆에 둔다(가정, 건물 계단 기준을 옥외에 적용). 옥상 파라펫 위 난간은 데이터가 없고 파라펫이 1.2 m라 두지 않았다.
- **창 깊이 검사:** 외관 모듈 창의 유리 면과 실내 창 유리 면의 거리가 (실내 마감 두께 + 외부 유리 띄움 + 0.01 m) ± 0.05 m인지 건물마다 본다(`InteriorGenerator.CheckWindowDepth`, 테스트 `ExteriorWindowModulesMatchTheInteriorGlass`). 결과는 보고서 9절.
- LOD:
  - LOD0: 매스 + 공용 모듈(창·커튼월·문·캐노피)
  - LOD1: 매스 + 층 구분선 + 기존 평면 입면(`LOD1/<id>_Facade`, 창·커튼월을 판 하나로)
  - LOD2: 매스만. 박공·고리 블록은 LOD1 매스를 쓴다.
  - 충돌체는 LOD0 매스에만 있다. 전환 높이도 임시값이다.
- 같은 프리팹 안에 이름이 같은 오브젝트가 있으면 저장할 때마다 fileID가 바뀐다. 그래서 LOD2 오브젝트 이름은 `<id>_LOD2`이다.

## 로드뷰 시점 캡처 (`CompareCapture`)

메뉴 `MakeSchool/검증/로드뷰 시점 캡처`. 시점은 `Data/compare_views.json`(P0), 출력은 `Docs/P1/compare/`. 세로 화각 94.5°는 추정입니다. 로드뷰 이미지는 저장하지 않습니다. `F1`은 높이 비교에 쓰지 않습니다(파일 이름과 목록에 표시). 시점 파일만 다시 가져올 때: `-executeMethod MakeSchool.EditorTools.Validation.CompareCapture.ImportViewsArg -p0commit <해시>`.

## 지형 (`TerrainModel`, `TerrainGenerator`) — 메시 지형을 고른 이유

- Unity Terrain(높이맵)은 셀 사이를 보간해 **수직 옹벽을 만들 수 없음**. 운동장 북쪽 11.6 m 단차(옹벽 #1), 서쪽 7 m(#2)가 경사면으로 뭉개짐.
- 메시는 관측 제어점을 **정확히 통과**하는 TIN을 쓰고, 단 경계에서 수직 옹벽 면을 따로 만들 수 있음.
- 1 m 격자, 40 m 청크 → 이후 LOD·스트리밍 단위로 사용 가능. 청크마다 MeshCollider.
- 단은 다각형 전체를 덮개 메시로 덮고 지형 메시는 그 아래로 내림. 외곽선은 좌표를 베끼지 않고 `outline`에서 건물 블록 외곽선과 OSM 선을 참조(`along`)하므로 데이터가 바뀌면 따라감.
- 단 경계 구간마다 처리를 지정: `wall`(관측과 안내도로 설명되는 옹벽만), `slope`(바깥 관측점까지 사면), `building`(건물 벽에 맞닿음). 높이차만 보고 벽을 만들지 않음.
- 옹벽 바깥 5 m 안에 단 높이에 가까운 관측점이 있으면 옹벽 선이 관측과 안 맞는다고 경고함.
- 단 외곽선과 옹벽 선의 평면 위치는 모두 **추정**(`conf`, `basis`에 근거). 해발 52.0은 관측.

### SRTM 원경 (추정)

- **고친 문제**: 세종관 동쪽 비탈에 원뿔 봉우리가 생기고 북서쪽 시가지가 계단처럼 울퉁불퉁했음.
- **원인**: SRTM이 높게 끼어든 것이 아니라 반대였다. SRTM에 편차 −7.1 m 하나(시가지 관측이 대부분인 중앙값)를 모든 곳에 더했는데, 동쪽 산에서는 관측이 SRTM보다 오히려 최대 5.9 m 높다. 그래서 산 쪽 SRTM 점이 관측보다 최대 11 m 낮게 들어가고, 관측 단면(z=60 등)의 동쪽 끝만 봉우리처럼 남았다. 봉우리 끝 (120, 60) Y 25.9 자체는 관측값이다. 시가지의 계단은 SRTM 값이 1 m 단위이고 10 m 격자로 다시 나눈 것이어서 생겼다.
- **지금 규칙**: 캠퍼스 경계 안에서는 SRTM을 쓰지 않고 관측만 잇는다. 밖에서는 관측점들의 볼록 범위 안이면 관측에서 40 m, 범위 밖이면 20 m 이상 떨어진 곳만 쓴다. 높이 = 평활한 SRTM(σ 30 m) + 가까운 관측과의 편차. 관측 제어점 값은 바꾸지 않았고 지형 함수는 관측점을 그대로 지난다(테스트 `TerrainPassesObservedPointsAndKeepsSrtmOutOfCampus`).
- **정확도**: 관측점 60개를 골라 반경 20·30·45 m 안의 관측을 지우고 다시 맞혀 본 1회성 점검(저장소에 스크립트 없음)에서 관측만 이은 값은 RMS 2.5·2.5·3.1 m, SRTM+편차 방식은 어느 설정이든 2.4~2.7 m였다. 두 방식의 정확도 차이는 작고, 새 규칙의 이점은 주로 이음매에서 튀지 않는다는 것이다. 관측이 없는 곳의 지형은 몇 m 틀릴 수 있다.
- 점별 비교표와 관측이 모자란 구역은 `validation_report.md` 6절.

## 길·계단 (`PathGenerator`, P4 그레이박스)

- **폭과 단 수는 실측이 아니다.** 데이터가 모두 미확보라 `path_widths.json`의 임시값을 쓴다. 데이터의 `width_m`이 0보다 크면 그 값을 우선한다.
- 도로·보도: 지형 격자 삼각형을 띠 모양으로 잘라 2~4.5 cm 띄운 메시. 충돌체는 없고 지형·단 덮개 위를 걷는다. OSM 선이 건물 블록 안을 지나면 선을 옮기지 않고, 블록 안에 완전히 들어간 조각만 그리지 않는다(보고서 7절에 길이).
- 계단: 관측 지형점 사이의 높이차를 단 높이 0.17 m 이하로 나눈 블록 + MeshCollider. 계단 밑과 옆 1.42 m의 지형은 경사선보다 0.2 m 낮춘다.
- 만들지 않는 것: `located: false` 항목, 수목, 호천관 동쪽 다리(B02 #279), 크기가 없는 구조물. 정문은 마커(`B10_MainGate_Exterior`)만.
- 출력: `Environment/Paths/`.

## 부착 부품 (`BuildingAttachment`, `AttachmentSync`)

캐노피·외부 계단·난간처럼 손으로 만든 부품을 벽에 붙이는 기준점입니다. 부품 프리팹은 `Buildings/<코드>/Attachments/`에 만들고, 씬의 `[Attachments]` 아래에 놓습니다. 생성기는 이 프리팹을 쓰지 않고, 씬의 부품은 위치와 회전만 맞춥니다(지우지 않음).

**붙이는 방법**: 부품을 벽 앞에 놓고 `BuildingAttachment`를 추가 → `building`(예: `B03_Sejong`)을 적음(블록을 정하려면 `blockId`도) → 메뉴 `MakeSchool/부품/선택한 부품의 기준점 잡기`. 부품을 손으로 옮겼다면 다시 잡아야 합니다. 안 그러면 다음 재생성 때 기준점 자리로 돌아갑니다.

**기준**: `block_id` + 층(`1F`, `B1`, 지붕 슬래브 `RF`) + 변 + 변 위 거리, 그리고 층 바닥에서의 높이·벽에서의 거리·각도.

**변 찾기**: 변 번호는 외곽선이 바뀌면 달라지므로 저장하지 않고, 기준을 잡을 때의 양 끝 좌표를 저장합니다.
1. 같은 블록에서 방향 차 15° 이하이고, 시작이나 끝 모서리 중 하나가 원래 자리에서 3 m 이하인 변이 후보입니다.
2. 두 모서리 이동량의 합(각각 최대 3 m로 계산)이 가장 작은 변을 고릅니다. 차이가 0.25 m 미만인 후보가 또 있으면 모호한 것으로 보고 고르지 않습니다.
3. 거리는 덜 움직인 모서리에서 잰 값을 유지합니다.

15°, 3 m, 0.25 m는 정한 값이며 실측 근거는 없습니다(P0 외곽선 정리 때 이동이 최대 1.5 m였던 것을 참고).

**못 찾을 때**: 블록·층이 없거나 블록이 보류이거나, 맞는 변이 없거나 모호하거나, 변이 짧아져 거리가 벗어나면 부품을 그 자리에 두고 경고를 남깁니다(콘솔, 보고서 8절과 생성 로그). 저장된 기준은 자동으로 고치지 않아서 데이터를 되돌리면 부품도 원래 자리로 돌아갑니다.

## 값이 바뀌었을 때 할 일

층수·층고·높이·외곽선이 새로 들어왔을 때(예: 건축물대장)의 순서입니다.

1. `Reference/`(P0)에서 고칩니다. `Assets/_Project/Data`의 사본은 손으로 고치지 않습니다. 층수나 층고를 바꾸면 아래 값도 **함께** 고쳐야 합니다.
   - 같은 블록: `floors_above`, `floor_height_m`, `top_y`. `top_y = ground_floor_y + floors_above × floor_height_m + parapet_m`이 맞아야 합니다.
   - 그 블록이 `supported_by`인 옥탑·계단실: `ground_floor_y`(= 받치는 블록의 `top_y − parapet_m`)와 `top_y`(같은 만큼 이동). 보류 블록도 포함합니다.
   - 1층 바닥이나 지하를 바꾸면: `ground_floor_y`, `floors_below`, `basement_floor_height_m`, 건물 단위의 `ground_floor_y`.
   - 블록과 중복되는 값: 건물 단위 `floors_above/below`, `floor_height_m`, `height_above_ground_floor_m`, `roof_main_elev_m`, `roof_top_elev_m`, `height_top_above_ground_floor_m`, 원통(`B07_Library#cylinder`)의 `top_y`, `vworld_measurements.json`의 대응 값과 근거(`*_conf`, `basis`). `facades.json`의 층별 항목(P3)도 확인합니다.
   - `B07_Library#cylinder`는 `supported_by`가 없어 자동 검사에 걸리지 않으므로 직접 확인합니다.
2. 커밋 해시로 가져오고(`ImportFromCommitArg -p0commit <해시>`) `GenerateFromCurrentData`로 재생성합니다.
3. `validation_report.md`를 봅니다: 생성 로그의 "높이 값이 서로 안 맞음", 4절 옥탑 지지, 3절 출입구 레벨, 8절 부착 부품, 5절 보행.
4. EditMode·PlayMode 테스트를 돌리고 `git status`로 **바꾼 건물만 달라졌는지** 확인합니다. 다른 건물이 바뀌었으면 멈추고 이유를 찾습니다.
5. 경고가 난 부착 부품은 맞는 자리로 옮기고 기준점을 다시 잡습니다.

**`top_y`를 빼고 층수·층고만 고치면**: 생성기는 `top_y`를 우선하므로 건물 높이는 그대로이고 층만 더 촘촘하게 나뉩니다. 로더가 경고합니다.

### 교체 시험 (2026-12-03, b526144, 시험 데이터와 결과는 커밋하지 않음)

시험 값은 실제 값이 아니라 임의로 넣은 숫자입니다.

| 시험 | 바꾼 값 | 결과 |
|---|---|---|
| A | 세종관 #174 층수 9→11, 층고 3.344→3.5만 | 높이 그대로(42.8), 층만 11개로 나뉨. 로더가 "높이 값이 서로 안 맞음" 경고 |
| B | A + `top_y` 51.2, 옥탑 2개의 `ground_floor_y`·`top_y` | 층 구분선·파라펫·옥탑이 새 높이로 이동, 옥탑 지지 검사 통과. PlayMode 19/19, 보행 28/28 |
| C | B + 서일관 #79 층수 6→8, 층고 3.3, `top_y` 41.6, 옥탑 | 같은 결과. 기초 스커트 바닥 Y 12.60 유지, 보행 경로 파일 변화 없음 |

- 세종관 5층 벽에 붙인 시험용 상자는 남아 있었고 새 5층 높이를 따라갔으며, 되돌리자 원래 좌표로 돌아왔습니다.
- 데이터를 되돌리고 재생성하면 `Assets/_Project`와 `Docs/P1`의 파일이 시험 전과 같습니다. 되돌린 직후 첫 재생성에서는 보고서에 "부품을 옮김" 로그 한 줄이 더 있고, 한 번 더 재생성하면 그 줄도 사라져 모두 같습니다.
- 시험하지 않은 것: 지하 층수·1층 바닥 변경, 외곽선이 크게 바뀌는 경우의 실제 건물(외곽선 변화는 EditMode 테스트의 가짜 건물로만 확인).

## 외부 환경 (`OutdoorGenerator`, P4)

- 입력은 `environment.json`의 `trees`, `forest_areas`, `walls`, `fences`, `gate.part_points`이고, 출력은 `Environment/Outdoor/`이다. 미확보 치수는 `shape_defaults.json`의 `outdoor` **추정(임시)** 값을 쓴다.
- **나무:** 위치와 수관 지름은 데이터에서 온다. 높이 = 수관 지름 × 비율(임시)이다. 상록은 원뿔, 상록·낙엽을 모르면 둥근 수관으로 만든다.
- **숲:** 구역 외곽선만 관측이다. 구역 안 나무의 개수와 자리는 고정 난수로 흔든 격자이며 **관측이 아니다**. 건물·운동장 단·계단 위는 비운다.
- **옹벽·단차:** 선을 따라 벽 양쪽 1 m의 지형 중 높은 쪽을 윗면, 낮은 쪽 − 0.5 m를 밑면으로 한다. 높이는 지형에서만 가져온다. 다음 구간은 만들지 않는다.
  - 길·계단 자리
  - 건물 안
  - 운동장 단 경계 2 m 안
- **펜스·정문 섬:** 위치는 데이터이고, 높이·크기는 임시값이다.
- **만들지 않는 것:** hold 구조물(호천관 다리, 파란 차양 등), 크기가 없는 구조물, `located: false` 항목.
- **LOD:** 나무와 숲은 LOD0과 LOD1(단순 수관)을 두고, 모두 정적 배칭 대상이다. 옹벽·펜스·정문 섬에는 충돌체를 둔다.
- **보행 검사:** 칸 중심뿐 아니라 칸 사이 이동도 몸높이(지면 + 0.9 m)에서 외부 환경 충돌체에 막히는지 본다. 검사를 강화한 것이다.

## 조명 (P5, `SunPosition`, `SunController`, `CampusLighting`)

- **태양:** 씬의 `Sun`(Directional Light)에 `SunController`가 있다. 캠퍼스 원점(37.5866911 N, 127.0976238 E)에서 한국 표준시(UTC+9) 날짜·시각의 고도와 방위를 계산해 빛을 돌린다. +Z가 북쪽이다.
  - 공식 출처: NOAA Global Monitoring Laboratory 태양 위치 계산식, https://gml.noaa.gov/grad/solcalc/calcdetails.html. 이 식은 Meeus, *Astronomical Algorithms*(1991)에 바탕을 두며, 굴절 보정도 같은 출처의 근사식이다.
  - 해가 지평선 아래면 빛을 끈다.
- **프리셋:** 춘분 무렵 3월 20일 09·12·16시, 하지 무렵 6월 21일 12시, 동지 무렵 12월 21일 12시(2026년). 절기의 정확한 시각은 확인하지 않았다. 캡처는 춘분 12시가 기준이고, 정문 남쪽은 09시와 16시도 뽑는다(`fp_maingate_south_0900/1600.png`).
- **검증(`SunPositionTests`):** timeanddate.com 서울 월별 표(2026년 3·6·12월, 2026-12-04 조회)와 비교한다. 남중 고도와 일출·일몰 방위는 1도, 시각은 2분 안에 맞아야 한다(표는 서울 기준이고, 분·정수 도 단위로 반올림돼 있다).
- **하늘·노출:**
  - Procedural Skybox, 하늘 기반 주변광(`DynamicGI.UpdateEnvironment`)
  - Neutral 톤매핑만 쓴다(블룸·비네팅·모션 블러·노출 보정 없음).
  - AO는 렌더러(`Assets/Settings/PC_Renderer`)에 원래 있는 SSAO(세기 0.4, 반경 0.3)를 그대로 쓴다. P1 소유 범위 밖이라 값은 바꾸지 않았다.
  - 빛 세기 1.5와 흰색은 임시값이다.
- **베이크 GI는 쓰지 않는다.** 할 경우의 용량은 아래와 같이 추정했다.
  - 대상 면적: 지형 약 112,000 ㎡, 건물 벽 약 60,600 ㎡, 지붕 약 9,000 ㎡, 합계 약 18만 ㎡(블록 데이터로 계산)
  - 해상도 2 texel/m: 약 73만 texel → 1024² 1장
  - 해상도 4 texel/m: 약 290만 texel → 1024² 3장
  - 라이트맵 1장(BC6H, 1 byte/texel)은 약 1 MB이고, 방향성 라이트맵을 쓰면 두 배다. 따라서 1~6 MB 정도로 추정한다.
  - 굽는 시간은 재지 않았다. MX450(2 GB)에서 GPU Progressive로 2 texel/m 시험 베이크를 한 번 돌려 재는 것을 권한다.

## 내부 (P6 B 등급, `InteriorGenerator`)

- **대상:** `interiors.json`에 층별 시설이 있는 건물. 지금은 B01~B09, B11은 층 정보가 없어 제외한다.
- **결과:** 건물마다 `Scenes/Interiors/Interior_<코드>.unity`(같은 월드 좌표). `[Interiors]`의 `InteriorStreamer`가 60 m 안에서 additive로 로드한다.
- **범위:** 외관 main 블록과, 1층 바닥 높이(`ground_floor_y`)가 데이터에 있는 wing·pavilion 블록(필로티 등 떠 있는 블록은 제외)을 만든다. 층 바닥은 각 블록의 층 레벨과 같다.
- **부속 블록 실내(가정):** wing·pavilion 블록도 B 등급이다.
  - 넓으면 주 블록처럼 장축 중앙 복도와 양쪽 실을 둔다. 좁으면(폭 < 복도 + 2×`annex_min_room_depth_m`, 또는 길이 < 실 폭 2개) 홀 하나로 만든다.
  - 특이 형상(박공 등 지붕 형상이 있는 블록, 고리, 원통)도 홀 하나로 만든다.
  - 창 가림 검사는 주 블록과 같게 적용한다.
- **연결 개구부(가정):** 실내가 있는 두 블록이 맞닿은 벽(겹치는 길이가 문 폭 + 0.6 m 이상)의 가운데에 층마다 문 크기 개구부를 둔다.
  - 두 블록의 층 바닥 높이가 같을 때(±0.05 m)만 둔다. 높이가 다른 층은 막고, 막은 층과 그 높이를 보고서에 적는다.
  - 개구부에는 두 블록 바깥벽 안쪽면 사이 문턱 바닥과 양옆 벽을 둔다.
  - 두 외곽선 사이 좁은 틈에 남는 지형이 문턱을 막지 않게, 개구부 문턱 자리(양쪽 블록 안쪽 마감 + 1 m까지)도 지형을 비운다.
- **부속 블록을 거쳐 진입(가정):** 다음 두 경우에 출입구를 그 부속 블록의 벽에 있다고 본다.
  - 출입구가 주 블록에서 2.5 m 넘게 떨어져 있고 부속 블록 벽 2.5 m 안에 있을 때.
  - 출입구 점이 부속 블록 외곽선 안에 있을 때(예: 호천관 #290). 이때는 주 블록 벽이 가까워도 같게 본다.
  - 문은 다른 실내 블록과 맞닿지 않은 바깥 벽 중 출입구에서 가장 가까운 곳에 둔다.
  - 같은 높이 개구부를 너비 우선으로 따라가 주 블록에 닿는 길을 찾는다. 지나는 부속 블록의 그 층은 홀로 만든다.
  - 길이 없으면 그 출입구를 쓰지 않고 이유를 적는다.
- **원통 계단실(가정, 도서관 #cylinder):** 중심이 주 블록 안쪽에 있는 원통 stair_core는 원형 계단실로 만든다.
  - 원통 1층은 출입구 홀이다.
  - 층마다 참(부채꼴)을 둔다. 참은 출입구 각도와 주 블록 쪽 문 각도를 함께 덮는다(문 폭/2 + 8° 여유, 최소 60°).
  - 계단은 참 끝에서 시작해 벽을 따라 반시계로 감겨 다음 층 참에 닿는다. 가운데 지름 2×min(1.2 m, R/4)은 뚫려 있다.
  - 주 블록 쪽 문은 주 블록 바닥과 높이가 같은 층에만 둔다.
  - 원통과 겹치는 사각 계단실 단서는 쓰지 않는다.
- **가정**(보고서 9절에 건물별로 적음):
  - 계단실: `interiors.json`의 계단실 좌표를 감싸는 블록(옥탑 등) 아래로 이어진다고 본다. 쓸 수 있는 단서가 없거나 너무 작으면 출입구에서 가까운 복도 축 위에 "추정" 계단실을 둔다.
  - 복도: 장축(가장 긴 변) 중앙.
  - 실: 같은 폭으로 나눈다. 관측 창 위에 오는 칸막이는 창 사이로 옮기고, 창 사이 틈이 없으면 빼서 실을 합친다. 창 앞에 닿는 벽 끝은 0.4 m 띄우고, 창과 거의 나란해 창을 막는 벽은 만들지 않는다.
  - 로비: 출입구 쪽 실.
  - 표지: 시설을 실에 배정한 것은 추정이다.
- **출입구:** 주 블록 외곽선 2.5 m 안에 있는 것만 쓴다. 데이터에 문 층(`floor`, 예 "1F"·"B1")이 있으면 그 층이 로비 층이고, 없거나 "미확인"이면 지면과 가장 가까운 층이다. 여러 개면 지면과 로비 층 바닥 차가 한 단(0.35 m) 안인 것 → 후보가 아닌 것 → 차가 작은 것 순. 후보(`status: candidate`) 출입구는 문 층이 있을 때만 쓰고 보고서에 "후보 출입구"로 적는다(지면값이 없으면 로비 층 바닥을 지면으로 본다). 지면과 로비 층 바닥 차가 한 단보다 크면 보행 경로를 만들지 않고 이유를 적는다.
- **연결 통로(가정):** 주 블록에서 2.5 m 넘게 떨어진 출입구라도 1층 바닥이 같은 다른 블록(예: 도서관 원통) 벽에 있고, 거기서 주 블록 벽의 가장 가까운 점(변 끝에서 문 폭/2 + 마감 + 0.3 m 안쪽)까지 곧은 길이 그 블록과 주 블록 안으로만 지나가면, 그 사이에 복도 폭의 통로(바닥·양 벽·천장)를 둔다. 진입 상자는 통로 전체와 바깥 출발점을 덮는다. 곧은 길이 다른 블록이나 보류 블록을 지나면 쓰지 않고 지나는 블록을 보고서에 적는다.
- **흙에 묻히는 변의 창:** `earth_bermed` 변의 창은 묻힌 높이(1층 바닥 + `ground_above_floor_max_m`)까지 창 검사에서 뺀다(창이 그보다 위로 걸치면 위쪽만 검사).
- **조명:** 복도 천장에 8 m 간격으로 발광판과 실시간 점광원(그림자 없음)을 둔다. 고른 이유는 두 가지다.
  - 렌더러가 Forward+라 광원 수의 부담이 작다.
  - 베이크는 재생성 때마다 다시 구워야 하고 라이트맵이 LFS에 쌓인다.
  - 닫힌 실 안은 보이지 않아 조명을 넣지 않았다. 세기·간격은 `interior_defaults.json`의 추정(임시)값이다.
- **창:** 외관 입면의 창 위치를 바깥벽 안쪽면에 유리 면(약하게 발광)으로 둔다. 관측 면만이고 placeholder 면에는 없다.
- **진입:** 외관 벽에는 문 구멍이 없다. `InteriorPortal`이 출입구 상자 안이나 건물 안(주 블록, 부속 블록, 원통 외곽선)에서 외관 충돌체를 끈다. 실내가 있는 건물의 주 블록 외곽선 안은 지형 메시를 비운다(맨 아래 물린 층이 있으면 그만큼 줄임). 부속 블록 외곽선, 원통, 연결 통로, 개구부 문턱 밑도 비운다.
- **보행 테스트:** `InteriorWalkTests`가 경로 파일(`Data/interior_route_<코드>.json`)이 있는 건물마다 출입구에서 맨 위층까지 걷는다.
  - 경로의 로비 층 구간(출입구 안 → 복도 축 → 계단실 문 앞)은 곧은 길로 만든다. 곧은 길이 그 층의 벽·닫힌 문·계단실이나 바깥벽 안쪽 0.3 m에 걸리면, 그 뒤는 0.2 m 격자 최단 길(8방향)로 바꾸고 보이는 점끼리 줄인다. 길이 없으면 경로를 만들지 않고 이유를 적는다.
- **실내 캡처 시점:** `interior_<코드>_1f_corridor.png`는 출입구에서 복도 축을 따라 0.25 m씩 옮겨 계단실(+0.6 m)·원통 계단실 밖이고 바깥벽 안쪽 0.5 m 안인 첫 점에 서서, 복도 축(±) 중 더 길게 트인 쪽을 본다(`InteriorGenerator.CorridorView`). 예전에는 출입구 점에 서서 계단실 안을 찍는 건물이 있었다(호천관).
- **알려진 문제:** 표지(TextMesh, 동적 글꼴)가 있는 실내 캡처 일부는 같은 입력으로 다시 만들어도 바이트가 다르다.
  - 표지를 숨기면 같아지는 것으로 원인을 확인했다.
  - 글자를 미리 아틀라스에 넣는 방법으로는 고쳐지지 않았다.
  - 메시·프리팹·씬은 같다.

## 탐방 기본기 (P7)

- **조작:** WASD 걷기(1.4 m/s), Shift 달리기(4 m/s), 마우스 시선, E(게임패드 X) 문 열기·닫기, M 지도, F 점검용 비행. 계단은 걸어서 오른다(계단 높이 0.35 m 이하).
- **문(`InteriorDoor`):** 실내 문은 경첩에서 실 쪽으로 90° 열린다(B 등급이라 실 안은 비어 있음). 같은 크기 문은 메시 하나를 같이 쓰고, 멀면 LODGroup이 그리지 않는다.
- **표지:** TextMesh라 표지마다 draw call 1회다. LODGroup으로 화면에서 작아지면(약 13 m 밖) 그리지 않는다.
- **화면 글(`ExplorationHUD`):** 건물 외곽선 8 m 안이면 건물 이름(데이터의 공식 명칭)을 띄운다. 실내면 "이름 · 층"(지하는 "지하 n층")으로 띄운다.
  - 확인: 정문 스폰 (1.65, 80.49)에서 가장 가까운 건물은 부설어린이집(외곽선까지 6.0 m)이고, 그다음은 흥학관(14.6 m)이다. 반경 8 m(추정(임시))이므로 스폰에서는 "부설어린이집"이 뜨는 것이 규칙대로다.
- **미니맵:** `Shared/UI/Minimap.png`(2 px/m, 위 = 북)는 데이터 외곽선(캠퍼스 경계, 운동장, 도로·보도, 건물 블록)으로만 그린다. 현재 위치와 방향은 화살표로 표시한다.
- **Occlusion Culling:** 재생성할 때 Campus_Main과 실내 씬을 함께 열어 한 번에 굽는다(`OcclusionBake`, smallestOccluder 5 m, smallestHole 0.25 m). 실행 중에는 데이터 하나만 쓰이므로, 실내 씬을 스트리머가 additive로 로드해도 같은 데이터를 쓴다. 데이터는 `Scenes/Campus_Main/OcclusionCullingData.asset`이다(2026-12-04: 6초, 808 KB).
- **빌드:** 메뉴 `MakeSchool/검증/성능 측정용 빌드` → `Builds/Windows/MakeSchool.exe`(git 제외).
  - `-smoketest <파일>`: 정문 스폰에서 3초 걷고 결과를 적은 뒤 끝낸다.
  - `-perfprobe <파일> [-interiors]`: 성능을 잰다.

## 재생성 결과의 안정성

- 같은 입력이면 `Assets/_Project`와 `Docs/P1`의 모든 생성 파일이 바이트까지 같다(두 번 재생성해 확인). 이전에는 메시를 지우고 새로 넣어 `fileID`가 매번 무작위로 바뀌었고, 형상이 같아도 LFS에 새 파일이 쌓였다.
- 지금은 이름이 같은 메시의 내용만 바꾸고, 씬도 있는 오브젝트를 다시 설정한다. 메시 복사에 `EditorUtility.CopySerialized`를 쓰면 메모리의 렌더·충돌 데이터가 갱신되지 않으므로 쓰지 않는다.

## 데이터 가져오기와 출처

`Reference/`가 없는 브랜치에서는 P0 커밋을 지정해 꺼낸다. 네 파일을 같은 커밋에서 꺼내고 해시를 `Assets/_Project/Data/data_source.json`에 적으며, 보고서 첫머리에도 나온다.

```powershell
& "C:/Program Files/Unity/Hub/Editor/6000.0.66f2/Editor/Unity.exe" -batchmode -quit -projectPath <프로젝트 경로> -executeMethod MakeSchool.EditorTools.CampusMenu.ImportFromCommitArg -p0commit <해시> -logFile import.log
```

## 테스트와 성능

- EditMode `BlockRulesTests`(블록 규칙, 지형), `AttachmentTests`(부착 부품), `ShapeTests`(박공·고리·물린 층·후보 출입구), `FacadeTests`(입면·LOD), `OutdoorTests`(나무·숲·옹벽·펜스), `MinimapTests`; PlayMode `ExplorationTests`(문 열기, 건물 이름·층), `InteriorWalkTests`(건물별 출입구→최상층), PlayMode `FirstPersonControllerTests`(속도·계단·경사), `CampusWalkTests`(정문 → 28개 지점, 결과 `Docs/P1/walk_test.md`, 계단 2곳 오르기).
- 성능: 메뉴 `MakeSchool/검증/성능 측정용 빌드` 후 `Builds/PerfProbe/MakeSchool.exe -perfprobe <결과.md>`. 결과와 조건은 `Docs/P1/perf_baseline.md`.
- 빌드하면 `Assets/Settings`와 `ProjectSettings`가 자동으로 바뀐다(프리필터 값 등). 의도한 변경이 아니면 커밋하지 말고 되돌린다.

## 검증

- 씬 `[Validation]`의 `FootprintOverlay`: 파랑 OSM 원본, 빨강 VWorld 보정안, 초록 생성기 블록, 노랑 출입구, 주황 VWorld 표고점. `BuildingInfo` 라벨: 층수·층고·1층/최고 Y와 해발.
- `validation_report.md`: 블록 높이·평면, 지형 레벨, **옥탑 지지 검사**(받침 비율 95% 미만이면 콘솔 경고), 씬 충돌체 레이캐스트 검사(건물 영역, 지면 구멍, 정문에서 이어지는 보행 면적). 보행 검사는 격자 근사이며 실제 플레이를 대신하지 않음.
- 탑뷰 캡처(`topview_campus_overlay.png`): 직교 렌더에 같은 색으로 외곽선 래스터, 10 m 격자. 위성사진은 라이선스상 임포트하지 않으며 위성 대조는 브라우저 화면 비교로만.
- 1인칭: 씬의 `Player`(정문 마커에서 남쪽을 봄). WASD, Shift 달리기(4 m/s, 걷기 1.4 m/s), Space 점프, F 비행 토글(Q/E 상하), Esc 커서 해제. 눈높이 1.6 m, 계단 0.35 m, 경사 45°.
