# Reference — 서일대학교 실측 기준 데이터 (0단계 + 보강)

**목표**: 실제 서일대학교(서울 중랑구 면목동, 용마산로90길 28) 캠퍼스를 Unity에서 현실과 최대한 똑같이 재현하는 것입니다. 이 폴더에는 그 근거 데이터가 들어 있습니다.
- 값을 지어내지 않습니다.
- 추정값에는 반드시 **추정** 표시와 근거를 붙입니다.

수집일: **2026-12-02** (0단계 워커 세션). 같은 날 P0 보강(A1~A5)을 했습니다: VWorld 3D 측정, 로드뷰·공식 사진 입면 관측, 설계 자료 조사, 외곽선 보정.

## 파일

| 파일 | 내용 |
|---|---|
| `campus.geojson` | WGS84 GeoJSON (lon, lat)<br>• 캠퍼스 경계, 캠퍼스 건물 10개, 운동장, 교내 도로·계단<br>• 주변 도로·건물·공원, 이웃 학교<br>• OSM 출입구 노드, 학교 공식 마커<br>• 각 피처에 `role`(`campus_boundary`, `campus_building`, `campus_feature`, `context`, `context_building`, `neighbor_school`, `point`, `official_marker`)과 OSM 태그·버전이 붙어 있습니다 |
| `campus_local.json` | 같은 데이터를 **로컬 미터 좌표**로 바꾼 것으로, Unity `JsonUtility`로 바로 읽을 수 있는 형태입니다(점은 모두 `{x, z}` 객체이고 중첩 배열이 없음)<br>• `buildings`: B01~B11, `code` 순서. 외곽선, 면적, 중심, OBB, 공식 마커, 층수, 층고, 높이, 지붕, 외장 메모, 1층 바닥 해발·Y, 출입구. 값마다 `*_conf`(확정/OSM/관측/추정)가 붙음<br>• 보강 필드: `footprint_corrected`(VWorld 보정 외곽선, 원본 OSM `footprint`는 보존), `roof_main_elev_m`, `roof_top_elev_m`, `height_top_above_ground_floor_m`, `lowest_exposed_floor/elev_m/y`, `blocks[]`(P1 생성기 규격의 매스 단위, 아래 표), `osm_parts`(통합된 OSM way), `gis_building_info`(A6), `prev_estimate`(1차 추정값), `vworld_basis`. 출입구에는 `ground_elev_m`, `ground_y`<br>• `unidentified_buildings`: 현재 비어 있음(구 U01은 B06에 통합, 구 U02는 B11)<br>• `surrounding_buildings`: 주변 블록. OSM 층수·높이 숫자 필드<br>• `areas`, `lines`, `points` |
| `campus_plan.svg` | 로컬 좌표 평면도(50 m 격자). OSM 외곽선(파랑)과 VWorld 보정 외곽선(빨강 점선) |
| `vworld_measurements.json` | **VWorld 3D 측정 결과**(A1)<br>• 건물별 지붕고·1층 레벨·층고 근거(`basis`)<br>• 보정 외곽선, 지붕 블록<br>• 아파트 보정(A2), 주요 지점 표고, 단면<br>• 밀집 격자 원자료는 약관상 저장하지 않음 |
| `facades.json` | **입면 생성기 입력(P3)**. 건물 코드·4방위 면별로 보이는 층, 베이 수, 창 형식, 커튼월, 재질·색 메모, 출입구. 값마다 `*_conf`와 출처. 숫자 −1과 빈 문자열은 **미확보** |
| `facades.md` | 같은 내용의 읽는 문서. 둘 다 `tools/build_facades.py`가 생성 |
| `facade_rules.json` | **입면 규칙 초안(P3 생성기 v2 입력)**. `facades.json` 관측을 `blocks[]`의 벽(변)에 연결. `tools/build_facade_rules.py`가 생성하고 `tools/check_facade_rules.py`가 검사 |
| `interiors.json`, `interiors.md` | **내부(P6) 공개 자료**. 건물 → 층 → 시설(원문, 분류, 실 번호), 출입구, 코어 단서(추정), 제안 등급, 현장 촬영 요청 목록. `tools/build_interiors.py`가 생성. 층 바닥 Y와 코어는 외관에서 본 추정 |
| `official_overrides.json` | **공식 값 덮어쓰기 목록**(지금은 비어 있음). 건물 코드, 필드(`floors_above`, `floors_below`, `height_m`, `building_area_m2`, `gross_floor_area_m2`), 값, 출처, 확인일. `build.py`가 읽어 우선 적용하고 관측값은 `observed_values`에 남김. 관측과 크게 다르면 적용하지 않고 `meta.official_override_log`에 경고. 바뀔 수 있는 항목 표는 `buildings.md` 1-3절 |
| `comparison.md` | **로드뷰·항공사진 대조 기록**(2026-12-03)과 수정 제안 목록. 반영 결과는 `buildings.md` 5-3절 |
| `compare_views.json` | 대조에 쓴 로드뷰 시점(프로젝트 좌표, 눈높이, 방위). P1이 같은 시점 캡처를 뽑는 용도. SV1~SV4는 사용자 제공 거리뷰 캡처(사진은 저장소 밖, `tools/user_streetview.py`) |
| `outdoor_stairs.json` / `.md` | 실외 계단·경사로 (OSM, 항공사진, 로드뷰, 사용자 거리뷰, 지형 높이차 후보). `tools/build_outdoor_stairs.py` |
| `streetview_features.json` / `.md` | 사용자 제공 거리뷰·항공 사진·설명에서 읽은 기타 요소(주차장 입구, 기념석, 필로티, 후문 문틀, 난간, 포장, 흥학관 테라스, 호천관 연결 브리지, 계단식 광장, 유리 박스 동, 녹화 지붕). `tools/user_streetview.py` |
| `buildings.md` | 건물별 표: 층수, 높이, 지붕, 외장, 출처, 신뢰도, 외곽선 식별 근거, 실내 자료 링크 |
| `environment.json`, `environment.md` | **외부 환경(P4) 입력**. 운동장, 차도, 보도, 계단, 급경사, 게이트, 주차, 구조물. 위치·Y와 신뢰도 |
| `terrain.md` | 고도(VWorld 관측), 단(테라스), 옹벽 위치, 더 나은 DEM 확보 방법 |
| `terrain_dem30m.json` | SRTM/ASTER 30 m DEM을 10 m 격자로 샘플링한 값 + 주요 지점 표고. **1차 자료, 참고용**. VWorld보다 4~9 m 높게 나옴 |
| `neighborhood.json` | **캠퍼스 밖 반경 800 m 시가지 건물(근경·중경 배경)**. OSM 외곽선(ODbL), 높이 규칙(OSM height → levels × 3 m → 유형별 기본값, 추정), 100 m 칸별 OSM 건물 밀도(`coverage_cells`, OSM에 빠진 빌라 구역 표시), 간선도로. `tools/build_neighborhood.py`가 생성. 설명은 `buildings.md` 7절 |
| `official_campus_map.json` | 학교 공식 캠퍼스맵 데이터: 마커 좌표, 층별 시설 안내 원문, 건물 사진 경로 |
| `campus_map.webp` | 사용자가 제공한 캠퍼스 안내도(번호 1~10) 사본 |
| `raw/osm_map_20261202.osm` | 원본 OSM API 응답. 재현용 |
| `raw/official_markers.json` | `build.py` 입력 |
| `tools/build.py`, `tools/plan.py`, `tools/dem.py` | 재생성 스크립트 (Python 3, 표준 라이브러리만 사용) |

재생성 방법 (리포지토리 루트에서 실행):

```powershell
python -I -X utf8 Reference/tools/build.py Reference/raw/osm_map_20261202.osm Reference/raw/official_markers.json Reference
```

```powershell
python -I -X utf8 Reference/tools/plan.py Reference/campus_local.json Reference/campus_plan.svg
```

```powershell
python -I -X utf8 Reference/tools/dem.py Reference/campus_local.json Reference
```

### `blocks[]` 필드 (P1 생성기 규격, 2026-12-02 확정)

| 필드 | 뜻 |
|---|---|
| `block_id` | `코드#번호` |
| `kind` | 블록 종류. 사용한 값:<br>• `main`: 주동<br>• `wing`: 날개·저층부<br>• `pavilion`: 배양관 중앙 파빌리온(박공 #4, 모서리 탑, 사이 부분)<br>• `portico`: 열주 포르티코(배양관 #33). `hold`이지만 기둥과 지붕판으로 만들 대상. 기둥 개수·간격 미확보<br>• `rooftop`: 옥탑·기계실·박공<br>• `stair_core`: 계단실 옥탑, 원통 계단 타워 |
| `supported_by`, `supported_by_conf` | 옥탑(`rooftop`, prism `stair_core`)을 받치는 지상 블록의 `block_id`. 지상 블록과 원통은 빈 문자열 |
| `shape` | `prism`(외곽선 압출), `cylinder`, `ring`. 원통은 `center` {x,z} + `radius_m`, 고리는 `center` + `outer_radius_m`을 쓰고 `footprint`는 빈 배열. 원통은 도서관 계단 타워와 배양관 #3(옥탑), 고리는 서일관 `#ring` |
| `footprint` | [{x,z}…]. 위에서 볼 때 반시계, 닫는 점 반복 없음. 건물 주축에 맞춰 직선으로 정리한 외곽선(관측 기반 정리). 측정 외곽선에서 1.5 m 이내, 면적 변화 5% 이내 |
| `footprint_measured` | 정리하기 전 측정 외곽선(1.5 m 칸 경계 그대로) |
| `footprint_status` | `straight_aerial`, `straightened`, `straightened_except_spots`, `measured_simplified`, `measured`, `curve`(원통). 뜻과 블록 목록은 `buildings.md` 5-2절 |
| `ground_floor_y` | 블록 1층 바닥 Y. `rooftop`·`stair_core`(prism)는 `supported_by` 블록의 지붕 슬래브 Y(`top_y − parapet_m`) |
| `floors_above`, `floors_below` | 지상/지하 층수. 옥탑은 1/0 |
| `floor_height_m`, `basement_floor_height_m` | 층고 |
| `parapet_m` | 파라펫. 지상 블록 1.2(**추정**, 지붕 슬래브를 정할 때만 씀), 옥탑과 박공은 0 |
| `mass_status`, `hold_reason` | `include` 또는 `hold`. **`hold` 블록은 압출하지 않음**(이유는 `hold_reason`). 보정 외곽선과 검증의 합집합에서도 빠짐 |
| `top_y` | 블록 최상단 Y = VWorld 지붕고(벽 윗끝, 2026-12-04 규칙) − 40. 지붕 슬래브 = `top_y − parapet_m`, `floor_height_m = (슬래브 Y − ground_floor_y) / floors_above`, 즉 `top_y = ground_floor_y + floors_above × floor_height_m + parapet_m`. 박공은 `top_y` = `ridge_y`. `top_max_y`는 측정 최고점 |
| `roof` | 박공 블록에만 있음: `type` "gable", `eave_y`, `ridge_y`, `ridge_from`·`ridge_to` {x,z}, `conf`. 없으면 평지붕. **박공은 `parapet_m` 0, 지붕 슬래브 = `eave_y`, `top_y` = `ridge_y`**, `floor_height_m = (eave_y − ground_floor_y) / floors_above` |
| `outer_radius_m`, `inner_radius_m` | `shape` "ring"(고리, `rooftop`)의 반지름. `inner_radius_m` −1은 두께 **미확보** |
| `recess_bands` | 안으로 물린 층: `y0`, `y1`, `edges`(`edge`, `x0`, `z0`, `x1`, `z1`), `inset_m`(−1은 미확보), `conf`, `source` |
| `earth_bermed` | 바깥 지면이 1층 바닥보다 높은 벽: `edge`, `x0`…`z1`(`recess_bands`와 같은 변 방식), `ground_above_floor_min_m`·`max_m`, `conf`. 지면 아래 부분은 지하 벽 재질로 처리. `tools/vworld/wall_ground.py`가 VWorld 지형에서 계산(지금은 도서관 #31) |
| `cone_height_m` | 둥근 탑의 뿔형 지붕 높이. −1은 **미확보** |
| `outline_exception_m`, `outline_exception_basis` | 측정 외곽선에서 1.5 m를 넘는 것이 허용된 블록의 실제 거리와 근거 |
| `top_max_y` | 블록 안 최고점 |
| `lowest_ground_y` | 블록 아래 가장 낮은 지면 |
| `area_m2`, `center`, `note` | 면적, 중심, 메모 |
| `*_conf` | 각 수치의 신뢰도 |

- **경계 규칙**: 지상 include 블록은 경계를 공유하고 서로 겹치지 않습니다. 그래서 지상 include 블록의 `area_m2` 합이 건물 면적입니다. 예외는 도서관 주동과 원통의 겹침(51 ㎡, 의도)입니다. 지상 블록 외곽선은 옥탑 아래까지 포함하므로 옥탑 면적은 더하지 않습니다. 이전의 "이웃 밑으로 1.5 m 겹침" 규칙은 없어졌습니다.
- **출입구의 문**: 출입구 점이 보도·도로 끝점이라 벽에서 떨어진 경우 `door_block_id`, `door_edge`(−1은 원통), `door_x`, `door_z`(벽 위 점), `door_floor`, `door_floor_y`, `door_rise_m`(문 바닥 − 출입구 점 지면, 외부 계단·경사로 높이), `door_basis`, `door_conf`가 있습니다. 근거가 없으면 `door_note`만 있습니다.
- **출입구 후보**: `entrances[]`에 `status` "candidate"가 있는 항목은 지면 높이가 없습니다. 지형 제어점으로 쓰면 안 됩니다.
- **보류 블록을 켤 때**: 받침 95% 검사는 `hold` 옥탑에서 표시만 하지만, `mass_status`를 `include`로 바꾸면 실패로 잡힙니다.
- **검증**: 블록을 바꾸면 아래 명령을 돌립니다. 실패하면 종료 코드 1입니다. 검사 항목은 옥탑 지지 면적 95% 이상(`hold` 옥탑은 표시만), 측정 외곽선과의 거리 1.5 m·면적 변화 5%, 블록 사이 겹침과 틈, `supported_by`, 옥탑 바닥이 받침 슬래브와 같은지, `mass_status`, 자기교차·방향, `top_y` 식, 지상 블록 합집합과 보정 외곽선의 차이 5% 이내입니다.

```powershell
python -I -X utf8 Reference/tools/check_blocks.py Reference/campus_local.json
```

- `vworld_measurements.json`의 `blocks`는 원자료 이름(`role`, `roof_elev_m`, `base_elev_m`, `floors_from_1f_est`)을 그대로 둡니다.
- `campus_local.json`의 `blocks[]`만 위 규격입니다. 이전 커밋 878af67의 `role`/`roof_elev_m`/`base_elev_m`/`floors_from_1f_est`를 이 이름으로 바꿨습니다.

### `facade_rules.json` (P3 생성기 v2 입력, 초안)

`facades.json`의 관측을 `blocks[]`의 벽에 연결한 파일입니다. 새로 본 것은 없고, 글은 모두 `facades.json` 문장의 일부를 그대로 옮겼습니다.

```powershell
python -I -X utf8 Reference/tools/build_facade_rules.py Reference
```

```powershell
python -I -X utf8 Reference/tools/check_facade_rules.py Reference
```

`campus_local.json`의 외곽선이나 `facades.json`이 바뀌면 두 명령을 다시 돌립니다. 외곽선이 바뀐 채로 검사하면 좌표가 달라 실패합니다.

| 위치 | 필드 | 뜻 |
|---|---|---|
| `buildings[].faces[]` | `face`, `status` | 면(N/E/S/W)과 `observed` 또는 `placeholder`. **`placeholder` 면에는 값이 없고 다른 면의 값을 복사하면 안 됨** |
| | `face_conf`, `source`, `source_note`, `floors_visible`, `floors_note`, `note` | `facades.json` 그대로 |
| `zones[]` | `zone_id`, `label`, `order_from_left` | 면을 나눈 구간. 순서는 바깥에서 볼 때 왼쪽부터이고 모르면 −1. `zone_id`가 `face`인 구간은 나누지 않은 관측(면 전체에 해당) |
| | `block_ids`, `edges[]`, `map_conf`, `map_basis` | 구간이 놓인 블록과 변. **모두 추정**이고 근거는 `map_basis`. `edges`가 비면 어느 벽인지 모른다는 뜻 |
| | `bays`, `bays_conf`, `bays_note` | 베이 수. 없으면 −1, `미확보` |
| | `window_type`, `curtain_wall`, `material`, `color_note`, `entrance`와 각 `*_conf` | 관측한 말 그대로. 없으면 빈 문자열과 `미확보` |
| `zones[].bands[]` | `order_from_bottom`, `label`, `floor_from`, `floor_to`, `floors_conf`, 위의 글 필드 | 층별 구분. 층 번호는 관측한 단 수를 아래부터 센 **추정**이고 모르면 −1 |
| `walls[]` | `block_id`, `edge`, `x0`…`z1`, `length_m`, `azimuth_deg` | 그 면에 속하는 모든 지상 include 블록의 변. `edge` i는 `footprint`의 i번째 점에서 다음 점까지(0부터), 원통은 −1. 방위는 바깥쪽, 북에서 시계방향 |
| | `exposure`, `neighbor_block_id` | `outer`(바깥), `partial`(일부만 이웃과 맞닿음), `above_neighbor`(맞닿은 이웃보다 높은 부분만 보임), `hidden`(가려짐) |
| | `status`, `zone_ids` | `observed`는 관측 구간이 연결된 벽, `placeholder`는 관측이 없는 벽 |
| `rooftops[]` | `block_id`, `status` | 옥탑은 입면 관측이 없어 모두 `placeholder` |

- 면의 방위는 변의 방향에서 가장 가까운 4방위로 나눴습니다. 대각선에 가까운 벽은 `face_note`에 표시했습니다. 도서관은 약 45도로 놓여 있어 관측 기록대로 북서향을 N으로 봅니다.
- 창 크기, 간격, 깊이, 색상값은 사진에서 재지 않아 없습니다.
- 관측 면 19개와 placeholder 면 21개(정문은 면 없음)입니다. 관측이 연결된 벽은 187개 중 20개입니다. 호천관 S, 세종관 S, 누리관(N·S)은 관측은 있지만 벽을 정하지 못했습니다. 2026-12-03 대조에서 누리관 W, 배양관 W를 새로 봤고 호천관 W, 어린이집 N의 벽을 정했습니다.

## 좌표계

| 항목 | 값 |
|---|---|
| 원점 | **위도 37.5866911, 경도 127.0976238** (WGS84). OSM 캠퍼스 경계 way 416825608의 bbox 중심 |
| 축 | **+X = 동쪽, +Y = 위, +Z = 북쪽, 1 unit = 1 m** |
| 투영 | WGS84 타원체 위 국소 접평면(등장방형) |
| **기준고도** | **Y = 0 ↔ 해발 40.0 m. `Y = 해발고도 − 40.0`** (확정 규약, 2026-12-02 브레인 결정으로 48.0에서 변경) |

기준고도 40.0 m:
- VWorld 지형(해발, 한강 수면 3.4 m로 확인)으로 잰 정문 표고 39.9 m에 맞춘 고정 상수입니다. **정문은 Y −0.1**입니다.
- 변경 이력: 1차에는 30 m DEM 기준 48.0이었습니다. 2026-12-02 브레인 결정으로 40.0으로 바꾸고 모든 Y를 다시 생성했습니다(+8.0).
- 이후로는 상수를 바꾸지 않습니다. 더 좋은 DEM이 들어오면 각 지점의 Y만 갱신합니다.
- 코드 위치: `tools/build.py`의 `ELEV_DATUM`.

투영식:
- `x = (lon − lon0) · KX`, `z = (lat − lat0) · KZ`
- `KX = N·cos(lat0)·π/180 = 88,323.114 m/°`
- `KZ = M·π/180 = 110,988.670 m/°`
- N, M은 lat0에서의 묘유선·자오선 곡률반경입니다.
- 원점에서 300 m 안쪽은 오차가 1 cm 미만입니다.

외곽선(`footprint`) 규칙:
- 닫는 점을 반복하지 않은 열린 링입니다.
- **위(+Y)에서 볼 때 반시계 방향**입니다.

Unity 사용:
- `new Vector3(x, y, z)`로 그대로 넣으면 됩니다.
- Unity는 왼손 좌표계지만 +X 동, +Z 북으로 두면 위에서 본 지도가 뒤집히지 않습니다.
- 메시를 압출할 때 삼각형 감기 방향은 Unity의 시계방향(front face) 규칙에 맞춰 뒤집어야 합니다.

**위치 정확도**
- VWorld 3D에서 추적한 건물 중심과 OSM 외곽선 중심의 차이는 **0.3~2.8 m(6개 동. 외곽선 범위 자체가 다른 호천관 9.1 m, 지덕관 7.6 m와 OSM way를 합친 누리관은 제외)**입니다.
- Esri 위성사진(CE90 8.47 m)은 이보다 크게 어긋나고 건물이 기울어 보여, 위치 대조에는 쓰지 않았습니다.
- 외곽선 모양:
  - OSM 외곽선은 세부(돌출부, 포디움)가 단순화되어 있습니다.
  - `footprint_corrected`는 1.5 m 격자에서 얻은 벽을 주축에 맞춰 정리한 것입니다. 일부 구간은 계단형이 남아 있습니다(`buildings.md` 5-2절). 정리 전 외곽선은 `footprint_corrected_measured`에 있습니다.

## 출처와 라이선스

### 데이터 (이 폴더에 저장됨)

| 출처 | 쓴 곳 | 라이선스 / 이용 조건 | 프로젝트 사용 |
|---|---|---|---|
| OpenStreetMap API 0.6 (`/map?bbox=127.0950,37.5845,127.1000,37.5890`) | 외곽선, 도로, 주변 건물 | **ODbL 1.0**. "© OpenStreetMap contributors" 표기 필요. DB를 배포하면 동일조건 | 사용 가능(표기 필수). 게임 안 크레딧에 표기 |
| 서일대학교 공식 캠퍼스맵 (seoil.ac.kr/campusMap) | 층수, 층별 시설, 마커 좌표 | 학교 저작물 | 사실 정보(층수·좌표)는 근거로 사용. 사진·문구 자체는 **참고용** |
| 캠퍼스 안내도 `campus_map.webp` | 건물 번호, 배치 | © 서일대학교 (사용자 제공) | **참고용**. 리포지토리를 공개하면 제외를 검토해야 함 |
| OpenTopoData: SRTM GL1 v3 | 고도 | 퍼블릭 도메인 | 사용 가능 |
| OpenTopoData: ASTER GDEM v3 | 고도 | 무료, 출처 표기 | 사용 가능(표기) |
| 언론 보도 (대학저널, 뉴스토마토, 서울시 보도) | 흥학관 연면적, 호천관 높이 상한 | 기사 저작물 | 수치만 인용, 링크는 `buildings.md` |
| **VWorld 디지털트윈국토 웹 3D** (map.vworld.kr, API 키 없음) | 건물 지붕고, 지형 표고, 보정 외곽선 (A1, A5) | 약관 제19조: 서비스 자료 무단 저장·복제 금지. 화면에 "참고용으로만 사용" 문구 있음 | **측정한 수치와 외곽선만 기록**. 3D 메시·타일·격자 원자료·화면 캡처는 저장하지 않음. 수치 출처로 VWorld를 표기 |
| 카카오맵 로드뷰(2026-07), 장소 정보 | 입면·출입구 관찰, 도로명주소 (A3) | 약관상 복제·2차 이용 금지 | 화면으로만 보고 관측 메모만 기록. 이미지는 저장하지 않음 |
| 정림건축 프로젝트 페이지 (흥학관 및 운동장 부대시설) | 연면적·건축면적·규모·단차 설명 (A4) | 설계사 저작물 | 수치만 인용. 도면·사진은 저장하지 않음 |

### 항공·위성 영상 (저장하지 않음, 목록만)

| 소스 | 최신성/해상도 | 라이선스 판단 | 결론 |
|---|---|---|---|
| Esri World Imagery (Maxar/Vantor WV02) | **2026-01-21**, 0.5 m, 수평 정확도 8.47 m | Esri 이용약관: 서비스 안에서 표시·참고만 허용. 타일 저장·텍스처 재사용은 별도 라이선스 필요 | **참고용만**. 이번에 화면으로만 대조함 |
| Google 지도/어스 위성, Photorealistic 3D Tiles | 최신, 고해상도 | Google 약관상 영상·3D를 추출해 다른 제품에 쓰는 것 금지. 3D Tiles는 API 키 필요 + 오프라인 저장 금지 | **참고용만** |
| 네이버·카카오 위성/스카이뷰/로드뷰 | 최신, 고해상도. 로드뷰는 외관·옹벽 확인에 최적 | 약관상 복제·2차 이용 금지. 네이버 지도는 작업용 브라우저에서 차단됨 | **사람이 직접 보는 참고용**. 외관 확인에 가장 유용 |
| VWorld 영상지도 (국토지리정보원 정사영상) | 최신 항공정사, 약 0.25 m | **API 키 필요**. 약관 제19조: 무단 저장·복제·변경 금지. 다운로드 자료는 개별 라이선스를 따름. 캡처를 쓰면 출처 표기 의무 | **참고용**. 텍스처로 쓰려면 개별 라이선스 확인 필요 |
| 국토지리정보원 항공사진·정사영상 (국토정보플랫폼) | 연차별 항공촬영 | 무료 다운로드(로그인). 공공누리 유형은 자료별로 확인 필요 | **텍스처로 쓸 수 있을 가능성이 가장 높음**. 사용자 다운로드와 라이선스 확인 필요 |
| Mapillary 거리 사진 | 범위 미확인 | CC BY-SA 4.0 | 범위를 확인하지 않음. 외관 참고 후보 |

**결론**
- 지금 바로 **텍스처로 쓸 수 있는 영상은 없습니다.**
- PLAN 2.5에 따라 외관 텍스처는 **CC0 PBR 소스**(ambientCG, Poly Haven 등)를 실제 색에 맞춰 보정합니다. 위 영상과 로드뷰는 색·형태 참고용으로만 씁니다.

## 남은 공백 (구하지 못한 값)

**보강으로 메운 것**
- 건물 높이·층고·1층 레벨: **관측**(VWorld 3D, ±2 m)
- 지형·단: **관측**(VWorld 지형)
- U01 정체: **관측 기반 추정**(누리관 주동) → B06에 통합
- 건물정보 팝업(GIS건물통합정보, A6): 호천관·세종관 높이 **확정**, 그 밖은 참고 또는 미채택(`buildings.md` 3절)
- 정문: 차단기 게이트 **관측**. 경비 부스 유무는 **미확인**(2026-12-03 정정)
- 지덕관·호천관 외곽선 보정안: **관측**

**남은 공백** (블록 면적 차이, 지덕관 OSM 과대, 층수를 다시 볼 블록은 `buildings.md` 5-1절)

| # | 항목 | 상태 |
|---|---|---|
| 1 | 공식 높이·연면적(건축물대장) | **미확보**. 관측 높이로 대체 |
| 2 | 옹벽선의 정확한 평면 위치와 계단 단 수 | **미확보**. 높이차와 대략 위치만 관측(`terrain.md` 3절). 5 m DEM·1:1000 수치지형도로 개선 가능 |
| 3 | 출입구 위치: 서일관·누리관·도서관 | **미확보**. 로드뷰가 캠퍼스 안까지 없음 |
| 4 | 그림자 기반 높이 교차검증(A2) | **불가**. 위성사진 촬영 시각이 없음. 아파트 보정으로 대체 |
| 5 | 층별 평면도 | **미확보** |
| 6 | 입면 창 개수 | 공식 사진에 보이는 한 면만 관측. 나머지 면은 **미확보**(`facades.md`) |
| 7 | 외장 색·재질의 정확한 값 | 정성 관측만 있음 |
| 8 | 설계 도면(단면·입면) | 공개 자료에서 찾지 못함(`buildings.md` 3절 A4) |
| 9 | 캠퍼스 서쪽 주택가 외곽선 | OSM에 거의 없음(배경용) |

**브레인 결정 반영 (2026-12-02)**
- 기준고도 48.0 → **40.0**
- 부설어린이집 → **`B11_Kindergarten`**으로 모델링 대상에 포함
- U01 → **`B06_Nuri`에 통합**. `blocks[]`로 저층 날개와 7층 주동을 나눠 표현

현장 사진·실측은 PLAN D2에 따라 이번 단계에서 요청하지 않습니다. 후반 품질 향상 단계에서 위 공백을 메우는 데 씁니다.

## 바이너리·대용량 파일 (Git LFS 대상 검토)

| 파일 | 크기 | 종류 |
|---|---|---|
| `campus_map.webp` | 40,788 B (약 40 KB) | 이미지 (바이너리) |
| `raw/osm_map_20261202.osm` | 약 520 KB | 텍스트 XML |
| `campus.geojson` | 약 160 KB | 텍스트 JSON |
| `campus_local.json` | 약 176 KB | 텍스트 JSON |
| `vworld_measurements.json` | 약 32 KB | 텍스트 JSON |
| `campus_plan.svg` | 약 40 KB | 텍스트 SVG |
| `terrain_dem30m.json` | 약 19 KB | 텍스트 JSON |

바이너리 파일은 `campus_map.webp` 하나뿐입니다. DEM 래스터·영상 파일은 저장하지 않았습니다.

## 필요하면 쓸 수 있는 것 (선택, 브레인 경유. 이번 단계에서는 요청하지 않음)
- 공공데이터포털 API 키(건축물대장) 또는 VWorld API 키. 높이·층수·연면적을 공식 값으로 채울 수 있습니다.
- 국토정보플랫폼에서 받은 5 m DEM과 1:1000 수치지형도(로그인 다운로드). 단·옹벽을 실측값으로 바꿀 수 있습니다.
- 학교 캠퍼스맵의 건물 사진 10장(공식 사이트)을 `Reference/photos/`에 참고용으로 받아 둘지 여부. 받으면 LFS 대상입니다.
