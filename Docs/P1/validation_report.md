# P1 검증 보고서 (자동 생성)

메뉴 `MakeSchool/전체 재생성` 또는 `MakeSchool/검증/보고서 작성`이 이 파일을 다시 씁니다. 손으로 고치지 마세요.

- 데이터 출처: `2ee981c0aea23a99a4e35159339991e8d3808024` (`Assets/_Project/Data/data_source.json`)
- 데이터 기준고도 40.0 m → 프로젝트 Y = 해발 − 40.0 (보정 +0.0)
- 건물 11개, 블록 43개, 주변 건물 385개 (높이 있는 것 384개)

## 0. 요약: 이 수치가 말하는 것과 말하지 않는 것

- 높이 차 0.00 m, 평면 오차 0.000 m는 **생성 메시가 입력 블록 데이터와 같다는 뜻일 뿐, 현실과의 오차가 아닙니다.**
- 현실과의 오차는 이 보고서로 알 수 없습니다. 블록 데이터는 VWorld 3D에서 뽑은 1.5 m 격자 측정(높이 ±2 m)을 P0가 건물 주축에 맞춰 정리한 외곽선입니다. 생성기는 외곽선을 바꾸지 않습니다.
- 정리한 외곽선과 측정 외곽선의 거리: 최대 3.92 m. 1.5 m를 넘는 블록: B02_Hocheon#286 1.67 m, B02_Hocheon#290 1.67 m, B07_Library#31 3.92 m. (도서관 #31은 측정 외곽선이 원통 계단 타워를 포함해서 차이가 큼)
- 독립 자료인 OSM 외곽선과의 차이(OSM 꼭짓점에서 블록 외곽선까지 최대 거리): B05_Jideok 22.8 m, B02_Hocheon 13.5 m, B01_Heunghak 4.0 m, B08_Baeyang 3.8 m, B03_Sejong 2.8 m, B07_Library 2.4 m, B04_Seoil 2.4 m, B06_Nuri 2.3 m, B09_Club 1.6 m. 어느 쪽이 맞는지는 이 수치로 판단할 수 없습니다.
- **도로·보도 폭과 계단 단 수는 실측이 아니라 임시값(추정(임시))입니다** (7절).
- **입면의 창 치수·간격·색과 LOD 전환값은 실측이 아니라 임시값(추정(임시))입니다** (4절 입면).
- **고리 두께나 물린 층 깊이에 실측이 아닌 임시값(추정(임시))을 쓴 블록이 있습니다** (4절).
- 위성사진·로드뷰와의 대조는 아직 하지 않았습니다.

## 1. 블록 높이: 생성 메시 vs 데이터

| 건물 | 블록 | kind | 지상/지하 | 1층 Y | 지붕 슬래브 Y | 데이터 top_y | 메시 최고 Y | Δ | 메시 바닥 Y | 평면 오차 max (m) |
|---|---|---|---|---|---|---|---|---|---|---|
| B01_Heunghak | B01_Heunghak#214 | main | 4/2 | 8.50 | 25.10 | 26.30 | 26.30 | +0.00 | 0.30 | 0.000 |
| B02_Hocheon | B02_Hocheon#286 | main | 11/1 | 0.00 | 39.10 | 40.30 | 40.30 | +0.00 | -3.60 | 0.000 |
| B02_Hocheon | B02_Hocheon#283 | wing | 9/1 | 0.00 | 31.50 | 32.70 | 32.70 | +0.00 | -3.60 | 0.000 |
| B02_Hocheon | B02_Hocheon#311 | wing | 3/1 | 0.00 | 11.10 | 12.30 | 12.30 | +0.00 | -3.60 | 0.000 |
| B02_Hocheon | B02_Hocheon#290 | wing | 10/1 | 0.00 | 35.90 | 37.10 | 37.10 | +0.00 | -3.60 | 0.000 |
| B02_Hocheon | B02_Hocheon#324 | wing | 4/1 | 0.00 | 14.10 | 15.30 | 15.30 | +0.00 | -3.60 | 0.000 |
| B02_Hocheon | B02_Hocheon#284p | rooftop | 1/0 | 39.10 | 44.40 | 44.40 | 44.40 | +0.00 | 39.10 | 0.000 |
| B03_Sejong | B03_Sejong#174 | main | 9/1 | 11.50 | 40.40 | 41.60 | 41.60 | +0.00 | 7.90 | 0.000 |
| B03_Sejong | B03_Sejong#197 | stair_core | 1/0 | 40.40 | 45.00 | 45.00 | 45.00 | +0.00 | 40.40 | 0.000 |
| B03_Sejong | B03_Sejong#172 | stair_core | 1/0 | 40.40 | 45.00 | 45.00 | 45.00 | +0.00 | 40.40 | 0.000 |
| B04_Seoil | B04_Seoil#79 | main | 6/0 | 14.00 | 32.70 | 33.90 | 33.90 | +0.00 | 12.62 | 0.000 |
| B04_Seoil | B04_Seoil#73 | rooftop | 1/0 | 32.70 | 37.00 | 37.00 | 37.00 | +0.00 | 32.70 | 0.000 |
| B04_Seoil | B04_Seoil#ring | rooftop | 1/0 | 32.70 | 36.50 | 36.50 | 36.50 | +0.00 | 32.70 | 0.000 |
| B04_Seoil | B04_Seoil#pediment | rooftop | 1/0 | 32.70 | 34.70 | 38.30 | 38.30 | +0.00 | 32.70 | 0.000 |
| B05_Jideok | B05_Jideok#90 | main | 7/1 | 14.70 | 35.70 | 36.90 | 36.90 | +0.00 | 11.50 | 0.000 |
| B05_Jideok | B05_Jideok#75 | wing | 5/1 | 14.70 | 30.90 | 32.10 | 32.10 | +0.00 | 11.50 | 0.000 |
| B05_Jideok | B05_Jideok#136 | wing | 6/1 | 14.70 | 32.20 | 33.40 | 33.40 | +0.00 | 11.50 | 0.000 |
| B05_Jideok | B05_Jideok#132 | rooftop | 1/0 | 35.70 | 40.30 | 40.30 | 40.30 | +0.00 | 35.70 | 0.000 |
| B05_Jideok | B05_Jideok#121 | rooftop | 1/0 | 35.70 | 42.20 | 42.20 | 42.20 | +0.00 | 35.70 | 0.000 |
| B06_Nuri | B06_Nuri#77 | main | 7/1 | 9.50 | 32.60 | 33.80 | 33.80 | +0.00 | 5.90 | 0.000 |
| B06_Nuri | B06_Nuri#94 | wing | 4/1 | 9.50 | 21.30 | 22.50 | 22.50 | +0.00 | 5.90 | 0.000 |
| B06_Nuri | B06_Nuri#141 | wing | 1/1 | 9.50 | 13.60 | 14.80 | 14.80 | +0.00 | 5.90 | 0.000 |
| B06_Nuri | B06_Nuri#110 | wing | 7/1 | 9.50 | 32.50 | 33.70 | 33.70 | +0.00 | 5.90 | 0.000 |
| B06_Nuri | B06_Nuri#102 | rooftop | 1/0 | 32.60 | 38.80 | 38.80 | 38.80 | +0.00 | 32.60 | 0.000 |
| B07_Library | B07_Library#31 | main | 12/0 | 16.40 | 60.20 | 61.40 | 61.40 | +0.00 | 16.40 | 0.000 |
| B07_Library | B07_Library#51 | rooftop | 1/0 | 60.20 | 64.30 | 64.30 | 64.30 | +0.00 | 60.20 | 0.000 |
| B07_Library | B07_Library#39 | rooftop | 1/0 | 60.20 | 64.20 | 64.20 | 64.20 | +0.00 | 60.20 | 0.000 |
| B07_Library | B07_Library#cylinder | stair_core | 12/0 | 16.40 | 60.20 | 61.40 | 61.40 | +0.00 | 16.40 | 0.000 |
| B08_Baeyang | B08_Baeyang#1 | main | 6/3 | 19.30 | 41.30 | 42.50 | 42.50 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#26 | wing | 4/3 | 19.30 | 33.40 | 34.60 | 34.60 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#15 | wing | 6/3 | 19.30 | 41.20 | 42.40 | 42.40 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#4 | pavilion | 7/3 | 19.30 | 50.40 | 55.10 | 55.10 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#4se | pavilion | 7/3 | 19.30 | 48.50 | 49.70 | 49.70 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#63 | wing | 5/3 | 19.30 | 36.30 | 37.50 | 37.50 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#24 | pavilion | 7/3 | 19.30 | 48.60 | 49.80 | 49.80 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#9 | pavilion | 7/3 | 19.30 | 48.70 | 49.90 | 49.90 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#4nw | pavilion | 7/3 | 19.30 | 48.60 | 49.80 | 49.80 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#4w | pavilion | 7/3 | 19.30 | 46.40 | 47.60 | 47.60 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#4e | pavilion | 7/3 | 19.30 | 46.40 | 47.60 | 47.60 | +0.00 | 10.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#21 | rooftop | 1/0 | 41.30 | 46.40 | 46.40 | 46.40 | +0.00 | 41.30 | 0.000 |
| B08_Baeyang | B08_Baeyang#3 | rooftop | 1/0 | 41.30 | 45.40 | 45.40 | 45.40 | +0.00 | 41.30 | 0.000 |
| B09_Club | B09_Club#162 | main | 2/2 | 8.00 | 15.80 | 17.00 | 17.00 | +0.00 | 0.20 | 0.000 |
| B11_Kindergarten | B11_Kindergarten#227 | main | 4/0 | -0.50 | 12.50 | 13.70 | 13.70 | +0.00 | -1.59 | 0.000 |

**최대 높이 차 0.00 m, 메시↔블록 외곽선 최대 거리(양방향) 0.000 m.** (메시 바닥이 1층·지하보다 낮은 것은 기초 스커트)

## 2. 평면: 블록 합 vs 외곽선 데이터

보정안(VWorld)·OSM 외곽선의 각 꼭짓점에서 가장 가까운 블록 외곽선 변까지의 거리. 블록은 P0가 보정안과 함께 정리한 것이라 보정안과는 0에 가까워야 한다. OSM과의 차는 데이터 간 차이(참고).

| 건물 | 블록 합 면적 ㎡ | 보정안 ㎡ | OSM ㎡ | 보정안 꼭짓점→블록 평균/최대 m | OSM 꼭짓점→블록 평균/최대 m | OSM↔보정안 중심 차 m |
|---|---|---|---|---|---|---|
| B01_Heunghak | 722 | 722 | 596 | 0.00 / 0.00 | 2.14 / 3.99 | 3.07 |
| B02_Hocheon | 1159 | 1159 | 1027 | 0.00 / 0.00 | 6.00 / 13.50 | 9.31 |
| B03_Sejong | 439 | 439 | 455 | 0.00 / 0.00 | 0.95 / 2.84 | 0.04 |
| B04_Seoil | 894 | 894 | 878 | 0.00 / 0.00 | 1.45 / 2.35 | 2.14 |
| B05_Jideok | 848 | 848 | 1323 | 0.00 / 0.00 | 8.95 / 22.75 | 7.66 |
| B06_Nuri | 970 | 970 | 484 | 0.00 / 0.00 | 1.09 / 2.29 | 5.40 |
| B07_Library | 624 | 532 | 550 | 0.00 / 0.00 | 0.62 / 2.41 | 1.42 |
| B08_Baeyang | 1733 | 1779 | 1670 | 0.11 / 2.05 | 1.46 / 3.83 | 1.75 |
| B09_Club | 494 | 494 | 468 | 0.00 / 0.00 | 0.80 / 1.65 | 1.26 |
| B10_MainGate | 0 | – | – | – / – | – / – | – |
| B11_Kindergarten | 262 | 262 | 262 | 0.00 / 0.00 | 0.00 / 0.00 | 0.00 |

### 정리한 외곽선 vs 측정 외곽선 (footprint vs footprint_measured)

생성은 `footprint`만 쓴다. `footprint_measured`(1.5 m 칸 경계)는 여기서 비교만 한다. 거리는 양방향 꼭짓점→변 최대값. 보류 블록 제외.

| 블록 | footprint_status | 꼭짓점 수 측정→정리 | 최대 거리 m | 면적 측정→정리 ㎡ |
|---|---|---|---|---|
| B01_Heunghak#214 | straightened | 26→4 | 1.11 | 727→722 |
| B02_Hocheon#286 | straight_aerial | 40→8 | 1.67 | 718→722 |
| B02_Hocheon#283 | straight_aerial | 19→4 | 1.13 | 268→270 |
| B02_Hocheon#311 | straight_aerial | 27→6 | 1.35 | 56→59 |
| B02_Hocheon#290 | straight_aerial | 22→4 | 1.67 | 54→56 |
| B02_Hocheon#324 | straight_aerial | 6→4 | 1.48 | 56→54 |
| B02_Hocheon#284p | straightened | 13→7 | 1.25 | 135→135 |
| B03_Sejong#174 | straightened_except_spots | 26→10 | 1.29 | 432→439 |
| B03_Sejong#197 | straightened | 8→6 | 0.90 | 61→59 |
| B03_Sejong#172 | measured_simplified | 9→6 | 0.67 | 43→43 |
| B04_Seoil#79 | straightened | 31→10 | 1.03 | 891→894 |
| B04_Seoil#73 | straightened | 13→4 | 0.81 | 104→101 |
| B04_Seoil#ring | curve | – | – | – |
| B04_Seoil#pediment | straight_aerial | 4→4 | 0.84 | 16→15 |
| B05_Jideok#90 | straight_aerial | 52→9 | 1.48 | 587→584 |
| B05_Jideok#75 | straight_aerial | 38→8 | 1.29 | 214→213 |
| B05_Jideok#136 | straight_aerial | 19→4 | 1.09 | 52→50 |
| B05_Jideok#132 | straightened | 10→4 | 0.99 | 36→37 |
| B05_Jideok#121 | straightened | 12→4 | 1.27 | 32→31 |
| B06_Nuri#77 | straightened | 60→12 | 1.16 | 416→415 |
| B06_Nuri#94 | straightened | 54→8 | 1.15 | 365→370 |
| B06_Nuri#141 | straightened_except_spots | 24→9 | 1.29 | 99→100 |
| B06_Nuri#110 | straightened | 18→6 | 1.19 | 83→85 |
| B06_Nuri#102 | measured_simplified | 16→9 | 1.14 | 45→43 |
| B07_Library#31 | straightened_except_spots | 66→9 | 3.92 | 556→532 |
| B07_Library#51 | straightened | 28→8 | 1.09 | 45→45 |
| B07_Library#39 | straightened | 17→4 | 1.28 | 27→26 |
| B07_Library#cylinder | curve | – | – | – |
| B08_Baeyang#1 | straightened_except_spots | 88→14 | 1.47 | 644→652 |
| B08_Baeyang#26 | straightened_except_spots | 58→10 | 1.39 | 446→436 |
| B08_Baeyang#15 | straightened | 34→4 | 1.39 | 250→251 |
| B08_Baeyang#4 | straight_aerial | 32→4 | 1.00 | 196→196 |
| B08_Baeyang#4se | straight_aerial | 14→4 | 0.97 | 32→31 |
| B08_Baeyang#63 | measured_simplified | 10→4 | 0.82 | 29→29 |
| B08_Baeyang#24 | straight_aerial | 13→4 | 0.85 | 29→29 |
| B08_Baeyang#9 | straight_aerial | 12→4 | 0.95 | 29→29 |
| B08_Baeyang#4nw | straight_aerial | 12→4 | 0.94 | 27→27 |
| B08_Baeyang#4w | straight_aerial | 14→4 | 1.00 | 27→26 |
| B08_Baeyang#4e | straight_aerial | 9→4 | 1.00 | 27→26 |
| B08_Baeyang#21 | straightened | 30→4 | 0.76 | 81→81 |
| B08_Baeyang#3 | curve | – | – | – |
| B09_Club#162 | straight_aerial | 57→4 | 1.46 | 500→494 |
| B11_Kindergarten#227 | straight_aerial | 54→7 | 1.44 | 263→262 |

## 3. 지형 ↔ 건물 레벨

출입구: 지형 표면 Y(생성) vs 관측 지면 Y, 그리고 가장 가까운 층 바닥과의 차 (계단·경사로가 필요한 높이). 출입구 지면 표고는 지형 제어점이기도 하므로, 단 밖에서 Δ≈0은 구성상 당연하며 독립 검증이 아니다.

| 건물 | 출입구 (x, z) | 관측 지면 Y | 생성 지형 Y | Δ | 가장 가까운 층 | 층 바닥 Y | 층과의 차 | 상태 |
|---|---|---|---|---|---|---|---|---|
| B01_Heunghak | (8.7, 59.0) | 0.50 | 0.50 | +0.00 | B2 | 0.30 | +0.20 | 한 단 이내 |
| B01_Heunghak | (45.7, 67.9) | 7.10 | 7.10 | +0.00 | 1F | 8.50 | -1.40 | **확인 필요** |
| B01_Heunghak | (15.0, 77.0) | 0.40 | 0.69 | +0.29 | B2 | 0.30 | +0.39 | 후보 (마커만, 지형 제어점 아님) |
| B02_Hocheon | (24.6, 105.0) | 0.00 | 0.00 | +0.00 | 1F | 0.00 | +0.00 | 한 단 이내 |
| B02_Hocheon | (28.0, 117.0) | – | -0.46 | – | 1F | 0.00 | -0.46 | 후보 (마커만, 지형 제어점 아님) |
| B03_Sejong | (58.7, 31.1) | 11.40 | 11.40 | +0.00 | 1F | 11.50 | -0.10 | 한 단 이내 |
| B04_Seoil | (14.4, -38.7) | 14.20 | 14.20 | +0.00 | 1F | 14.00 | +0.20 | 한 단 이내 |
| B05_Jideok | (-27.0, -22.5) | 11.50 | 11.51 | +0.01 | B1 | 11.50 | +0.01 | 한 단 이내 |
| B05_Jideok | (-33.2, -79.2) | 14.70 | 14.86 | +0.16 | 1F | 14.70 | +0.16 | 한 단 이내 |
| B06_Nuri | (-65.5, -66.0) | 8.30 | 9.39 | +1.09 | 1F | 9.50 | -0.11 | 후보 (마커만, 지형 제어점 아님) |
| B06_Nuri | (-60.5, -73.0) | 10.10 | 11.20 | +1.10 | 2F | 12.80 | -1.60 | 후보 (마커만, 지형 제어점 아님) |
| B07_Library | (0.2, -79.0) | 16.40 | 16.40 | +0.00 | 1F | 16.40 | +0.00 | 한 단 이내 |
| B08_Baeyang | (-39.5, -102.5) | 19.30 | 19.30 | +0.00 | 1F | 19.30 | +0.00 | 한 단 이내 |
| B08_Baeyang | (-62.5, -77.8) | 10.20 | 10.20 | +0.00 | B3 | 10.30 | -0.10 | 한 단 이내 |
| B08_Baeyang | (-42.5, -108.0) | 19.40 | 19.40 | +0.00 | 1F | 19.30 | +0.10 | 한 단 이내 |
| B09_Club | (-19.4, 17.1) | 4.10 | 4.10 | +0.00 | B1 | 4.10 | +0.00 | 한 단 이내 |
| B09_Club | (-9.4, 1.8) | – | 12.00 | – | 2F | 11.90 | +0.10 | 후보 (마커만, 지형 제어점 아님) |

"확인 필요"는 지면과 가장 가까운 층 바닥이 0.35 m 넘게 다른 곳입니다. 계단·경사로가 있는지, 출입구 위치나 층 레벨이 틀렸는지 알 수 없어 값을 맞추지 않고 남겨 둡니다.

외곽선을 따라 1 m 간격 지형 표면: 1층 바닥 대비 최저/최고 (음수 = 지형이 1층보다 낮음 → 지하층 노출 또는 계단).

| 건물 | 블록 | 1층 Y | 지형 최저 Y | 지형 최고 Y | 최저−1층 | 최고−1층 | 데이터 lowest_ground_y |
|---|---|---|---|---|---|---|---|
| B01_Heunghak | B01_Heunghak#214 | 8.50 | 0.43 | 12.11 | -8.1 | +3.6 | 0.50 |
| B02_Hocheon | B02_Hocheon#286 | 0.00 | -0.32 | 4.30 | -0.3 | +4.3 | -0.40 |
| B02_Hocheon | B02_Hocheon#283 | 0.00 | 1.03 | 4.66 | +1.0 | +4.7 | 0.00 |
| B02_Hocheon | B02_Hocheon#311 | 0.00 | -0.55 | 0.26 | -0.6 | +0.3 | -0.70 |
| B02_Hocheon | B02_Hocheon#290 | 0.00 | -0.37 | 1.18 | -0.4 | +1.2 | -0.50 |
| B02_Hocheon | B02_Hocheon#324 | 0.00 | 0.70 | 2.01 | +0.7 | +2.0 | 0.00 |
| B03_Sejong | B03_Sejong#174 | 11.50 | 11.36 | 13.75 | -0.1 | +2.3 | 11.40 |
| B04_Seoil | B04_Seoil#79 | 14.00 | 12.91 | 21.44 | -1.1 | +7.4 | 14.00 |
| B05_Jideok | B05_Jideok#90 | 14.70 | 11.47 | 15.36 | -3.2 | +0.7 | 12.60 |
| B05_Jideok | B05_Jideok#75 | 14.70 | 12.82 | 15.07 | -1.9 | +0.4 | 13.30 |
| B05_Jideok | B05_Jideok#136 | 14.70 | 11.50 | 12.80 | -3.2 | -1.9 | 12.30 |
| B06_Nuri | B06_Nuri#77 | 9.50 | 8.33 | 11.51 | -1.2 | +2.0 | 9.00 |
| B06_Nuri | B06_Nuri#94 | 9.50 | 8.04 | 10.45 | -1.5 | +1.0 | 8.10 |
| B06_Nuri | B06_Nuri#141 | 9.50 | 7.94 | 10.50 | -1.6 | +1.0 | 8.10 |
| B06_Nuri | B06_Nuri#110 | 9.50 | 8.53 | 10.02 | -1.0 | +0.5 | 8.90 |
| B07_Library | B07_Library#31 | 16.40 | 16.49 | 23.75 | +0.1 | +7.3 | 17.80 |
| B07_Library | B07_Library#cylinder | 16.40 | 16.38 | 19.15 | +0.0 | +2.8 | 16.40 |
| B08_Baeyang | B08_Baeyang#1 | 19.30 | 19.25 | 25.49 | -0.1 | +6.2 | 19.30 |
| B08_Baeyang | B08_Baeyang#26 | 19.30 | 10.31 | 16.49 | -9.0 | -2.8 | 10.40 |
| B08_Baeyang | B08_Baeyang#15 | 19.30 | 13.62 | 17.98 | -5.7 | -1.3 | 14.30 |
| B08_Baeyang | B08_Baeyang#4 | 19.30 | 17.73 | 19.84 | -1.6 | +0.5 | 18.60 |
| B08_Baeyang | B08_Baeyang#4se | 19.30 | 18.98 | 20.62 | -0.3 | +1.3 | 18.80 |
| B08_Baeyang | B08_Baeyang#63 | 19.30 | 11.02 | 13.73 | -8.3 | -5.6 | 10.60 |
| B08_Baeyang | B08_Baeyang#24 | 19.30 | 19.19 | 20.31 | -0.1 | +1.0 | 19.20 |
| B08_Baeyang | B08_Baeyang#9 | 19.30 | 17.68 | 18.66 | -1.6 | -0.6 | 18.10 |
| B08_Baeyang | B08_Baeyang#4nw | 19.30 | 16.73 | 18.48 | -2.6 | -0.8 | 19.20 |
| B08_Baeyang | B08_Baeyang#4w | 19.30 | 17.37 | 18.51 | -1.9 | -0.8 | 18.50 |
| B08_Baeyang | B08_Baeyang#4e | 19.30 | 18.97 | 19.98 | -0.3 | +0.7 | 18.90 |
| B09_Club | B09_Club#162 | 8.00 | 2.31 | 12.00 | -5.7 | +4.0 | 1.90 |
| B11_Kindergarten | B11_Kindergarten#227 | -0.50 | -1.19 | 3.05 | -0.7 | +3.5 | -0.80 |

## 4. 옥탑 지지 검사

옥탑·계단실처럼 다른 블록 위에 서는 블록의 면적 중 아래 몸통 외곽선이 받치는 비율 (0.5 m 표본). 95% 미만이면 몸통에 구멍이 있다는 뜻이며 데이터(P0)를 고쳐야 한다.

| 건물 | 블록 | kind | 면적 ㎡ | supported_by | 받침 비율 | 1층 Y − 지지 슬래브 Y | 판정 |
|---|---|---|---|---|---|---|---|
| B02_Hocheon | B02_Hocheon#284p | rooftop | 135 | B02_Hocheon#286 | 100% | 0.00 | 통과 |
| B03_Sejong | B03_Sejong#197 | stair_core | 59 | B03_Sejong#174 | 100% | 0.00 | 통과 |
| B03_Sejong | B03_Sejong#172 | stair_core | 43 | B03_Sejong#174 | 96% | 0.00 | 통과 |
| B04_Seoil | B04_Seoil#73 | rooftop | 101 | B04_Seoil#79 | 100% | 0.00 | 통과 |
| B04_Seoil | B04_Seoil#ring | rooftop | 20 | B04_Seoil#79 | 100% | 0.00 | 통과 |
| B04_Seoil | B04_Seoil#pediment | rooftop | 15 | B04_Seoil#79 | 100% | 0.00 | 통과 |
| B05_Jideok | B05_Jideok#132 | rooftop | 37 | B05_Jideok#90 | 100% | 0.00 | 통과 |
| B05_Jideok | B05_Jideok#121 | rooftop | 31 | B05_Jideok#90 | 99% | 0.00 | 통과 |
| B06_Nuri | B06_Nuri#102 | rooftop | 43 | B06_Nuri#77 | 96% | 0.00 | 통과 |
| B07_Library | B07_Library#51 | rooftop | 45 | B07_Library#31 | 100% | 0.00 | 통과 |
| B07_Library | B07_Library#39 | rooftop | 26 | B07_Library#31 | 100% | 0.00 | 통과 |
| B08_Baeyang | B08_Baeyang#21 | rooftop | 81 | B08_Baeyang#1 | 100% | 0.00 | 통과 |
| B08_Baeyang | B08_Baeyang#3 | rooftop | 47 | B08_Baeyang#1 | 97% | 0.00 | 통과 |

### 박공·고리·물린 층

미확보 치수는 `Assets/_Project/Data/shape_defaults.json`의 임시값을 쓴다. **실측이 아니다.**

| 블록 | 모양 | 값 | 임시 치수 | 근거 |
|---|---|---|---|---|
| B01_Heunghak#214 | 물린 층 | Y 0.00~3.70, 변 2/2개 적용 | **깊이 0.60 m 추정(임시)** | 모양은 관측(기둥이 드러난 유리 층), Y 경계는 추정(±1 m), 물린 깊이 미확보 카카오 로드뷰 2026-07 (comparison.md A2, A3) |
| B01_Heunghak#214 | 물린 층 | Y 12.65~16.80, 변 2/2개 적용 | **깊이 0.60 m 추정(임시)** | 모양은 관측(기둥만 보이는 열린 층), Y는 추정: 2층 바닥~3층 바닥(층고 모델 값, 판정 근거 floor_basis), 물린 깊이 미확보 카카오 로드뷰 2026-07 (comparison.md A2, A3), 사용자 설명(2026-12-11), 사용자 제공 항공 사진 7 |
| B04_Seoil#ring | 고리 | 바깥 반지름 6.80, 안쪽 6.30 | **두께 0.50 m 추정(임시)** |  |
| B04_Seoil#pediment | 박공 | 처마 Y 34.70, 용마루 Y 38.30 | – | 관측 (VWorld 칸 74.7~78.3 m, 공식 사진의 삼각 박공) |
| B06_Nuri#77 | 물린 층 | Y 9.50~16.10, 변 1/1개 적용 | – (데이터 2.50 m) | 모양은 관측(흰 원기둥 뒤로 물린 2개 층 높이 녹색 유리 벽), y0 = 1층 바닥(유리 출입구가 86길 보도와 거의 같은 높이), Y 위끝은 추정(±1 m) 사용자 제공 거리뷰 3(2026-03 촬영), 4(2026-06 촬영). 촬영점·방위는 compare_views.json SV3·SV4 |
| B06_Nuri#77 | 물린 층 | Y 10.90~16.10, 변 1/2개 적용 | – (데이터 6.50 m) | 모양은 관측(기둥만 있는 열린 통로), y0 = 통로 바닥의 가장 낮은 값(북쪽 끝 10.9, 바닥면은 pilotis.floor_y_south/north), Y 위끝은 추정(±1 m) 사용자 제공 거리뷰 3(2026-03 촬영), 4(2026-06 촬영). 촬영점·방위는 compare_views.json SV3·SV4 |
| B08_Baeyang#4 | 박공 | 처마 Y 50.40, 용마루 Y 55.10 | – | 관측 (VWorld 격자에 두 경사면을 맞춤, 잔차 0.05 m. 항공사진의 박공과 일치) |

### 입면 (P3 v2, 관측 면만)

입력: `facade_rules.json` (draft-1, P0 `78207a55d492f7e7809782cb25f103f01992caae`). 관측 면 19개를 적용하고, placeholder 면 21개(벽 82개)에는 같은 건물 관측 패턴(없으면 강의동 기본값)을 추정으로 적용합니다(22단계, 아래 표 "추정" 줄).

창 크기·간격·창턱 높이·멀리언 간격·유리 띄움과 색은 사진에서 재지 않은 값입니다: `facade_defaults.json`, `material_palette.json`의 **추정(임시)**. 벽을 뚫지 않아 창 깊이는 없습니다.

| 건물 | 면 | 구역 | 벽 | 처리 |
|---|---|---|---|---|
| B01_Heunghak | N | main | B01_Heunghak#214 변 3 | 커튼월 "세로 프레임 + 유리" |
| B01_Heunghak | W | main | B01_Heunghak#214 변 0 | 같은 변에 위치를 모르는 구역 2개 → 적용 안 함 |
| B01_Heunghak | W | south_base | B01_Heunghak#214 변 0 | 같은 변에 위치를 모르는 구역 2개 → 적용 안 함 |
| B02_Hocheon | N | tower | B02_Hocheon#286 변 4 | 패턴 vertical_staggered — 관측 배치(facade_rules 8e582b8 B02 N tower window_type (로드뷰 N1 최대 확대, 위쪽 2개 층)): 층마다 3개, 동쪽 1열 고정, 나머지 묶음이 층마다 서쪽으로 1칸(관측), 창 폭 합 = 면 폭 × 0.2(관측), 높이 = 층 높이 × 0.875(관측, 층 연결은 추정), 묶음 간격·아래층 연장은 추정(임시) |
| B02_Hocheon | N | tower | B02_Hocheon#286 변 5 | 패턴 vertical_staggered — 관측 배치(facade_rules 8e582b8 B02 N tower window_type (로드뷰 N1 최대 확대, 위쪽 2개 층)): 층마다 3개, 동쪽 1열 고정, 나머지 묶음이 층마다 서쪽으로 1칸(관측), 창 폭 합 = 면 폭 × 0.2(관측), 높이 = 층 높이 × 0.875(관측, 층 연결은 추정), 묶음 간격·아래층 연장은 추정(임시) |
| B02_Hocheon | S | left | B02_Hocheon#290 변 0 | 베이 미확보 → 가로 띠창 "왼쪽 구간: 층마다 3~5쪽 창" |
| B02_Hocheon | S | left | B02_Hocheon#286 변 0 | 같은 변에 위치를 모르는 구역 3개 → 적용 안 함 |
| B02_Hocheon | S | middle | B02_Hocheon#286 변 0 | 같은 변에 위치를 모르는 구역 3개 → 적용 안 함 |
| B02_Hocheon | S | right | B02_Hocheon#286 변 0 | 같은 변에 위치를 모르는 구역 3개 → 적용 안 함 |
| B02_Hocheon | S | face | B02_Hocheon#286 변 0 | 창 3칸 "거리뷰 2: 창은 층을 이어 세로로 긴 띠, 저층부는 세로 창 2~3개 묶음" |
| B02_Hocheon | S | face | B02_Hocheon#290 변 0 | 창 3칸 "거리뷰 2: 창은 층을 이어 세로로 긴 띠, 저층부는 세로 창 2~3개 묶음" |
| B02_Hocheon | W | podium | B02_Hocheon#311 변 5 | 베이 미확보 → 가로 띠창 "세로 띠창" |
| B02_Hocheon | W | tower | B02_Hocheon#290 변 3 | 같은 변에 위치를 모르는 구역 2개 → 적용 안 함 |
| B02_Hocheon | W | tower | B02_Hocheon#286 변 6 | 베이 미확보 → 가로 띠창 "타워부는 세로 핀 사이" |
| B02_Hocheon | W | groove | B02_Hocheon#290 변 3 | 같은 변에 위치를 모르는 구역 2개 → 적용 안 함 |
| B02_Hocheon | W | face | – | 벽 미확보 → 적용 안 함 (창·커튼월 정보 없음 → 색만) |
| B03_Sejong | S | corner | – | 벽 미확보 → 적용 안 함 (창 1칸 "층마다 모서리 곡면 창") |
| B03_Sejong | W | long | B03_Sejong#174 변 9 | 창·커튼월 정보 없음 → 색만; 띠 "9단" 1~9층: 창 4칸 "구간마다 층별 가로 띠창(여러 쪽으로 분할)" |
| B03_Sejong | W | curved | – | 벽 미확보 → 적용 안 함 (창·커튼월 정보 없음 → 색만) |
| B04_Seoil | N | wing | B04_Seoil#79 변 0 | 같은 변에 위치를 모르는 구역 3개 → 적용 안 함 |
| B04_Seoil | N | projection | B04_Seoil#79 변 0 | 같은 변에 위치를 모르는 구역 3개 → 적용 안 함 |
| B04_Seoil | N | center | B04_Seoil#79 변 0 | 같은 변에 위치를 모르는 구역 3개 → 적용 안 함 |
| B04_Seoil | N | face | B04_Seoil#79 변 0 | 창·커튼월 정보 없음 → 색만 |
| B05_Jideok | N | main | B05_Jideok#90 변 8 | 창 4칸 "구간마다 층별 가로 띠창(4쪽 안팎)"; 띠 "최상 2개 층이 벽면보다 돌출" 6~7층: 띠 값 없음 → 구역 값 |
| B05_Jideok | E | main | B05_Jideok#90 변 7 | 베이 미확보 → 가로 띠창 "층별 띠창" |
| B06_Nuri | N | tower | – | 벽 미확보 → 적용 안 함 (베이 미확보 → 가로 띠창 "주동: 작은 창 세로 1열(5개 보임)") |
| B06_Nuri | N | low_wing | – | 벽 미확보 → 적용 안 함 (베이 미확보 → 가로 띠창 "저층 날개: 가로 창과 세로 창 혼합") |
| B06_Nuri | N | lowest | – | 벽 미확보 → 적용 안 함 (창·커튼월 정보 없음 → 색만) |
| B06_Nuri | N | face | – | 벽 미확보 → 적용 안 함 (창·커튼월 정보 없음 → 색만) |
| B06_Nuri | S | tower | B06_Nuri#77 변 10 | 창·커튼월 정보 없음 → 색만 |
| B06_Nuri | S | sw_mass | B06_Nuri#94 변 7 | 추정(관측 메모에 유리 "서남쪽 매스 저층 2개 층 높이 짙은 녹색 유리 커튼월 + 흰 원기둥(필로티)"가 있으나 층·위치 미확보 → 면 전체 커튼월); 관측: 창 정보 없음 (커튼월 "서남쪽 매스 저층 2개 층 높이 짙은 녹색 유리 커튼월 + 흰 원기둥(필로티)"은 위치를 몰라 적용 안 함) |
| B06_Nuri | S | face | – | 벽 미확보 → 적용 안 함 (베이 미확보 → 가로 띠창 "세로 띠 형태의 녹색 유리 구간") |
| B06_Nuri | W | face | B06_Nuri#94 변 6 | 커튼월 "격자형 청록 반사 유리 커튼월" |
| B06_Nuri | W | face | B06_Nuri#141 변 0 | 커튼월 "격자형 청록 반사 유리 커튼월" |
| B06_Nuri | W | sw_mass | B06_Nuri#77 변 9 | 추정(관측 메모에 유리 "남쪽 끝 저층: 2개 층 높이 짙은 녹색 유리 커튼월 + 흰 원기둥"가 있으나 층·위치 미확보 → 면 전체 커튼월); 관측: 창·커튼월 정보 없음 → 색만; 띠 "저층 2개 층": 층 미확보 → 적용 안 함; 띠 "위층은 회색 석재 패널": 층 미확보 → 적용 안 함 |
| B07_Library | N | cylinder | B07_Library#cylinder 변 -1 | 베이 미확보 → 가로 띠창 "원통: 층마다 곡면 띠창"; 띠 "출입구층" 1~1층: 띠 값 없음 → 구역 값; 띠 "띠창 11단" 2~12층: 띠 값 없음 → 구역 값 |
| B07_Library | N | slab | B07_Library#31 변 8 | 베이 미확보 → 가로 띠창 "판상: 층마다 가로 슬롯 창 1개 + 작은 창 1개" |
| B07_Library | N | face | B07_Library#31 변 8 | 창·커튼월 정보 없음 → 색만 |
| B07_Library | N | face | B07_Library#cylinder 변 -1 | 창·커튼월 정보 없음 → 색만 |
| B08_Baeyang | N | pavilion | B08_Baeyang#4 변 0 | 추정(관측 메모에 유리 "현관 안쪽 2개 층 높이 유리"가 있으나 층·위치 미확보 → 면 전체 커튼월); 관측: 창·커튼월 정보 없음 → 색만; 띠 "포르티코 2개 층" 1~2층: 창 정보 없음 (커튼월 "현관 안쪽 2개 층 높이 유리"은 위치를 몰라 적용 안 함); 띠 "창 5단" 3~7층: 창 3칸 "격자 분할 창, 최상단은 작은 창 한 쌍" |
| B08_Baeyang | N | nw_end | B08_Baeyang#26 변 5 | 추정(관측 메모에 유리 "북서쪽 끝: 밝은 회색 거친 화강석 + 파란 창틀 유리"가 있으나 층·위치 미확보 → 면 전체 커튼월); 관측: 창·커튼월 정보 없음 → 색만 |
| B08_Baeyang | N | nw_end | B08_Baeyang#63 변 2 | 추정(관측 메모에 유리 "북서쪽 끝: 밝은 회색 거친 화강석 + 파란 창틀 유리"가 있으나 층·위치 미확보 → 면 전체 커튼월); 관측: 창·커튼월 정보 없음 → 색만 |
| B08_Baeyang | W | face | B08_Baeyang#26 변 6 | 베이 미확보 → 가로 띠창 "층마다 격자 창. 거리뷰 4: 세로로 긴 펀치창이 2개씩 짝지어 반복(띠창 아님)" |
| B09_Club | S | main | B09_Club#162 변 0 | 베이 미확보 → 가로 띠창 "상부 세로 창" (커튼월 "저층 모서리 유리"은 위치를 몰라 적용 안 함) |
| B09_Club | W | main | B09_Club#162 변 3 | 베이 미확보 → 가로 띠창 "상부: 세로로 긴 창, 폭이 서로 다름" (커튼월 "남쪽 저층: 통유리(청록), 가로 2~3단 분할"은 위치를 몰라 적용 안 함) |
| B11_Kindergarten | N | face | B11_Kindergarten#227 변 5 | 창 3칸 "석재 벽 사이 세로 창" (커튼월 "정문 쪽 곡면 모서리가 여러 층 높이 유리 커튼월"은 위치를 몰라 적용 안 함); 띠 "창 3단": 층 미확보 → 적용 안 함 |
| B01_Heunghak | E | placeholder | B01_Heunghak#214 변 2 | 추정(같은 건물 관측 패턴 적용: B01_Heunghak/N/main 커튼월) |
| B01_Heunghak | S | placeholder | B01_Heunghak#214 변 1 | 추정(같은 건물 관측 패턴 적용: B01_Heunghak/N/main 커튼월) |
| B02_Hocheon | E | placeholder | B02_Hocheon#286 변 1 | 추정(같은 건물 관측 패턴 적용: B02_Hocheon/W/tower 층마다 띠창), 이웃 B02_Hocheon#283 꼭대기보다 높은 층만 |
| B02_Hocheon | E | placeholder | B02_Hocheon#286 변 2 | 추정(같은 건물 관측 패턴 적용: B02_Hocheon/W/tower 층마다 띠창), 이웃 B02_Hocheon#324 꼭대기보다 높은 층만 |
| B02_Hocheon | E | placeholder | B02_Hocheon#286 변 3 | 추정(같은 건물 관측 패턴 적용: B02_Hocheon/W/tower 층마다 띠창) |
| B02_Hocheon | E | placeholder | B02_Hocheon#283 변 1 | 추정(같은 건물 관측 패턴 적용: B02_Hocheon/W/tower 층마다 띠창) |
| B02_Hocheon | E | placeholder | B02_Hocheon#311 변 1 | 가려진 벽(hidden) → 창 없음 |
| B02_Hocheon | E | placeholder | B02_Hocheon#290 변 1 | 가려진 벽(hidden) → 창 없음 |
| B02_Hocheon | E | placeholder | B02_Hocheon#324 변 1 | 추정(같은 건물 관측 패턴 적용: B02_Hocheon/W/tower 층마다 띠창) |
| B03_Sejong | N | placeholder | B03_Sejong#174 변 6 | 추정(같은 건물 관측 패턴 적용: B03_Sejong/S/corner 칸 창(관측 구역 길이 미확보 → 칸 3.6 m, 폭 비율 0.45 기본값)) |
| B03_Sejong | N | placeholder | B03_Sejong#174 변 8 | 추정(같은 건물 관측 패턴 적용: B03_Sejong/S/corner 칸 창(관측 구역 길이 미확보 → 칸 3.6 m, 폭 비율 0.45 기본값)) |
| B03_Sejong | E | placeholder | B03_Sejong#174 변 5 | 추정(같은 건물 관측 패턴 적용: B03_Sejong/S/corner 칸 창(관측 구역 길이 미확보 → 칸 3.6 m, 폭 비율 0.45 기본값)) |
| B04_Seoil | E | placeholder | B04_Seoil#79 변 7 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | E | placeholder | B04_Seoil#79 변 9 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | S | placeholder | B04_Seoil#79 변 2 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | S | placeholder | B04_Seoil#79 변 4 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | S | placeholder | B04_Seoil#79 변 6 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | S | placeholder | B04_Seoil#79 변 8 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | W | placeholder | B04_Seoil#79 변 1 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | W | placeholder | B04_Seoil#79 변 3 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B04_Seoil | W | placeholder | B04_Seoil#79 변 5 | 추정(같은 건물 관측 패턴 적용: B04_Seoil/N/projection 층마다 띠창) |
| B05_Jideok | S | placeholder | B05_Jideok#90 변 2 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 6.8 m에 2칸), 이웃 B05_Jideok#75 꼭대기보다 높은 층만 |
| B05_Jideok | S | placeholder | B05_Jideok#90 변 4 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 9.9 m에 2칸), 이웃 B05_Jideok#75 꼭대기보다 높은 층만 |
| B05_Jideok | S | placeholder | B05_Jideok#90 변 6 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 6.3 m에 1칸) |
| B05_Jideok | S | placeholder | B05_Jideok#75 변 3 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 14.5 m에 3칸) |
| B05_Jideok | W | placeholder | B05_Jideok#90 변 0 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 13.7 m에 3칸), 이웃 B05_Jideok#136 꼭대기보다 높은 층만 |
| B05_Jideok | W | placeholder | B05_Jideok#90 변 1 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 16.1 m에 4칸) |
| B05_Jideok | W | placeholder | B05_Jideok#90 변 3 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 3.2 m에 1칸), 이웃 B05_Jideok#75 꼭대기보다 높은 층만 |
| B05_Jideok | W | placeholder | B05_Jideok#75 변 0 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 10.2 m에 2칸) |
| B05_Jideok | W | placeholder | B05_Jideok#75 변 1 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 7.2 m에 2칸) |
| B05_Jideok | W | placeholder | B05_Jideok#75 변 2 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 8.3 m에 2칸) |
| B05_Jideok | W | placeholder | B05_Jideok#136 변 1 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 11.7 m에 3칸) |
| B05_Jideok | W | placeholder | B05_Jideok#136 변 2 | 추정(같은 건물 관측 패턴 적용: B05_Jideok/N/main 칸 창 4칸/17.3 m → 이 벽 1.3 m에 1칸) |
| B06_Nuri | E | placeholder | B06_Nuri#77 변 11 | 추정(같은 건물 관측 패턴 적용: B06_Nuri/N/tower 층마다 띠창) |
| B06_Nuri | E | placeholder | B06_Nuri#94 변 0 | 추정(같은 건물 관측 패턴 적용: B06_Nuri/N/tower 층마다 띠창) |
| B06_Nuri | E | placeholder | B06_Nuri#94 변 2 | 가려진 벽(hidden) → 창 없음 |
| B06_Nuri | E | placeholder | B06_Nuri#94 변 4 | 추정(같은 건물 관측 패턴 적용: B06_Nuri/N/tower 층마다 띠창) |
| B06_Nuri | E | placeholder | B06_Nuri#141 변 2 | 추정(같은 건물 관측 패턴 적용: B06_Nuri/N/tower 층마다 띠창) |
| B06_Nuri | E | placeholder | B06_Nuri#141 변 5 | 추정(같은 건물 관측 패턴 적용: B06_Nuri/N/tower 층마다 띠창) |
| B06_Nuri | E | placeholder | B06_Nuri#110 변 1 | 추정(같은 건물 관측 패턴 적용: B06_Nuri/N/tower 층마다 띠창) |
| B06_Nuri | E | placeholder | B06_Nuri#110 변 5 | 가려진 벽(hidden) → 창 없음 |
| B07_Library | E | placeholder | B07_Library#31 변 7 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | S | placeholder | B07_Library#31 변 3 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | S | placeholder | B07_Library#31 변 5 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | S | placeholder | B07_Library#31 변 6 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | W | placeholder | B07_Library#31 변 0 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | W | placeholder | B07_Library#31 변 1 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | W | placeholder | B07_Library#31 변 2 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B07_Library | W | placeholder | B07_Library#31 변 4 | 추정(같은 건물 관측 패턴 적용: B07_Library/N/slab 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#1 변 5 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#1 변 10 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#26 변 0 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#26 변 4 | 가려진 벽(hidden) → 창 없음 |
| B08_Baeyang | E | placeholder | B08_Baeyang#26 변 8 | 가려진 벽(hidden) → 창 없음 |
| B08_Baeyang | E | placeholder | B08_Baeyang#15 변 3 | 가려진 벽(hidden) → 창 없음 |
| B08_Baeyang | E | placeholder | B08_Baeyang#4 변 3 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창), 이웃 B08_Baeyang#4se 꼭대기보다 높은 층만 |
| B08_Baeyang | E | placeholder | B08_Baeyang#4se 변 3 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#63 변 1 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#24 변 3 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#9 변 1 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#4nw 변 0 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | E | placeholder | B08_Baeyang#4w 변 0 | 가려진 벽(hidden) → 창 없음 |
| B08_Baeyang | E | placeholder | B08_Baeyang#4e 변 3 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창), 이웃 B08_Baeyang#1 꼭대기보다 높은 층만 |
| B08_Baeyang | S | placeholder | B08_Baeyang#1 변 1 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#1 변 4 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#1 변 6 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#1 변 7 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#1 변 8 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#1 변 9 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#26 변 7 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#26 변 9 | 가려진 벽(hidden) → 창 없음 |
| B08_Baeyang | S | placeholder | B08_Baeyang#15 변 2 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#4 변 2 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#4se 변 2 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#63 변 0 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창), 이웃 B08_Baeyang#26 꼭대기보다 높은 층만 |
| B08_Baeyang | S | placeholder | B08_Baeyang#24 변 2 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창), 이웃 B08_Baeyang#4e 꼭대기보다 높은 층만 |
| B08_Baeyang | S | placeholder | B08_Baeyang#9 변 0 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창) |
| B08_Baeyang | S | placeholder | B08_Baeyang#4nw 변 3 | 추정(같은 건물 관측 패턴 적용: B08_Baeyang/W/face 층마다 띠창), 이웃 B08_Baeyang#4w 꼭대기보다 높은 층만 |
| B08_Baeyang | S | placeholder | B08_Baeyang#4w 변 3 | 가려진 벽(hidden) → 창 없음 |
| B08_Baeyang | S | placeholder | B08_Baeyang#4e 변 2 | 가려진 벽(hidden) → 창 없음 |
| B09_Club | N | placeholder | B09_Club#162 변 2 | 추정(같은 건물 관측 패턴 적용: B09_Club/W/main 층마다 띠창) |
| B09_Club | E | placeholder | B09_Club#162 변 1 | 추정(같은 건물 관측 패턴 적용: B09_Club/W/main 층마다 띠창) |
| B11_Kindergarten | E | placeholder | B11_Kindergarten#227 변 3 | 추정(같은 건물 관측 패턴 적용: B11_Kindergarten/N/face 칸 창 3칸/21.6 m → 이 벽 11.5 m에 2칸) |
| B11_Kindergarten | E | placeholder | B11_Kindergarten#227 변 4 | 추정(같은 건물 관측 패턴 적용: B11_Kindergarten/N/face 칸 창 3칸/21.6 m → 이 벽 14.0 m에 2칸) |
| B11_Kindergarten | S | placeholder | B11_Kindergarten#227 변 0 | 추정(같은 건물 관측 패턴 적용: B11_Kindergarten/N/face 칸 창 3칸/21.6 m → 이 벽 14.8 m에 2칸) |
| B11_Kindergarten | W | placeholder | B11_Kindergarten#227 변 1 | 추정(같은 건물 관측 패턴 적용: B11_Kindergarten/N/face 칸 창 3칸/21.6 m → 이 벽 12.3 m에 2칸) |
| B11_Kindergarten | W | placeholder | B11_Kindergarten#227 변 2 | 추정(같은 건물 관측 패턴 적용: B11_Kindergarten/N/face 칸 창 3칸/21.6 m → 이 벽 8.4 m에 1칸) |
| B11_Kindergarten | W | placeholder | B11_Kindergarten#227 변 6 | 추정(같은 건물 관측 패턴 적용: B11_Kindergarten/N/face 칸 창 3칸/21.6 m → 이 벽 8.1 m에 1칸) |

| 건물 | LOD0 삼각형 (매스 + 창) | LOD1 (매스 + 층 구분선) | LOD2 (매스만) |
|---|---|---|---|
| B01_Heunghak | 4402 | 3214 | 12 |
| B02_Hocheon | 15506 | 4170 | 108 |
| B03_Sejong | 15138 | 4648 | 76 |
| B04_Seoil | 8866 | 1940 | 326 |
| B05_Jideok | 15596 | 4616 | 96 |
| B06_Nuri | 7074 | 3208 | 156 |
| B07_Library | 24998 | 5620 | 196 |
| B08_Baeyang | 21548 | 6984 | 988 |
| B09_Club | 2766 | 308 | 12 |
| B10_MainGate | – | – | – |
| B11_Kindergarten | 5984 | 1426 | 24 |

### 보류 블록 (mass_status = hold)

매스를 만들지 않았고 아래 수치·평면 검사에서도 빠져 있습니다.

| 건물 | 블록 | kind | 면적 ㎡ | 1층 Y | top_y | 보류 이유 |
|---|---|---|---|---|---|---|
| B02_Hocheon | B02_Hocheon#279 | wing | 45 | 0.00 | 14.70 | 호천관 E면 남쪽 끝의 낮은 돌출물(항공사진). 용도 미확인. 남쪽 연결 다리는 다른 구조물(environment.json) |
| B02_Hocheon | B02_Hocheon#284 | rooftop | 88 | 39.10 | 44.70 | 지붕 둘레를 따라 이어진 태양광 패널 골조(항공사진). 속이 찬 매스가 아님. 만들 때는 Y 44.7의 골조로 따로 모델링할 대상 |
| B02_Hocheon | B02_Hocheon#284b | rooftop | 56 | 39.10 | 44.70 | 지붕 둘레를 따라 이어진 태양광 패널 골조(항공사진). 속이 찬 매스가 아님. 만들 때는 Y 44.7의 골조로 따로 모델링할 대상 |
| B04_Seoil | B04_Seoil#porch | wing | 59 | 14.00 | 17.70 | 기둥으로 받친 열린 포치(공식 사진). 속이 찬 매스로 압출하면 현관이 막힘. 기둥과 지붕으로 따로 모델링할 대상 |
| B07_Library | B07_Library#53 | rooftop | 47 | 60.20 | 73.70 | 원통을 가로지르는 폭 약 3 m, 주 지붕보다 12.3 m 높은 띠. 공식 사진과 항공사진에 모두 보이지 않아 모형 오류일 수 있음(정체 미확인, 삭제하지 않고 보류) |
| B08_Baeyang | B08_Baeyang#33 | portico | 46 | 19.30 | 27.60 | 열주 포르티코(공식 사진). 속이 찬 매스로 압출하면 주 출입구를 막음. 기둥 개수·간격은 미확보라 생성기의 임시 기본값으로 기둥과 지붕판을 만들 대상 |

## 5. 씬 충돌체 검사 (레이캐스트)

| 건물 | 데이터 블록 영역 ㎡ | 씬에서 맞은 영역 ㎡ | 데이터만 ㎡ | 씬만 ㎡ | 보정안과 다른 ㎡ | 최고 Y 씬 / 데이터 |
|---|---|---|---|---|---|---|
| B01_Heunghak | 722 | 736 | 0.0 | 14.3 | 14.3 | 26.30 / 26.30 |
| B02_Hocheon | 1159 | 1163 | 0.0 | 4.0 | 4.0 | 44.40 / 44.40 |
| B03_Sejong | 440 | 440 | 0.0 | 0.0 | 1.0 | 45.00 / 45.00 |
| B04_Seoil | 894 | 894 | 0.0 | 0.0 | 0.0 | 38.30 / 38.30 |
| B05_Jideok | 848 | 884 | 0.0 | 36.0 | 36.0 | 42.20 / 42.20 |
| B06_Nuri | 969 | 969 | 0.0 | 0.0 | 0.5 | 38.80 / 38.80 |
| B07_Library | 574 | 574 | 0.0 | 0.0 | 41.3 | 64.30 / 64.30 |
| B08_Baeyang | 1734 | 1779 | 0.0 | 45.5 | 2.3 | 55.10 / 55.10 |
| B09_Club | 494 | 494 | 0.0 | 0.0 | 0.0 | 17.00 / 17.00 |
| B10_MainGate | – | – | – | – | – | 매스 없음 |
| B11_Kindergarten | 263 | 263 | 0.0 | 0.0 | 0.0 | 13.70 / 13.70 |

보행 격자: 표면 구멍 0칸 (단 경계 1.5 m 안에서 모델보다 0.3 m 넘게 낮은 칸 0칸은 절토면·모서리 격자 차이로 별도 집계). 캠퍼스 경계 안 보행 가능 16161 ㎡ 중 정문에서 이어진 면적 15883 ㎡ (**98%**).

| 지점 | (x, z) | 정문에서 도달한 가장 가까운 칸까지 m |
|---|---|---|
| 출입구 B01_Heunghak | (8.7, 59.0) | 1.9 |
| 출입구 B01_Heunghak | (45.6, 66.9) | 2.0 |
| 출입구 B02_Hocheon | (24.6, 105.0) | 2.2 |
| 출입구 B03_Sejong | (58.7, 31.1) | 0.4 |
| 출입구 B04_Seoil | (14.4, -38.7) | 1.1 |
| 출입구 B05_Jideok | (-20.9, -31.3) | 0.9 |
| 출입구 B05_Jideok | (-34.9, -75.6) | 1.0 |
| 출입구 B07_Library | (0.2, -79.0) | 0.6 |
| 출입구 B08_Baeyang | (-41.8, -108.3) | 0.8 |
| 출입구 B08_Baeyang | (-64.0, -81.5) | 1.5 |
| 출입구 B08_Baeyang | (-42.5, -108.0) | 0.5 |
| 출입구 B09_Club | (-18.4, 16.7) | 0.8 |
| 정문 (공식 마커) | (1.6, 80.5) | 0.1 |
| 정문 서쪽 도로 | (-5.0, 80.0) | 0.7 |
| 어린이집 앞 도로 | (-15.0, 90.0) | 0.7 |
| 흥학관 서측 출입구(B2) | (8.7, 59.0) | 1.9 |
| 흥학관 동측 출입구(1F) | (44.7, 62.9) | 5.4 |
| 호천관 북측 출입구 | (24.6, 105.0) | 2.2 |
| 세종관 출입구 | (58.7, 31.1) | 0.4 |
| 대운동장 중심 | (24.1, 8.6) | 0.4 |
| 운동장 남쪽 끝 | (10.0, -25.0) | 0.7 |
| 남측 광장 | (0.0, -35.0) | 0.7 |
| 서일관 북측 | (12.0, -35.0) | 0.7 |
| 지덕관 북측(보도 끝) | (-27.0, -22.5) | 0.5 |
| 지덕관 남측(보도 끝) | (-33.2, -79.2) | 0.4 |
| 도서관 북측 | (0.0, -76.0) | 0.7 |
| 배양관 북측 출입구 | (-39.5, -102.5) | 0.0 |
| 배양관 북서 도로 끝(86길) | (-62.5, -77.8) | 0.3 |
| 동아리관 북측 | (-11.6, 22.0) | 0.5 |
| 동아리관 서측 도로 | (-32.0, 5.0) | 0.7 |
| 누리관 서측 86길 | (-88.0, -45.0) | 0.7 |
| 높이차 위 끝 stairs/grand | (26.6, 81.5) | 0.1 |
| 높이차 위 끝 sv/1_side_ramp | (-13.5, 26.5) | 0.0 |
| 높이차 위 끝 sv/1_driveway | (-24.1, 14.7) | 0.4 |
| 높이차 위 끝 sv/3_pilotis_stairs | (-47.0, -66.5) | 0.5 |
| 높이차 위 끝 sv/4_nuri_side_stairs | (-67.0, -72.5) | 0.5 |
| 단 C_playground | (21.3, 13.9) | 0.4 |
| 단 terrace_nuri_east | (-45.3, -64.1) | 0.4 |
| 단 grand_stair_foot | (12.8, 87.3) | 0.4 |
| 단 grand_stair_top | (34.0, 83.4) | 0.5 |

정문에서 도달 못 한 곳(가장 가까운 도달 칸이 3 m 넘게 떨어짐, 규칙 e) 1곳:
- 흥학관 동측 출입구(1F) (44.7, 62.9): 가장 가까운 도달 칸까지 5.4 m

## 6. 지형 자료: SRTM과 관측

- 관측 제어점 541개에서 지형 함수와 관측의 최대 차: 0.000 m (관측을 지나는지 확인. 지형 함수 기준이며 1 m 격자 메시의 보간 차이는 포함하지 않음)
- SRTM 점 520개 사용. 캠퍼스 경계 안에서는 쓰지 않음

### 캠퍼스 경계 +30 m 안의 SRTM 점 vs 관측만의 보간

대상: 이전 규칙(관측에서 20 m 이상, SRTM에 편차 -7.1 m 하나를 더함)이 지형에 넣던 점. 관측 보간은 SRTM을 빼고 관측점만으로 만든 TIN의 값이고, "–"는 관측점들의 볼록 범위 밖이라 보간값이 없다는 뜻이다.

| (x, z) | 가장 가까운 관측 m | 이전 SRTM Y | 관측만의 보간 Y | 이전 − 관측 | 지금 원경식 Y | 지금 지형 Y | 지금 SRTM 사용 |
|---|---|---|---|---|---|---|---|
| (100, 80) | 20.0 | 7.9 | 18.9 | -11.0 | 16.3 | 16.0 | 아니오 |
| (110, 40) | 20.0 | 13.9 | 24.5 | -10.6 | 24.3 | 23.3 | 아니오 |
| (90, 90) | 23.1 | 4.9 | 15.4 | -10.5 | 10.4 | 11.8 | 아니오 |
| (110, 30) | 20.0 | 14.9 | 25.0 | -10.1 | 23.2 | 24.0 | 아니오 |
| (100, 30) | 20.0 | 12.9 | 22.5 | -9.6 | 20.1 | 22.5 | 아니오 |
| (100, 40) | 20.0 | 12.9 | 21.9 | -9.0 | 20.9 | 21.9 | 아니오 |
| (100, -10) | 20.0 | 18.9 | 25.9 | -7.0 | 24.1 | 25.9 | 아니오 |
| (90, 30) | 20.0 | 11.9 | 18.7 | -6.8 | 16.4 | 18.7 | 아니오 |
| (90, 40) | 20.0 | 11.9 | 18.2 | -6.3 | 16.8 | 18.2 | 아니오 |
| (90, -10) | 20.0 | 17.9 | 23.2 | -5.2 | 19.0 | 23.3 | 아니오 |
| (-110, -80) | 20.0 | 5.9 | 6.7 | -0.8 | 7.1 | 6.8 | 아니오 |
| (-60, -160) | 22.4 | 21.9 | – | – | 25.2 | 25.2 | 예 |
| (-20, -160) | 20.5 | 29.9 | – | – | 33.8 | 33.8 | 예 |
| (50, -120) | 21.5 | 35.9 | – | – | 35.3 | 35.3 | 예 |
| (110, 80) | 20.0 | 7.9 | – | – | 19.7 | 19.7 | 예 |
| (0, 150) | 20.0 | -4.1 | – | – | -3.4 | -3.4 | 예 |
| (10, 150) | 21.4 | -3.1 | – | – | -2.5 | -2.5 | 예 |
| (20, 150) | 21.1 | -2.1 | – | – | -1.8 | -1.8 | 예 |
| (30, 150) | 22.8 | -2.1 | – | – | -1.3 | -1.3 | 예 |
| (40, 150) | 26.9 | -1.1 | – | – | -0.5 | -0.5 | 예 |
| (50, 150) | 26.1 | -0.1 | – | – | 0.9 | 0.9 | 예 |
| (60, 150) | 24.7 | 1.9 | – | – | 2.5 | 2.5 | 예 |

### 관측이 모자란 구역 (캠퍼스 경계 안)

가장 가까운 관측 제어점까지의 거리(2 m 표본, 건물 안과 운동장 단 제외). 먼 곳의 높이는 관측 사이를 직선으로 이은 값이라 실제 둔덕·옹벽이 빠질 수 있다. 값을 만들어 채우지 않았다.

- 표본 12592 ㎡ 중 10 m 넘게 떨어진 곳 852 ㎡, 15 m 넘게 떨어진 곳 152 ㎡
- X -40…-20, Z -120…-100: 15 m 넘는 면적 8 ㎡, 최대 16.0 m
- X 0…20, Z -100…-80: 15 m 넘는 면적 48 ㎡, 최대 16.6 m
- X 60…80, Z 20…40: 15 m 넘는 면적 16 ㎡, 최대 15.6 m
- X 80…100, Z 20…40: 15 m 넘는 면적 60 ㎡, 최대 19.3 m
- X 80…100, Z 40…60: 15 m 넘는 면적 20 ㎡, 최대 18.0 m

## 7. 길·계단 (P4 그레이박스)

**폭과 단 수는 실측이 아닙니다.** `environment.json`의 폭·단 수가 모두 미확보라 `Assets/_Project/Data/path_widths.json`의 임시값(추정(임시))을 썼습니다. 근거 자료가 있는 값이 아니며, 실측이 들어오면 그 파일이나 데이터의 `width_m`만 바꾸고 재생성합니다. 위치는 OSM, 높이는 관측 지형입니다.

| id | 종류 | 구역 | 길이 m | 폭 m (임시) | 건물 안을 지나는 길이 m | 걷는 면 − 데이터 Y 최대 m |
|---|---|---|---|---|---|---|
| way/239719098 용마산로90길 | residential | outside | 110 | 6.0 | 0 | 0.00 |
| way/239719824 용마산로86길 | residential | outside | 35 | 9.0 | 0 | 0.00 |
| way/470492223 용마산로84길 | residential | outside | 7 | 6.0 | 0 | 0.00 |
| way/576294788 용마산로96가길 | residential | outside | 8 | 6.0 | 0 | 0.00 |
| way/576302946 용마산로94나길 | residential | outside | 39 | 6.0 | 0 | 0.00 |
| way/781980187 용마산로86길 | residential | outside | 171 | 5.0 | 0 | 0.00 |
| way/814625144 | residential | outside | 23 | 6.0 | 0 | 0.00 |
| way/814625145 | residential | outside | 34 | 6.0 | 0 | 0.00 |
| way/1235287657 | service | outside | 12 | 4.0 | 0 | 0.00 |
| way/1235287658 | service | outside | 18 | 4.0 | 0 | 0.00 |
| way/1416050559 | service | campus | 39 | 4.0 | 0 | 0.00 |
| way/1416050560 | service | campus | 60 | 4.0 | 0 | 0.00 |
| way/1416050561 | residential | outside | 45 | 6.0 | 0 | 0.00 |
| way/239719100 | path | campus | 19 | 1.5 | 0 | 0.00 |
| way/1416050563 | footway | campus | 37 | 2.0 | 0 | 0.10 |
| way/1416050564 | footway | campus | 238 | 2.0 | 0 | 0.81 |
| way/1416050565 | footway (횡단) | campus | 10 | 2.0 | 0 | 0.00 |
| way/1416050567 | footway | campus | 17 | 2.0 | 0 | 0.00 |
| way/1416050568 | footway | campus | 48 | 2.0 | **31.0** (B06_Nuri#77) | 1.64 |
| way/1416050569 | footway | campus | 87 | 2.0 | **18.4** (B06_Nuri#141) | 1.20 |
| way/1416050570 | footway | campus | 67 | 2.0 | 0 | 0.10 |
| way/1416050571 | footway | campus | 23 | 2.0 | 0 | 0.00 |
| way/1416050572 | footway | campus | 90 | 2.0 | 0 | 0.00 |
| way/1416050573 | footway | campus | 199 | 2.0 | 0 | 0.20 |
| way/1416050574 | footway | campus | 64 | 2.0 | 0 | 0.81 |
| way/1416050575 | footway | campus | 8 | 2.0 | 0 | 0.10 |
| way/1416050576 | footway | campus | 38 | 2.0 | 0 | 0.00 |
| way/1416050577 | footway (횡단) | campus | 6 | 2.0 | 0 | 0.00 |
| way/1416050578 | footway | campus | 23 | 2.0 | 0 | 0.00 |
| way/1416050579 | footway | campus | 48 | 2.0 | **33.7** (B02_Hocheon#290, B02_Hocheon#311) | 0.47 |
| way/1416050580 | footway | campus | 41 | 2.0 | 0 | 0.00 |
| way/1416050582 | footway | campus | 8 | 2.0 | **7.5** (B01_Heunghak#214) | 0.09 |
| way/1422982328 | path | outside | 12 | 1.5 | 0 | 0.00 |
| way/1428172232 | path | outside | 22 | 1.5 | 0 | 0.00 |

건물 안을 지나는 길이가 있으면 OSM 선과 VWorld 블록 외곽선이 서로 어긋나거나(위치 오차) 실제로 건물 밑·안을 지나는 통로일 수 있습니다. 어느 쪽인지 알 수 없어 선을 옮기지 않았고, 건물 블록 안에 완전히 들어간 조각만 그리지 않았습니다.

| 계단 | 오름 m (데이터) | 구간별 단 수 × 단 높이 m (임시) | 폭 m (임시) | 비고 |
|---|---|---|---|---|
| 흥학관 북동쪽 계단 (way/1416050581) | 0.6 | 4 × 0.150 | 2.0 | **끝점이 건물 블록 안** (B01_Heunghak#214): OSM과 VWorld 외곽선이 어긋남, 옮기지 않음 |
| 흥학관·호천관 사이 대계단 (stairs/grand) | 4.0 | 12 × 0.158, 14 × 0.150 | 5.0 | – |

계단은 관측 지형점 사이의 높이차를 단 높이 0.17 m 이하로 나눈 것입니다. 실제 계단참과 단 배치는 미확보입니다.

만들지 않은 것: `located: false` 항목(90길 북쪽 캠퍼스 둘레 펜스, 운동장 서쪽 세로 루버 벽 매스, 지덕관 현관 앞 경사로 또는 계단, 흥학관·운동장 지하 주차장, 호천관 지하 주차장, 지상 주차 구획), hold·크기 미확보 구조물(아래 표). 정문은 공식 마커 위치의 빈 오브젝트 `B10_MainGate_Exterior`만 있습니다.

### 수목·숲·옹벽·펜스 (P4)

위치는 데이터(항공사진 판독, ±2~4 m). 높이·두께 등 미확보 치수는 `shape_defaults.json`의 `outdoor` **추정(임시)** 값이며 실측이 아닙니다. 숲 안 나무의 개수와 자리는 관측이 아니라 구역 안 임의 배치입니다.

| id | 종류 | 데이터에서 온 것 | 임시값·처리 | 메모 |
|---|---|---|---|---|
| tree/01 | 나무 (상록 → 침엽 덩어리 층, 절차 생성 모양 추정) | 수관 지름 5.6 m (데이터) | 높이 7.8 m **추정(임시)** = 지름 × 1.4 | 호천관 북서쪽 화단. 로드뷰 B1의 소나무와 같은 자리 |
| tree/02 | 나무 (상록 → 침엽 덩어리 층, 절차 생성 모양 추정) | 수관 지름 3.8 m (데이터) | 높이 5.3 m **추정(임시)** = 지름 × 1.4 | 호천관 북서쪽 화단. 로드뷰 B1의 소나무와 같은 자리 |
| tree/03 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 3.8 m (데이터) | 높이 4.2 m **추정(임시)** = 지름 × 1.1 | 호천관 남서쪽 |
| tree/04 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 5.6 m (데이터) | 높이 6.2 m **추정(임시)** = 지름 × 1.1 | 86길 쪽, 하늘색 지붕 건물 서쪽 |
| tree/05 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 5.0 m (데이터) | 높이 5.5 m **추정(임시)** = 지름 × 1.1 | 하늘색 지붕 건물 남쪽 |
| tree/06 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 5.0 m (데이터) | 높이 5.5 m **추정(임시)** = 지름 × 1.1 | 하늘색 지붕 건물 남쪽 |
| tree/07 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 3.8 m (데이터) | 높이 4.2 m **추정(임시)** = 지름 × 1.1 | 붉은빛 수관(수종 미확인) |
| tree/08 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 3.1 m (데이터) | 높이 3.4 m **추정(임시)** = 지름 × 1.1 | 풋살장 남서쪽 모서리 |
| tree/09 | 나무 (상록/낙엽 미확보 → 활엽 덩어리, 절차 생성 모양 추정) | 수관 지름 3.1 m (데이터) | 높이 3.4 m **추정(임시)** = 지름 × 1.1 | 배양관 앞 광장. 나무인지 화분형 식재인지 불확실 |
| forest/1 | 숲 나무 종류 | 활엽 58, 침엽 31, 관목 16 (비율 0.3·0.2, 고정 난수 **추정**), 숲 안쪽 44그루는 단순 모양 | 관목 지름 = 숲 지름 × 0.5 추정 | |
| forest/1 | 숲 | 구역 외곽선 (데이터, 13점) | **나무 105그루는 관측이 아니라 구역 안 임의 배치**(간격 6.0 m, 지름 4.0~7.0 m, 고정 난수) | 호천관·세종관 동쪽 숲(북동쪽 언덕) |
| forest/2 | 숲 나무 종류 | 활엽 100, 침엽 53, 관목 26 (비율 0.3·0.2, 고정 난수 **추정**), 숲 안쪽 75그루는 단순 모양 | 관목 지름 = 숲 지름 × 0.5 추정 | |
| forest/2 | 숲 | 구역 외곽선 (데이터, 12점) | **나무 179그루는 관측이 아니라 구역 안 임의 배치**(간격 6.0 m, 지름 4.0~7.0 m, 고정 난수) | 운동장 남동쪽·서일관 동쪽 숲(동쪽 언덕) |
| forest/3 | 숲 나무 종류 | 활엽 4, 침엽 3, 관목 2 (비율 0.3·0.2, 고정 난수 **추정**), 숲 안쪽 0그루는 단순 모양 | 관목 지름 = 숲 지름 × 0.5 추정 | |
| forest/3 | 숲 | 구역 외곽선 (데이터, 9점) | **나무 9그루는 관측이 아니라 구역 안 임의 배치**(간격 6.0 m, 지름 4.0~7.0 m, 고정 난수) | 서일관 동쪽 수림대 |
| forest/4 | 숲 나무 종류 | 활엽 139, 침엽 78, 관목 37 (비율 0.3·0.2, 고정 난수 **추정**), 숲 안쪽 183그루는 단순 모양 | 관목 지름 = 숲 지름 × 0.5 추정 | |
| forest/4 | 숲 | 구역 외곽선 (데이터, 12점) | **나무 254그루는 관측이 아니라 구역 안 임의 배치**(간격 6.0 m, 지름 4.0~7.0 m, 고정 난수) | 배양관·도서관 남쪽 숲(남쪽 언덕) |
| wall/86gil | 옹벽·단차 | 33 m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 1.2 m (지형 차) | 두께 0.3 m **추정(임시)** | 용마산로86길 쪽 콘크리트 옹벽. 데이터의 지형 차 3.1~5.3 m |
| wall/pitch_west | 옹벽·단차 | 만들지 않음 | 운동장 단 안이거나 단 경계 2 m 안인 42 m는 단의 옹벽·사면으로 대신함; 건물 안 2 m는 비움 | 운동장 서쪽 단차(루버 벽 매스) |
| wall/driveway_east | 옹벽·단차 | 21 m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 2.6 m (지형 차) | 두께 0.3 m **추정(임시)**; 낮은 옹벽(단, P0 fa23ee9): 높이 = 자료 top_y·bottom_y(관측), 덮개 높은 쪽 2 m(추정), 위 난간벽 1 m·두께 0.2 m(거리뷰 1 근사, 추정) | 정문 남쪽 차로 동쪽 옹벽(위에 흰 난간벽). 데이터의 지형 차 NaN~NaN m |
| wall/gate_road_west | 옹벽·단차 | 15 m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 2.8 m (지형 차) | 두께 0.3 m **추정(임시)**; 낮은 옹벽(단, P0 fa23ee9): 높이 = 자료 top_y·bottom_y(관측), 덮개 높은 쪽 2 m(추정) | 정문 남쪽 도로 서쪽 석축 사면. 데이터의 지형 차 NaN~NaN m |
| wall/seoil_east | 옹벽·단차 | 43 m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 2.5 m (지형 차) | 두께 0.3 m **추정(임시)**; 건물 안 1 m는 비움 | 서일관 동쪽 단차. 데이터의 지형 차 5.1~9.2 m |
| wall/jideok_south | 옹벽·단차 | 20 m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 1.3 m (지형 차) | 두께 0.3 m **추정(임시)** | 지덕관 남쪽 광장 단차. 데이터의 지형 차 3.0~4.6 m |
| wall/86gil_north | 옹벽·단차 | 1 m 구간, 벽 윗면 = 높은 쪽 지형, 밖으로 드러난 높이 최대 1.6 m (지형 차) | 두께 0.3 m **추정(임시)**; 길·계단과 겹치는 27 m는 비움 | 86길 북쪽 서쪽 단차. 데이터의 지형 차 6.0~6.4 m |
| fence/futsal | 펜스 | 외곽선 (데이터) | 높이 4.0 m **추정(임시)**, 기둥 간격 3.0 m **추정(임시)** | 풋살장 둘레 펜스 |
| furniture/pole_86gil | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 남쪽 전신주 |
| furniture/pole_86gil_gate | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| furniture/pole_86gil_junction | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| furniture/pole_86gil_n1 | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| furniture/pole_86gil_n2 | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| furniture/pole_86gil_n3 | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| furniture/pole_86gil_n4 | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| furniture/pole_86gil_n5 | 전신주 | 위치 (데이터, ±2 m) | 높이 12.0 m, 지름 0.35 m **추정(임시)** (크기 미확보), 변압기는 만들지 않음 | 86길 전신주 |
| campus_props | 벤치 12개, 휴지통 11개(출입구 11), 볼라드 2개(1곳) | **위치 추정**: 캠퍼스 안 소품은 OSM·항공사진에 없음. 벤치 = 주 보행로 가로등 반대쪽 가장자리에 간격마다, 휴지통 = 벤치 두 개에 하나 + 확정 출입구 옆, 볼라드 = 보도 끝이 도로에 닿는 곳 | 크기·간격 shape_defaults prop_* **추정(임시)**, 충돌체 없음 | 사람·차량 없음(D8) |
| street_lights | 가로등 24개 | **위치 추정**: 캠퍼스 안 가로등은 OSM·항공사진에 없어 미확보. 주 보행로(campus 구역 OSM footway 중 40.0 m 이상)를 따라 한쪽에 25.0 m 간격 | 높이 4.0 m, 기둥 지름 0.12 m, 등 0.4 m **추정(임시)**. 불빛(광원)은 없음, 충돌체 없음 | 벤치·표지판은 근거가 없어 넣지 않음 |
| gate | 노란 연석의 중앙 섬 | 위치 (데이터, ±2 m) | 지름 2.0 m, 높이 0.15 m, 원형 **추정(임시)** (크기·방향 미확보) | 정문 |
| structure/hocheon_bridge | 만들지 않음 | – | mass_status hold | 호천관 남쪽 연결 다리 |
| structure/pitch_west_louver | 만들지 않음 | – | mass_status hold | 운동장 서쪽 세로 루버 벽 매스 |
| structure/blue_canopy | 만들지 않음 | – | mass_status hold | 운동장 북서쪽 파란 원형 차양 |
| structure/blue_roof | 만들지 않음 | – | mass_status hold | 누리관 북쪽 하늘색 지붕 건물 |
| structure/seoil_porch | 만들지 않음 | – | 크기 미확보(위치·높이만 있음) | 서일관 북쪽 현관 포치 |
| structure/unknown_63 | 만들지 않음 | – | 크기 미확보(위치·높이만 있음) | 배양관·도서관 사이 낮은 구조물 |
| structure/jideok_ramp | 만들지 않음 | – | 위치 미확보 | 지덕관 현관 앞 경사로 또는 계단 |

나무 높이는 생성 지형 표면에 둠. 데이터의 나무 지면 Y와 생성 지형의 차 최대 2.2 m.

## 8. 부착 부품

씬에 부착 부품이 없습니다.

## 9. 내부 (P6, B 등급 시범)

### B01_Heunghak

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(추정 계단실) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B2 0.30, B1 4.40, 1 8.50, 2 12.65, 3 16.80, 4 20.95. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 12개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B01_Heunghak#214): 외관 모듈 창 11개 중 실내 유리 면과 맞는 창 11개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u 6.2~12.0)
- 출입구 (15.0, 77.0)는 주 블록 B01_Heunghak#214에서 7.3 m 떨어져 있고, 주 블록까지 곧은 길이 한 블록 안으로 이어지지 않아 쓰지 않음 (블록 밖을 지남). 실내가 있는 블록 벽까지 가장 가까운 거리 7.3 m로 2.5 m 넘음 → 문 위치 미확보
- 출입구 (45.6, 66.9) → 1층 (지면과 가장 가까운 층) — **문 위치는 door_***: 출입구 점 (45.7, 67.9)에서 벽 위 문 (45.6, 66.9) 1F Y 8.50 (추정 (±2 m))
- +v쪽 실 폭(m, u 0.2~6.2, 같은 폭 1칸 → 창 피해 옮긴 뒤): 6.0
- −v쪽 실 폭(m, u 0.2~6.2, 같은 폭 1칸 → 창 피해 옮긴 뒤): 6.0
- B2층 시설 "택배보관함"은 남는 실이 없어 표지를 붙이지 못함
- B2층 시설 "주차장"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "진입마당"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "서일스퀘어"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "담소마당"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "스터디룸"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "주차장"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "서일라운지(IT 라운지)"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "서일스퀘어"은 남는 실이 없어 표지를 붙이지 못함
- 2층(바닥 12.65)은 옥외 테라스 층(Y 12.65~16.80) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)
- 2층 시설 "CAFÉ ING"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "ATM"은 남는 실이 없어 표지를 붙이지 못함
- 3층 시설 "사무처(총무팀)"은 남는 실이 없어 표지를 붙이지 못함
- 3층 시설 "교무처"은 남는 실이 없어 표지를 붙이지 못함
- 3층 시설 "회의실"은 남는 실이 없어 표지를 붙이지 못함
- 4층 시설 "회의실"은 남는 실이 없어 표지를 붙이지 못함
- 4층 시설 "처장실"은 남는 실이 없어 표지를 붙이지 못함
- 4층 시설 "탕비실"은 남는 실이 없어 표지를 붙이지 못함
- 보행 경로: (46.3, 74.6) Y 5.50에서 문 앞 외부 계단(추정) 아래 (46.1, 73.1) Y 5.82로, 16단을 올라 문으로
- 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 3개 점으로 돌아감(격자 길찾기)

| 표지 (배정은 추정) |
|---|
| B2층 +v쪽 1번째 실: 다목적홀 |
| B2층 −v쪽 1번째 실: 박물관 |
| B1층 +v쪽 1번째 실: 주차장 |
| 1층 −v쪽 1번째 실: IT라운지 |
| 2층 +v쪽 1번째 실: 기획조정처(성과관리팀) |
| 2층 −v쪽 1번째 실: 카페ING |
| 3층 +v쪽 1번째 실: 기획조정처(기획조정팀) |
| 3층 −v쪽 1번째 실: 입학홍보처 |
| 4층 +v쪽 1번째 실: 총장실 |
| 4층 −v쪽 1번째 실: 부총장실 |

### B02_Hocheon

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(B02_Hocheon#284p) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B1 -3.60, 1 0.00, 2 3.55, 3 7.11, 4 10.66, 5 14.22, 6 17.77, 7 21.33, 8 24.88, 9 28.44, 10 31.99, 11 35.55. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 110개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B02_Hocheon#286): 외관 모듈 창 110개 중 실내 유리 면과 맞는 창 110개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B02_Hocheon#283): 외관 모듈 창 9개 중 실내 유리 면과 맞는 창 9개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B02_Hocheon#311): 외관 모듈 창 3개 중 실내 유리 면과 맞는 창 3개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B02_Hocheon#290): 외관 모듈 창 10개 중 실내 유리 면과 맞는 창 10개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B02_Hocheon#324): 외관 모듈 창 4개 중 실내 유리 면과 맞는 창 4개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창과 거의 나란해 창 앞을 막는 벽 11곳은 만들지 않음 (가정)
- 창 앞에서 실내 벽 끝을 띄운 곳 42곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- B02_Hocheon#286 ↔ B02_Hocheon#283 맞닿은 벽 33.6 m, 가운데 (46.6, 102.0)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.55), 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
- B02_Hocheon#286 ↔ B02_Hocheon#311 맞닿은 벽 16.0 m, 가운데 (32.1, 119.7)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.55), 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
- B02_Hocheon#286 ↔ B02_Hocheon#290 맞닿은 벽 18.6 m, 가운데 (25.4, 103.6)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
- B02_Hocheon#286 ↔ B02_Hocheon#324 맞닿은 벽 6.1 m, 가운데 (48.1, 121.7)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
- B02_Hocheon#283 ↔ B02_Hocheon#324 맞닿은 벽 8.4 m, 가운데 (52.6, 118.6)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.00), 4(10.50), 5(14.00), 6(17.50), 7(21.00), 8(24.50), 9(28.00)
- B02_Hocheon#311 ↔ B02_Hocheon#290 맞닿은 벽 2.9 m, 가운데 (27.4, 112.5)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.70), 3(7.40)
- 출입구 점 (24.6, 105.0)이 부속 블록 B02_Hocheon#290 외곽선 안에 있음 → 그 블록의 맞닿지 않은 바깥 벽 가장 가까운 곳 (23.0, 105.8)을 문으로 봄(가정)
- **부속 블록을 거쳐 진입(가정)**: 출입구 (24.6, 105.0) → B02_Hocheon#290 → B02_Hocheon#286 (1층 높이 0.00, 지나는 부속 블록의 이 층은 홀)
- 출입구 (24.6, 105.0) → 1층 (지면과 가장 가까운 층)
- **브리지 문(28단계, 가정)**: B02_Hocheon#286 4층(바닥 10.66, 브리지 10.65) 벽 (43.5, 85.9)에 폭 1.8 m 두 짝 문, 문 안쪽 실 자리(폭 6 m)는 비워 복도와 이음
- +v쪽 실 폭(m, u 89.9~104.8, 같은 폭 2칸 → 창 피해 옮긴 뒤): 7.5 7.5
- −v쪽 실 경계 u 97.3: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 폭(m, u 89.9~104.8, 같은 폭 2칸 → 창 피해 옮긴 뒤): 14.9
- 1층 시설 "학생지원서비스센터"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "학생지원서비스센터(DO 드림)"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "학생지원서비스센터(UP 드림)"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "가치공유본부"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "인권센터"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "예비군대대본부"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "인권센터"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "보건실"은 남는 실이 없어 표지를 붙이지 못함
- 3층 시설 "일학습병행공동훈련센터"은 남는 실이 없어 표지를 붙이지 못함
- 4층 시설 "컴퓨터전자공학과(학과사무실)"은 남는 실이 없어 표지를 붙이지 못함
- 4층 시설 "강사연구실"은 남는 실이 없어 표지를 붙이지 못함
- 4층 시설 "학생상담센터"은 남는 실이 없어 표지를 붙이지 못함
- 11층 시설 "혁신지원사업단"은 남는 실이 없어 표지를 붙이지 못함
- 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 2개 점으로 돌아감(격자 길찾기)

부속 블록 실내 4개 (B 등급, 배치는 모두 가정. 층 바닥 Y는 각 블록 데이터):

| 블록 | 종류 | 층 | 배치 | 관측 창 | 막힌 창 | 개구부(층) |
|---|---|---|---|---|---|---|
| B02_Hocheon#283 | wing | B1~9 | 홀 | 9 | 0 | B02_Hocheon#286: B1/1, B02_Hocheon#324: B1/1/2 |
| B02_Hocheon#311 | wing | B1~3 | 홀 | 3 | 0 | B02_Hocheon#286: B1/1, B02_Hocheon#290: B1/1 |
| B02_Hocheon#290 | wing | B1~10 | 홀 | 20 | 0 | B02_Hocheon#286: B1/1/2, B02_Hocheon#311: B1/1 |
| B02_Hocheon#324 | wing | B1~4 | 홀 | 4 | 0 | B02_Hocheon#286: B1/1/2, B02_Hocheon#283: B1/1/2 |

| 표지 (배정은 추정) |
|---|
| B1층 +v쪽 1번째 실: 지하주차장 |
| B1층 +v쪽 2번째 실: 방재실 |
| 1층 +v쪽 1번째 실: 국제교류센터 |
| 1층 −v쪽 1번째 실: 평생교육원 |
| 2층 +v쪽 1번째 실: 교육혁신본부 |
| 2층 +v쪽 2번째 실: 학생지원처(학생지원팀, 장애학생지원센터, 보건실) |
| 2층 −v쪽 1번째 실: 사무처(구매관재팀) |
| 3층 +v쪽 1번째 실: 소프트웨어공학과 |
| 3층 +v쪽 2번째 실: 디지털트윈엘리베이터학과 |
| 3층 −v쪽 1번째 실: AI융합콘텐츠학과(학과사무실) |
| 4층 +v쪽 2번째 실: 학생상담센터 |
| 5층 +v쪽 1번째 실: Creative Make Center 실습공간 |
| 5층 +v쪽 2번째 실: 강의실 |
| 5층 −v쪽 1번째 실: 옥외정원 |
| 6층 +v쪽 1번째 실: Creative Make Center 교육공간 |
| 6층 +v쪽 2번째 실: 강의실 |
| 7층 +v쪽 1번째 실: 강의실 |
| 7층 +v쪽 2번째 실: 아고라홀(하층) |
| 7층 −v쪽 1번째 실: 휴게 공간 |
| 8층 +v쪽 1번째 실: 강의실 |
| 8층 +v쪽 2번째 실: 아고라홀(상층) |
| 8층 −v쪽 1번째 실: 휴게 공간 |
| 9층 +v쪽 1번째 실: 패션산업학과(학과사무실) |
| 9층 +v쪽 2번째 실: 강의실 |
| 9층 −v쪽 1번째 실: 휴게 공간 |
| 10층 +v쪽 1번째 실: 강의실 |
| 10층 +v쪽 2번째 실: 휴게 공간 |
| 11층 +v쪽 1번째 실: 법인사무국 |
| 11층 +v쪽 2번째 실: 이사장실 |
| 11층 −v쪽 1번째 실: 대회의실 |

### B03_Sejong

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(B03_Sejong#197, B03_Sejong#172) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B1 7.90, 1 11.50, 2 14.71, 3 17.92, 4 21.13, 5 24.34, 6 27.56, 7 30.77, 8 33.98, 9 37.19. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 171개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B03_Sejong#174): 외관 모듈 창 171개 중 실내 유리 면과 맞는 창 171개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창과 거의 나란해 창 앞을 막는 벽 9곳은 만들지 않음 (가정)
- 창 앞에서 실내 벽 끝을 띄운 곳 18곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- 출입구 (58.7, 31.1) → 1층 (지면과 가장 가까운 층)
- +v쪽 실 경계 u 36.0 → 36.6 (창을 피해 옮김)
- +v쪽 실 경계 u 42.5 → 43.6 (창을 피해 옮김)
- +v쪽 실 폭(m, u 23.1~49.0, 같은 폭 4칸 → 창 피해 옮긴 뒤): 6.5 7.0 7.0 5.4
- −v쪽 실 경계 u 29.6 → 28.6 (창을 피해 옮김)
- −v쪽 실 폭(m, u 23.1~49.0, 같은 폭 4칸 → 창 피해 옮긴 뒤): 5.5 7.4 6.5 6.5

| 표지 (배정은 추정) |
|---|
| B1층 +v쪽 1번째 실: 기자재실 |
| B1층 +v쪽 2번째 실: 헬스장 |
| B1층 +v쪽 3번째 실: 서일피트니스센터 |
| 1층 +v쪽 1번째 실: 실습실 |
| 2층 +v쪽 1번째 실: 사회복지학과(학과사무실) |
| 2층 +v쪽 2번째 실: 실습실 |
| 3층 +v쪽 1번째 실: 식품영양학과(학과사무실) |
| 3층 +v쪽 2번째 실: 실습실 |
| 4층 +v쪽 1번째 실: 실습실 |
| 5층 +v쪽 1번째 실: 강의실 |
| 5층 +v쪽 2번째 실: 실습실 |
| 6층 +v쪽 1번째 실: 강의실 |
| 6층 +v쪽 2번째 실: 실습실 |
| 6층 +v쪽 3번째 실: 간호학과(학과사무실) |
| 7층 +v쪽 1번째 실: 실습실 |
| 8층 +v쪽 1번째 실: 강의실 |
| 8층 +v쪽 2번째 실: 실습실 |
| 9층 +v쪽 1번째 실: 실습실 |

### B04_Seoil

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(추정 계단실) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: 1 14.00, 2 17.12, 3 20.23, 4 23.35, 5 26.47, 6 29.58. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 54개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B04_Seoil#79): 외관 모듈 창 54개 중 실내 유리 면과 맞는 창 54개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창과 거의 나란해 창 앞을 막는 벽 18곳은 만들지 않음 (가정)
- 창 앞에서 실내 벽 끝을 띄운 곳 18곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- 경고: 계단실 B04_Seoil#73: 폭이나 길이가 모자라 계단을 만들지 않음
- **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u -28.6~-22.7)
- 출입구 (14.4, -38.7) → 1층 (데이터의 문 층 1F, 추정 (문 앞 포치 바닥 Y 14.2 = 1층 14.0))
- +v쪽 실 경계 u -16.4 → -14.1 (창을 피해 옮김)
- +v쪽 실 경계 u -10.0 → -9.8 (창을 피해 옮김)
- +v쪽 실 폭(m, u -22.7~-3.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 8.6 4.3 6.1
- −v쪽 실 폭(m, u -22.7~-3.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 6.4 6.4 6.4

| 표지 (배정은 추정) |
|---|
| 1층 +v쪽 1번째 실: 환경안전혁신본부 |
| 1층 +v쪽 2번째 실: 실습실 |
| 1층 +v쪽 3번째 실: 서일학보사 |
| 2층 +v쪽 1번째 실: 생명화학공학과(학과사무실) |
| 2층 +v쪽 2번째 실: 실습실 |
| 3층 +v쪽 1번째 실: 커뮤니케이션디자인학과(학과사무실) |
| 3층 +v쪽 2번째 실: 실습실 |
| 4층 +v쪽 1번째 실: 실내디자인학과(학과사무실) |
| 4층 +v쪽 2번째 실: 실습실 |
| 5층 +v쪽 1번째 실: 건축공학과(학과사무실) |
| 5층 +v쪽 2번째 실: 실습실 |
| 6층 +v쪽 1번째 실: 실습실 |

### B05_Jideok

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(B05_Jideok#132, B05_Jideok#121) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B1 11.50, 1 14.70, 2 17.70, 3 20.70, 4 23.70, 5 26.70, 6 29.70, 7 32.70. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 142개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B05_Jideok#90): 외관 모듈 창 142개 중 실내 유리 면과 맞는 창 142개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B05_Jideok#75): 외관 모듈 창 45개 중 실내 유리 면과 맞는 창 45개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B05_Jideok#136): 외관 모듈 창 25개 중 실내 유리 면과 맞는 창 25개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 앞에서 실내 벽 끝을 띄운 곳 5곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- B05_Jideok#90 ↔ B05_Jideok#75 맞닿은 벽 9.9 m, 가운데 (-31.2, -63.7)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(17.70), 3(20.70), 4(23.70), 5(26.70), 6(29.70), 7(32.70)
- B05_Jideok#90 ↔ B05_Jideok#136 맞닿은 벽 13.1 m, 가운데 (-31.3, -34.4)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(17.70), 3(20.70), 4(23.70), 5(26.70), 6(29.70), 7(32.70)
- 출입구 (-20.9, -31.3) → 1층 (데이터의 문 층 1F, 추정 (공식 사진: 문이 앞 지면보다 높고 흰 난간벽의 경사로 또는 계단이 있음. 벽 앞 지면 Y 12.3~12.5, 1층 14.7(2026-12-15 판정))) — **문 위치는 door_***: 출입구 점 (-27.0, -22.5)에서 벽 위 문 (-20.9, -31.3) 1F Y 14.70 (추정 (벽을 따라 ±4 m))
- **보조 출입구(31단계)**: (-34.9, -75.6) → B05_Jideok#75 1층(바닥 14.70, 문 바닥 14.70) 실내 벽 개구부·포털 상자로 연결, 그 층은 홀(가정)
- +v쪽 실 경계 u -62.7 → -64.2 (창을 피해 옮김)
- +v쪽 실 경계 u -55.5 → -56.4 (창을 피해 옮김)
- +v쪽 실 폭(m, u -70.0~-48.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 5.7 7.9 8.0
- −v쪽 실 폭(m, u -70.0~-48.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 7.2 7.2 7.2
- 경고: 계단실 B05_Jideok#132의 문 앞이 다른 계단실 안 → 이 계단실로는 들어갈 수 없음(보행 경로는 다른 계단실)
- 보행 경로: (-2.1, -36.3) Y 13.11에서 문 앞 외부 계단(추정) 아래 (-3.5, -35.8) Y 13.03로, 1단을 올라 문으로
- 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 5개 점으로 돌아감(격자 길찾기)

부속 블록 실내 2개 (B 등급, 배치는 모두 가정. 층 바닥 Y는 각 블록 데이터):

| 블록 | 종류 | 층 | 배치 | 관측 창 | 막힌 창 | 개구부(층) |
|---|---|---|---|---|---|---|
| B05_Jideok#75 | wing | B1~5 | 복도+실 (진입 층 1은 홀) | 45 | 0 | B05_Jideok#90: B1/1 |
| B05_Jideok#136 | wing | B1~6 | 홀 | 25 | 0 | B05_Jideok#90: B1/1 |

| 표지 (배정은 추정) |
|---|
| B1층 +v쪽 1번째 실: 시청각실 |
| B1층 +v쪽 2번째 실: 세미나실 |
| B1층 +v쪽 3번째 실: 동아리연합회 |
| 1층 +v쪽 1번째 실: 서일방송국 |
| 1층 +v쪽 2번째 실: 동아리실 |
| 2층 +v쪽 1번째 실: 총학생회 |
| 2층 +v쪽 2번째 실: 대의원회 |
| 3층 +v쪽 1번째 실: 유아교육학과 |
| 3층 +v쪽 2번째 실: 전기공학과(학과사무실) |
| 4층 +v쪽 1번째 실: 비즈니스중국어과 |
| 4층 +v쪽 2번째 실: 생활가구디자인과 |
| 4층 +v쪽 3번째 실: 정보통신공학과(학과사무실) |
| 5층 +v쪽 1번째 실: 비즈니스일본어과 |
| 5층 +v쪽 2번째 실: 비즈니스영어과(학과사무실) |
| 6층 +v쪽 1번째 실: 레저스포츠학과(학과사무실) |
| 6층 +v쪽 2번째 실: 강의실 |
| 7층 +v쪽 1번째 실: 강의실 |

### B06_Nuri

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(추정 계단실) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B1 5.90, 1 9.50, 2 12.80, 3 16.10, 4 19.40, 5 22.70, 6 26.00, 7 29.30. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 14개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B06_Nuri#77): 외관 모듈 창 10개 중 실내 유리 면과 맞는 창 10개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B06_Nuri#94): 외관 모듈 창 16개 중 실내 유리 면과 맞는 창 16개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B06_Nuri#141): 외관 모듈 창 3개 중 실내 유리 면과 맞는 창 3개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B06_Nuri#110): 외관 모듈 창 7개 중 실내 유리 면과 맞는 창 7개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 경고: 계단실 B06_Nuri#102: 폭이나 길이가 모자라 계단을 만들지 않음
- **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u -81.6~-75.8)
- B06_Nuri#77 ↔ B06_Nuri#94 맞닿은 벽 4.0 m, 가운데 (-71.3, -51.9)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.80), 3(16.10), 4(19.40), 5(22.70), 6(26.00), 7(29.30)
- B06_Nuri#77 ↔ B06_Nuri#110 맞닿은 벽 7.4 m, 가운데 (-63.4, -50.4)에 **연결 개구부(가정)**: 연 층 B1, 1, 2, 3, 4 / 층 높이가 달라 막은 층 5(22.70), 6(26.00), 7(29.30)
- B06_Nuri#94 ↔ B06_Nuri#141 맞닿은 벽 18.1 m, 가운데 (-61.8, -33.2)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.45), 3(15.40), 4(18.35)
- B06_Nuri#94 ↔ B06_Nuri#110 맞닿은 벽 10.3 m, 가운데 (-61.7, -43.1)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.45), 3(15.40), 4(18.35)
- 출입구 미확보 → 진입 장치·보행 테스트 없음
- +v쪽 실 폭(m, u -75.8~-55.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 6.8 6.8 6.8
- −v쪽 실 경계 u -69.0: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 경계 u -62.1: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 폭(m, u -75.8~-55.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 20.5
- 1층(바닥 9.50)은 옥외 테라스 층(Y 9.50~16.10) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)
- 2층(바닥 12.80)은 옥외 테라스 층(Y 9.50~16.10) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)
- 보행 테스트 없음: 출입구 미확보

부속 블록 실내 3개 (B 등급, 배치는 모두 가정. 층 바닥 Y는 각 블록 데이터):

| 블록 | 종류 | 층 | 배치 | 관측 창 | 막힌 창 | 개구부(층) |
|---|---|---|---|---|---|---|
| B06_Nuri#94 | wing | B1~4 | 홀 | 16 | 0 | B06_Nuri#77: B1/1, B06_Nuri#141: B1/1, B06_Nuri#110: B1/1 |
| B06_Nuri#141 | wing | B1~1 | 홀 | 3 | 0 | B06_Nuri#94: B1/1 |
| B06_Nuri#110 | wing | B1~7 | 홀 | 7 | 0 | B06_Nuri#77: B1/1/2/3/4, B06_Nuri#94: B1/1 |

| 표지 (배정은 추정) |
|---|
| B1층 +v쪽 1번째 실: 실습실 |
| 1층 +v쪽 1번째 실: 실습실 |
| 2층 +v쪽 1번째 실: 스마트자동차공학과(학과사무실) |
| 2층 +v쪽 2번째 실: 실습실 |
| 2층 +v쪽 3번째 실: 학생 테라스 ATM |
| 3층 +v쪽 1번째 실: 건설시스템공학과(학과사무실) |
| 3층 +v쪽 2번째 실: 강의실 |
| 4층 +v쪽 1번째 실: 실습실 |
| 5층 +v쪽 1번째 실: 실습실 |
| 6층 +v쪽 1번째 실: 실습실 |
| 7층 +v쪽 1번째 실: 스마트경영학과(학과사무실) |
| 7층 +v쪽 2번째 실: 실습실 |

### B07_Library

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(B07_Library#51) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: 1 16.40, 2 20.05, 3 23.70, 4 27.35, 5 31.00, 6 34.65, 7 38.30, 8 41.95, 9 45.60, 10 49.25, 11 52.90, 12 56.55. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 98개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B07_Library#31): 외관 모듈 창 98개 중 실내 유리 면과 맞는 창 98개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 흙에 묻히는 변(earth_bermed)의 창 16개는 묻힌 높이(1층 바닥 + 데이터의 최대 지형 높이)까지 창 검사에서 제외
- 창과 거의 나란해 창 앞을 막는 벽 11곳은 만들지 않음 (가정)
- 창 앞에서 실내 벽 끝을 띄운 곳 31곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- 경고: 계단실 B07_Library#39: 폭이나 길이가 모자라 계단을 만들지 않음
- 계단실 단서 B07_Library#cylinder: 원통 계단실 B07_Library#cylinder와 겹쳐 쓰지 않음(원통을 계단실로 봄)
- **원통 계단실 진입(가정)**: 출입구 (0.2, -79.0)는 B07_Library#cylinder 벽 → 원통 1층을 출입구 홀로 봄
- 출입구 (0.2, -79.0) → 1층 (데이터의 문 층 1F, 추정 (원통 출입구층 = 1층, 1층 바닥 16.4로 정함. comparison.md 27)) — **문 위치는 door_***: 출입구 점 (0.2, -79.0)에서 벽 위 문 (0.2, -79.0) 1F Y 16.40 (추정 (±2 m))
- **원통 계단실 B07_Library#cylinder(가정)**: 계단은 각 층 참(각도 72°~208°)에서 시작해 벽을 따라 반시계로 224° 감겨 다음 층 참에 닿음. 가운데 지름 2.4 m는 뚫림. 주 블록 쪽 문(각도 190°)은 층 높이가 같은 12개 층에 둠, 1층 출입구 각도 90°
- +v쪽 실 경계 u -73.3: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- +v쪽 실 경계 u -66.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- +v쪽 실 폭(m, u -79.6~-60.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 19.1
- −v쪽 실 경계 u -73.3 → -75.8 (창을 피해 옮김)
- −v쪽 실 경계 u -66.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 폭(m, u -79.6~-60.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 3.9 15.2
- 1층 시설 "서일어울림라운지"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "도서자동반납기"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "프린터"은 남는 실이 없어 표지를 붙이지 못함
- 2층 시설 "서일어울림라운지 스터디룸"은 남는 실이 없어 표지를 붙이지 못함
- 9층 시설 "정보검색실"은 남는 실이 없어 표지를 붙이지 못함
- 10층 시설 "도서자동대출반납기"은 남는 실이 없어 표지를 붙이지 못함
- 12층 시설 "영상정보실"은 남는 실이 없어 표지를 붙이지 못함
- 보행 경로: 원통 계단실로 1층 → 12층

| 표지 (배정은 추정) |
|---|
| 1층 +v쪽 1번째 실: 서일어울림라운지 |
| 1층 −v쪽 1번째 실: 무인도서반납기 |
| 2층 +v쪽 1번째 실: 중랑구어린이급식관리지원센터 |
| 2층 −v쪽 1번째 실: 서일홍보대사실 |
| 2층 −v쪽 2번째 실: 스터디룸 |
| 3층 +v쪽 1번째 실: 미디어출판학과(학과사무실) |
| 3층 −v쪽 1번째 실: 실습실 |
| 4층 +v쪽 1번째 실: 자산법률학과(학과사무실) |
| 4층 −v쪽 1번째 실: 강의실 |
| 5층 +v쪽 1번째 실: 세무회계학과(학과사무실) |
| 5층 −v쪽 1번째 실: 강의실 |
| 6층 +v쪽 1번째 실: 강의실 |
| 7층 +v쪽 1번째 실: 요양보호사교육원 |
| 7층 −v쪽 1번째 실: 강의실 |
| 8층 +v쪽 1번째 실: 자유열람실 |
| 9층 +v쪽 1번째 실: 자유열람실 |
| 9층 −v쪽 1번째 실: 정보검색실 |
| 9층 −v쪽 2번째 실: 자유열람실 |
| 10층 +v쪽 1번째 실: 제1자료열람실(사회과학/어학/문학) |
| 10층 −v쪽 1번째 실: 도서관운영팀 |
| 10층 −v쪽 2번째 실: 도서자동대출반납기 |
| 11층 +v쪽 1번째 실: 제2자료열람실(순수과학/기술과학/예술) |
| 11층 −v쪽 1번째 실: 대출·반납 |
| 11층 −v쪽 2번째 실: 대출반납카운터 |
| 12층 +v쪽 1번째 실: 제3자료열람실(총류/철학/종교/역사) |
| 12층 −v쪽 1번째 실: 도서관장실 |
| 12층 −v쪽 2번째 실: 영상정보실 |

### B08_Baeyang

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(B08_Baeyang#21, B08_Baeyang#3) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B3 10.30, B2 13.30, B1 16.30, 1 19.30, 2 22.97, 3 26.63, 4 30.30, 5 33.97, 6 37.63. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 42개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B08_Baeyang#1): 외관 모듈 창 42개 중 실내 유리 면과 맞는 창 42개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#26): 외관 모듈 창 16개 중 실내 유리 면과 맞는 창 16개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#15): 외관 모듈 창 6개 중 실내 유리 면과 맞는 창 6개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#4): 외관 모듈 창 29개 중 실내 유리 면과 맞는 창 29개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#4se): 외관 모듈 창 14개 중 실내 유리 면과 맞는 창 14개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#63): 외관 모듈 창 15개 중 실내 유리 면과 맞는 창 15개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#24): 외관 모듈 창 14개 중 실내 유리 면과 맞는 창 14개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#9): 외관 모듈 창 14개 중 실내 유리 면과 맞는 창 14개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#4nw): 외관 모듈 창 14개 중 실내 유리 면과 맞는 창 14개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 깊이 검사(B08_Baeyang#4e): 외관 모듈 창 7개 중 실내 유리 면과 맞는 창 7개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창과 거의 나란해 창 앞을 막는 벽 6곳은 만들지 않음 (가정)
- 창 앞에서 실내 벽 끝을 띄운 곳 29곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- **복도 대체 규칙(가정)**: 계단실 문 사이 u -72.2~-73.9(-1.7 m)가 최소 2.5 m보다 짧아 복도를 장축 전체 u -84.3~-57.6로 잡음. 계단실 자리의 실·가구는 계단실을 피함
- B08_Baeyang#1 ↔ B08_Baeyang#4se 맞닿은 벽 5.7 m, 가운데 (-40.5, -126.1)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.97), 3(26.63), 4(30.30), 5(33.97), 6(37.63)
- B08_Baeyang#1 ↔ B08_Baeyang#24 맞닿은 벽 6.6 m, 가운데 (-35.4, -114.3)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.97), 3(26.63), 4(30.30), 5(33.97), 6(37.63)
- B08_Baeyang#1 ↔ B08_Baeyang#4e 맞닿은 벽 6.4 m, 가운데 (-38.1, -120.3)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.97), 3(26.63), 4(30.30), 5(33.97), 6(37.63)
- B08_Baeyang#26 ↔ B08_Baeyang#15 맞닿은 벽 18.4 m, 가운데 (-67.0, -107.9)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.83), 3(26.35), 4(29.88)
- B08_Baeyang#26 ↔ B08_Baeyang#63 맞닿은 벽 5.5 m, 가운데 (-56.1, -86.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.83), 3(26.35), 4(29.88)
- B08_Baeyang#15 ↔ B08_Baeyang#9 맞닿은 벽 5.8 m, 가운데 (-57.1, -119.1)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
- B08_Baeyang#15 ↔ B08_Baeyang#4nw 맞닿은 벽 5.5 m, 가운데 (-51.9, -107.4)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
- B08_Baeyang#15 ↔ B08_Baeyang#4w 맞닿은 벽 7.0 m, 가운데 (-54.5, -113.2)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
- B08_Baeyang#4 ↔ B08_Baeyang#4se 맞닿은 벽 6.4 m, 가운데 (-44.4, -124.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
- B08_Baeyang#4 ↔ B08_Baeyang#24 맞닿은 벽 6.2 m, 가운데 (-39.1, -112.9)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
- B08_Baeyang#4 ↔ B08_Baeyang#9 맞닿은 벽 6.1 m, 가운데 (-53.7, -120.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
- B08_Baeyang#4 ↔ B08_Baeyang#4nw 맞닿은 벽 6.0 m, 가운데 (-48.4, -108.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
- B08_Baeyang#4 ↔ B08_Baeyang#4w 맞닿은 벽 7.0 m, 가운데 (-51.0, -114.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
- B08_Baeyang#4 ↔ B08_Baeyang#4e 맞닿은 벽 6.5 m, 가운데 (-41.7, -118.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
- B08_Baeyang#4se ↔ B08_Baeyang#4e 맞닿은 벽 3.9 m, 가운데 (-41.3, -122.6)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.47), 3(27.64), 4(31.81), 5(35.99), 6(40.16), 7(44.33)
- B08_Baeyang#24 ↔ B08_Baeyang#4e 맞닿은 벽 3.9 m, 가운데 (-38.5, -116.6)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.49), 3(27.67), 4(31.86), 5(36.04), 6(40.23), 7(44.41)
- B08_Baeyang#9 ↔ B08_Baeyang#4w 맞닿은 벽 3.7 m, 가운데 (-54.1, -117.2)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.50), 3(27.70), 4(31.90), 5(36.10), 6(40.30), 7(44.50)
- B08_Baeyang#4nw ↔ B08_Baeyang#4w 맞닿은 벽 3.7 m, 가운데 (-51.4, -110.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.49), 3(27.67), 4(31.86), 5(36.04), 6(40.23), 7(44.41)
- **부속 블록을 거쳐 진입(가정)**: 출입구 (-41.8, -108.3) → B08_Baeyang#4 → B08_Baeyang#4se → B08_Baeyang#1 (1층 높이 19.30, 지나는 부속 블록의 이 층은 홀)
- 출입구 (-41.8, -108.3) → 1층 (지면과 가장 가까운 층) — **문 위치는 door_***: 출입구 점 (-39.5, -102.5)에서 벽 위 문 (-41.8, -108.3) 1F Y 19.30 (추정 (±2 m))
- **보조 출입구(31단계)**: (-64.0, -81.5) → B08_Baeyang#26 B3층(바닥 10.30, 문 바닥 10.30) 실내 벽 개구부·포털 상자로 연결, 그 층은 홀(가정)
- **보조 출입구(31단계)**: (-42.5, -108.0) → B08_Baeyang#4 1층(바닥 19.30, 문 바닥 19.40) 실내 벽 개구부·포털 상자로 연결, 그 층은 홀(가정)
- +v쪽 실 경계 u -77.6 → -79.4 (창을 피해 옮김)
- +v쪽 실 경계 u -70.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- +v쪽 실 폭(m, u -84.3~-57.6, 같은 폭 4칸 → 창 피해 옮긴 뒤): 4.9 15.2 6.7
- −v쪽 실 경계 u -77.6: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 경계 u -70.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 폭(m, u -84.3~-57.6, 같은 폭 4칸 → 창 피해 옮긴 뒤): 20.1 6.7
- 1층 시설 "산학협력단"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "SU대학일자리본부"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "교육혁신본부(교수학습지원센터, 원격교육지원센터)"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "강의실"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "서일대학교 일자리 카페"은 남는 실이 없어 표지를 붙이지 못함
- 1층 시설 "프린터"은 남는 실이 없어 표지를 붙이지 못함
- 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 2개 점으로 돌아감(격자 길찾기)

부속 블록 실내 10개 (B 등급, 배치는 모두 가정. 층 바닥 Y는 각 블록 데이터):

| 블록 | 종류 | 층 | 배치 | 관측 창 | 막힌 창 | 개구부(층) |
|---|---|---|---|---|---|---|
| B08_Baeyang#26 | wing | B3~4 | 홀 | 16 | 0 | B08_Baeyang#15: B3/B2/B1/1, B08_Baeyang#63: B3/B2/B1/1 |
| B08_Baeyang#15 | wing | B3~6 | 복도+실 (진입 층 B3은 홀) | 6 | 0 | B08_Baeyang#26: B3/B2/B1/1, B08_Baeyang#9: B3/B2/B1/1, B08_Baeyang#4nw: B3/B2/B1/1, B08_Baeyang#4w: B3/B2/B1/1 |
| B08_Baeyang#4 | pavilion | B3~7 | 홀 | 29 | 0 | B08_Baeyang#4se: B3/B2/B1/1, B08_Baeyang#24: B3/B2/B1/1, B08_Baeyang#9: B3/B2/B1/1, B08_Baeyang#4nw: B3/B2/B1/1, B08_Baeyang#4w: B3/B2/B1/1, B08_Baeyang#4e: B3/B2/B1/1 |
| B08_Baeyang#4se | pavilion | B3~7 | 홀 | 14 | 0 | B08_Baeyang#1: B3/B2/B1/1, B08_Baeyang#4: B3/B2/B1/1, B08_Baeyang#4e: B3/B2/B1/1 |
| B08_Baeyang#63 | wing | B3~5 | 홀 | 15 | 0 | B08_Baeyang#26: B3/B2/B1/1 |
| B08_Baeyang#24 | pavilion | B3~7 | 홀 | 14 | 0 | B08_Baeyang#1: B3/B2/B1/1, B08_Baeyang#4: B3/B2/B1/1, B08_Baeyang#4e: B3/B2/B1/1 |
| B08_Baeyang#9 | pavilion | B3~7 | 홀 | 14 | 0 | B08_Baeyang#15: B3/B2/B1/1, B08_Baeyang#4: B3/B2/B1/1, B08_Baeyang#4w: B3/B2/B1/1 |
| B08_Baeyang#4nw | pavilion | B3~7 | 홀 | 14 | 0 | B08_Baeyang#15: B3/B2/B1/1, B08_Baeyang#4: B3/B2/B1/1, B08_Baeyang#4w: B3/B2/B1/1 |
| B08_Baeyang#4w | pavilion | B3~7 | 홀 | 0 | 0 | B08_Baeyang#15: B3/B2/B1/1, B08_Baeyang#4: B3/B2/B1/1, B08_Baeyang#9: B3/B2/B1/1, B08_Baeyang#4nw: B3/B2/B1/1 |
| B08_Baeyang#4e | pavilion | B3~7 | 홀 | 7 | 0 | B08_Baeyang#1: B3/B2/B1/1, B08_Baeyang#4: B3/B2/B1/1, B08_Baeyang#4se: B3/B2/B1/1, B08_Baeyang#24: B3/B2/B1/1 |

| 표지 (배정은 추정) |
|---|
| B3층 +v쪽 1번째 실: 예다움홀(하층) |
| B3층 +v쪽 2번째 실: 실습실 |
| B2층 +v쪽 1번째 실: 예다움홀(상층) |
| B2층 +v쪽 2번째 실: 편의점(이마트24) |
| B1층 +v쪽 1번째 실: 영화방송공연예술학과 |
| B1층 +v쪽 2번째 실: 웹툰스토리텔링학과(학과사무실) |
| B1층 +v쪽 3번째 실: 실습실 |
| B1층 −v쪽 1번째 실: 강의실 |
| 1층 +v쪽 1번째 실: 산학협력처 |
| 2층 +v쪽 1번째 실: ICT지원실 |
| 2층 +v쪽 2번째 실: 공용컴퓨터실습실 |
| 2층 +v쪽 3번째 실: 배달존 |
| 3층 +v쪽 1번째 실: 공용컴퓨터실습실 |
| 3층 +v쪽 2번째 실: 휴게실 |
| 4층 +v쪽 1번째 실: 어학실 |
| 4층 +v쪽 2번째 실: 강의실 |
| 4층 +v쪽 3번째 실: 공용컴퓨터실습실 |
| 4층 −v쪽 1번째 실: 여학생 휴게실 |
| 5층 +v쪽 1번째 실: VMD&전시디자인학과(학과사무실) |
| 5층 +v쪽 2번째 실: 강의실 |
| 5층 +v쪽 3번째 실: 야외휴게실 |
| 5층 −v쪽 1번째 실: 휴게실 |
| 6층 +v쪽 1번째 실: 디지털혁신본부 |
| 6층 +v쪽 2번째 실: 강의실 |
| 6층 +v쪽 3번째 실: 휴게실 |

### B09_Club

- **사실(데이터)**: 외곽선과 층 바닥 Y(외관 main 블록과 같음), 1층 출입구 위치, 층별 시설 이름(interiors.json, 학교 층별 안내).
- **가정**:
  - 계단실: 옥탑 블록(추정 계단실) 아래로 이어진다고 봄. 왕복 계단(중간참)
  - 장축(가장 긴 변 방향) 중앙 복도. 복도는 두 계단실 문 사이
  - 복도 양쪽은 같은 폭의 실. 관측 입면의 창 위에 오는 칸막이는 창 사이로 옮김
  - 1층 출입구 쪽 실을 로비로 엶
  - 승강기는 위치 미확보라 만들지 않음
- **시설을 특정 실에 배정한 것은 추정**입니다(표지는 문 옆에만 붙임, 실 안은 닫힌 문).
- **치수는 `interior_defaults.json`의 추정(임시)**입니다: 바깥벽 안쪽 두께 0.25 m, 칸막이 0.15 m, 복도 폭 2.4 m, 실 폭 6.5 m, 계단 폭 1.4 m, 참 1.2 m.
- 층 바닥 Y: B2 0.20, B1 4.10, 1 8.00, 2 11.90. interiors.json의 level_y(이전 높이 규칙으로 계산한 값)는 쓰지 않음.
- 창 검사(관측 입면의 창 8개 × 층): 실내 벽에 막힌 창 **0개**
- 창 깊이 검사(B09_Club#162): 외관 모듈 창 8개 중 실내 유리 면과 맞는 창 8개, 어긋난 창 **0개** (벽에 붙인 창: 벽 두께 = 안쪽 마감 0.25 m + 유리 띄움 0.03 m + 0.01 m, 25단계 들인 창: 바깥·실내 유리가 같은 면 ±0.05 m)
- 창 앞에서 실내 벽 끝을 띄운 곳 4곳 (가정: 창이 있는 바깥벽에 칸막이가 닿지 않게 0.4 m 틈)
- **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u -3.0~2.9)
- 출입구 (-18.4, 16.7) → B1층 (데이터의 문 층 B1, 추정 (층 높이 맞춤 추론. 아래 door_basis)) — **문 위치는 door_***: 출입구 점 (-19.4, 17.1)에서 벽 위 문 (-18.4, 16.7) B1 Y 4.10 (추정 (사진 근거 없음, 높이로만 고른 자리. W벽 위 위치 ±5 m. 문이 실제로 없을 수도 있음))
- **보조 출입구(31단계)**: (-9.4, 1.8) → B09_Club#162 2층(바닥 11.90, 문 바닥 11.90) 실내 벽 개구부·포털 상자로 연결
- +v쪽 실 경계 u 8.7 → 11.8 (창을 피해 옮김)
- +v쪽 실 폭(m, u 2.9~14.5, 같은 폭 2칸 → 창 피해 옮긴 뒤): 8.9 2.7
- −v쪽 실 경계 u 8.7: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
- −v쪽 실 폭(m, u 2.9~14.5, 같은 폭 2칸 → 창 피해 옮긴 뒤): 11.6

| 표지 (배정은 추정) |
|---|
| B2층 +v쪽 1번째 실: 실내체육관 |
| B2층 +v쪽 2번째 실: 실내체육관 |
| B1층 +v쪽 2번째 실: 주차장 |
| 1층 +v쪽 1번째 실: 동아리실 |
| 1층 +v쪽 2번째 실: 주차장 |
| 2층 +v쪽 1번째 실: 학생식당 |

## 10. 생성 로그

```
데이터: neighborhood.json(30단계): 주변 건물 37동 바꿈·346동 더함(OSM 반경 800 m, 높이 규칙 포함)
위 단 terrace/nuri_east(P0 raised_terraces): Y 12.9(±0.4), 외곽선 6점(±2~3 m), 변 종류 옹벽 1·건물 2·사면 3(옹벽 아닌 변은 미확인이라 사면)
필로티 통로 바닥(P0 099c097): B06_Nuri#77 남 Y 11.3(z -74.1) → 북 Y 10.9(z -43.1) 완만한 면으로 고정, 둘레 3 m에서 지형으로 이음
environment.json 지형점 483개 중 386개 사용 (단·건물 안, 0.5 m 안 중복 제외)
로드뷰 A1 지면 (-1.9, 93.3) Y -0.8: 제어점으로 넣음
로드뷰 A2 지면 (-1.9, 93.3) Y -0.8: 단 안이거나 0.5 m 안에 관측이 있어 넣지 않음
로드뷰 A3 지면 (-1.9, 93.3) Y -0.8: 단 안이거나 0.5 m 안에 관측이 있어 넣지 않음
로드뷰 B1 지면 (15.3, 129.3) Y -0.9: 제어점으로 넣음
로드뷰 C1 지면 (-37.2, 73.4) Y 0.5: 제어점으로 넣음
로드뷰 D1 지면 (-60.8, 19.0) Y 5.2: 제어점으로 넣음
로드뷰 E1 지면 (-80.5, -27.0) Y 7.7: 제어점으로 넣음
로드뷰 F1 지면 (-80.9, -98.6) Y 11.0: 제어점으로 넣음
로드뷰 G1 지면 (-9.1, 88.9) Y -1.0: 제어점으로 넣음
로드뷰 SV1 지면 (1.5, 74.0) Y 0.3: 제어점으로 넣음
로드뷰 SV2 지면 (2.0, 87.0) Y -0.3: 제어점으로 넣음
로드뷰 SV4 지면 (-87.0, -67.6) Y 8.2: 제어점으로 넣음
로드뷰 SV7 지면 (-20.0, 110.0) Y -2.9: 제어점으로 넣음
낮은 옹벽(29단계, P0 fa23ee9) 2개: 선 양쪽 0.3 m 꺾임 제어점 76개(위 = top_y, 아래 = bottom_y, 관측). 선 1.2 m 안 관측점 4개를 높이로 나눔(위 0·아래 4), 반대쪽이나 선 0.8 m 안에 있던 3개는 그 쪽 0.8 m로 옮김(높이는 그대로)
경고: 단 terrace_nuri_east 옹벽 바깥 5 m 안에 단 높이에 가까운 관측점 (-50.0, -60.0) Y 10.9 — 옹벽 선 위치가 관측과 안 맞음 [VWorld profile: z=-60 (동서, 남측 건물군)]
경고: 단 terrace_nuri_east 옹벽 바깥 5 m 안에 단 높이에 가까운 관측점 (-48.0, -69.6) Y 11.2 — 옹벽 선 위치가 관측과 안 맞음 [environment: paths way/1416050570]
경고: 단 terrace_nuri_east 옹벽 바깥 5 m 안에 단 높이에 가까운 관측점 (-49.0, -74.0) Y 12.1 — 옹벽 선 위치가 관측과 안 맞음 [environment: paths way/1416050570]
경고: 단 terrace_nuri_east 옹벽 바깥 5 m 안에 단 높이에 가까운 관측점 (-48.0, -76.4) Y 12.7 — 옹벽 선 위치가 관측과 안 맞음 [environment: paths way/1416050570]
제어점: 관측 541개 + SRTM 520개 (캠퍼스 밖, 관측에서 40 m 이상 또는 관측 범위 밖 20 m 이상. 평활 30 m + 가까운 관측의 편차, 추정)
TIN 삼각형 2366개, 단 2개
대계단 아래 끝 패드(28단계, 추정): (13.5, 87.0) Y 0.30, 폭 7.7 m·깊이 1.5 m
계단 위 광장 포장 구역(28단계, 추정): x 25.0~47.7, z 70.0~86.5(브리지 동쪽 변 + 3.5 m), 남·동쪽 가장자리 화단 경계석
대계단 위 끝 단(28단계, 추정): Y 4.30, 계단 위 끝 변 ~ 유리 박스 동(서쪽 면 x 28.4, P0 27.0에서 계단과 겹치지 않게 옮김) ~ 북쪽 건물 벽 z 86.5
28단계 규칙 c(단·옹벽 계단, 추정): 새 계단 0곳. C_playground: 이어짐(사면 변 6, 사면 변 7, 사면 변 8, 사면 변 9); terrace_nuri_east: 이어짐(계단 sv/3_pilotis_stairs, 사면 변 0, 사면 변 1, 사면 변 4); grand_stair_foot: 이어짐(계단 stairs/grand, 사면 변 0, 사면 변 1, 사면 변 2); grand_stair_top: 이어짐(계단 stairs/grand, 경로 way/1416050580 낙차 -0.24 m). environment walls(선 옹벽)는 지형이 이어진 사면이라 경로와 겹치는 곳을 비움(OutdoorGenerator.Wall), 경로 기울기는 규칙 a가 처리
옥외 높이차(28단계, P0 outdoor_stairs.json 우선, 분류 규칙 추정): 계단 23곳(environment.json과 같은 id 1곳은 이 자료로 바꿈), 경사로 2곳(지형 그대로 + 난간벽·난간), 그대로 경사면 1곳(기울기 8% 이하), 뺌: way/1416050581(건물 외곽선 안). 끝 높이를 걷는 땅에 맞춤(자료→생성): ramp/jideok_front 12.4→11.6/14.0→11.9, obs/seoil_porch 12.9→13.0/14.2→13.5, obs/jideok_south_plaza 14.8→14.7/19.1→18.0, obs/hocheon_se_deck 4.1→4.8/4.6→4.1, sv/3_pilotis_stairs 11.2→11.3/12.9→12.9, sv/4_nuri_side_stairs 10.1→10.1/11.3→11.2, calc/01 11.6→11.7/12.7→12.5, calc/03 13.0→13.1/13.6→13.3, calc/04 10.7→11.1/11.8→11.8, calc/05 10.6→10.6/11.4→11.1, calc/06 10.9→11.2/12.1→11.4, calc/07 8.6→8.5/9.6→9.6, calc/08 3.4→3.5/4.0→3.9, calc/09 8.8→8.9/9.4→9.1, calc/10 9.6→10.4/10.8→10.8, calc/12 12.7→12.7/15.1→14.9, calc/13 16.8→16.7/19.2→19.1, calc/14 13.7→14.0/15.0→15.0, calc/15 12.0→12.4/12.8→12.8, calc/16 0.4→0.8/1.1→1.1. 건물 벽과 끼여 위치 오차 안에서 옮김: calc/10 2.8 m, calc/14 0.7 m. 필로티 통로 입구에 붙임(P0 099c097, 외곽선 어긋남 5~9 m): sv/4_nuri_side_stairs 위 끝을 필로티 통로 입구 앞에 붙여 7.5 m(가정)
건물 앞 포장(28단계, 추정): 땅에 닿는 블록 외곽선 3 m 안 격자 3686개를 지형과 1 m 안의 층 바닥 높이로 평평하게(5 m까지 줄어듦, 관측점 1.5 m·단·계단 근처 제외). 최대 높이 변화 0.60 m
포장 완만한 면(28단계 12부, 추정): 보도 무늬 자리(반경 14 m)와 캠퍼스 안 포장 피복·도로·보도 띠 격자 12010개를(출입구 3 m 안 제외, 포장 가장자리 2 m에서 줄임) 포장 격자 상자 필터(반경 3 m·3회) + 관측점 212곳 잔차(가우스 σ 2 m) 면으로(최대 1 m, 바깥 3 m에서 줄임, 단·계단 근처 제외), 최대 옮김 1.00 m, 관측점 자리 격자 높이차 최대 1.10 m
포장 옮김 고르기(33단계, 추정): 평활 단계들이 지형에 더한 옮김(raw와의 차)을 이웃 3×3 평균 4회로 폄(칸 26575개). 관측점 1.5 m·단·계단·낮은 옹벽 선 1.5 m·확정 출입구 3 m 안은 옮김 그대로. 옮김 2차 차분 최대 2.70 → 1.11 m
포장면 평활(26단계, 추정): 도로·보도 띠 안 격자 23154개를 반경 2 m 상자 필터 2회 값 쪽으로 최대 0.15 m 옮김(관측점에서 5 m 넘게 먼 2788개는 0.40 m까지, 0개는 차이가 커 상한까지만 = 실제 경사 변화로 봄). 관측점 1.5 m·단·계단 근처·확정 출입구 3 m 안은 원래 높이. 최대 높이 변화 0.62 m
지형 메시: X -150…200, Z -170…150, 격자 1 m, 청크 72개
원경 지형(29단계): terrain_far.json(SRTM GL1 300 m 격자, 퍼블릭 도메인)으로 고리 28개·꼭짓점 19430개·삼각형 37185개 메시 1개, 지구 곡률·굴절 강하(15 km에서 15.4 m) 뺌, 가장자리에서 0~150 m에 걸쳐 캠퍼스 지형 가장자리 높이와 섞음(첫 고리 15 m 높이차 최대 0.38 m), 최고 Y 656, 맨 바깥 +400 m(안개 속, 하늘 아래 반구 가림)
원경 근거리 도로 텍스처(31단계): 중심 ±1024 m, 2048 px(1 m/px), 간선도로 43줄(폭 10 m, 추정)·동네·서비스 도로 56줄(폭 6·4 m, 추정)·빌라 골목 0개를 아스팔트 색으로. 32단계: 칠은 캠퍼스 경계 100 m 안·남긴 주변 건물 외곽 상자 15 m 안만(도로 픽셀 14906개), 절차 빌라 off. 중앙선 없음(1 m/px에서 0.15 m 선은 6배 굵어짐). 메시는 그대로(고리 삼각형만 서브메시 2개로 나눔)
단 C_playground: Y 12.0(해발 52.0), 옹벽 구간 약 37 m(위치 추정), 옹벽 최대 낙차 11.7 m, 사면 구간 경계 틈 최대 0.09 m
단 terrace_nuri_east: Y 12.9(해발 52.9), 옹벽 구간 약 13 m(위치 추정), 옹벽 최대 낙차 1.8 m, 사면 구간 경계 틈 최대 1.25 m
단 grand_stair_foot: Y 0.3(해발 40.3), 옹벽 구간 약 0 m(위치 추정), 옹벽 최대 낙차 0.0 m, 사면 구간 경계 틈 최대 0.03 m
단 grand_stair_top: Y 4.3(해발 44.3), 옹벽 구간 약 12 m(위치 추정), 옹벽 최대 낙차 1.5 m, 사면 구간 경계 틈 최대 0.00 m
지면 피복(ground_cover 18개, 항공사진 판독): 기본(풀 섞인 땅) 2518 ㎡, 잔디·관목 2709 ㎡, 맨흙 180 ㎡, 포장 11851 ㎡, 숲 바닥 19591 ㎡, 도시 지면(캠퍼스 밖) 70896 ㎡, 블록 무늬 포장(거리뷰 관측 자리 근처) 852 ㎡; 경계에 걸친 삼각형 4475개는 피복 외곽선으로 잘라 나눔
면 대운동장(way/1416050562): Y 12.03, 밝은 연두색 인조잔디(P0 feature/pitch_turf, 색 추정), 흰 경기장 선(배치 추정, 자료 없음) 40.8 × 31.0 m, 방향 18°
주변 건물 범위(32단계, 사용자 지시 "학교 근처만"): 자료 385동 중 캠퍼스 경계에서 100 m 안에 걸치는 것(외곽선–경계 최단 거리)과 손배치 이웃(environment.json neighbor_buildings) 31동 남김, 354동 장면에서 뺌(자료 파일은 그대로). 손배치 이웃: 중랑구 향군회관
주변 건물 지면 차이 상위(31단계): way/1477767839 villa (-98, -106) P0 ground_y 16.0, 그려지는 지면(중심) 7.5, 차이 +8.5 m → 바닥 6.8(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1235287654 villa (-105, -34) P0 ground_y 10.0, 그려지는 지면(중심) 1.7, 차이 +8.3 m → 바닥 1.5(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1235287653 villa (-100, 3) P0 ground_y 9.0, 그려지는 지면(중심) 1.4, 차이 +7.6 m → 바닥 0.7(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1235287659 small (-75, 16) P0 ground_y 11.0, 그려지는 지면(중심) 3.7, 차이 +7.3 m → 바닥 1.3(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1235287660 house (-126, -25) P0 ground_y 9.0, 그려지는 지면(중심) 1.8, 차이 +7.2 m → 바닥 1.5(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1416050590 small (-104, 97) P0 ground_y 3.0, 그려지는 지면(중심) -3.8, 차이 +6.8 m → 바닥 -4.8(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1477767838 villa (-138, -86) P0 ground_y 12.0, 그려지는 지면(중심) 6.0, 차이 +6.0 m → 바닥 5.4(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1235287662 house (-131, -37) P0 ground_y 9.0, 그려지는 지면(중심) 3.0, 차이 +6.0 m → 바닥 2.0(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): way/1420329910 house (171, 59) P0 ground_y 22.0, 그려지는 지면(중심) 27.0, 차이 -5.0 m → 바닥 26.3(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 건물 지면 차이 상위(31단계): relation/20209402#2 villa (-116, 75) P0 ground_y 3.0, 그려지는 지면(중심) -1.8, 차이 +4.8 m → 바닥 -2.7(기초가 외곽선 아래 최저 지면까지 내려가 뜨지 않음)
주변 블록: OSM·이웃 건물 높이 있는 30동 생성, 높이 없거나 지면 밖인 1동은 지어내지 않고 생략. 지면 = 모델 지형(범위 안)·원경 고리 메시(밖) 높이, P0 ground_y와 중심 차이 최대 8.5 m, 5 m 넘는 것 9동
절차 빌라(30단계): 32단계부터 기본 off(TerrainGenerator.ProceduralVillas) → 장면·프리팹에 없음
주변 시가지 경로(30단계, 추정): 200 m 청크 4개(LODGroup), 재질 1개(창 격자 아틀라스). LOD0 창 무늬 삼각형 11340개, LOD1·2 단색 상자 564개. 청크 중심 300 m 밖 단색, 600 m 밖 그림자 off(시야각 60°, lodBias 2 기준 화면 비율 0.577·0.289)
경고: way/1416050582 띠 없음
도로 부속(추정): 연석 약 1061 m(높이 0.15 m), 중앙선 약 207 m(양방향·폭 5 m 이상 도로, OSM 차선 자료 없음), 횡단보도 2곳(OSM crossing 위치). 주차선 없음: 지상 주차 구획 좌표 미확보(environment.json parking located=false)
횡단보도: way/1416050565 × way/239719098 (1.9, 79.6), 줄 6개 (위치 OSM crossing, 줄 치수 추정)
횡단보도: way/1416050577 × way/1416050559 (-1.0, 45.2), 줄 4개 (위치 OSM crossing, 줄 치수 추정)
계단 난간(가정): 옥외 계단 22곳, 난간 44개 (공용 모듈, 치수 추정(임시))
경사로(28단계): 2곳(sv/1_side_ramp, sv/1_driveway), 난간 0개. 경사로는 관측 지형을 그대로 걷는 면으로 둠
거리뷰 매스 feature/motto_mass: 위치 P0(±3 m), 바닥 -0.1 ~ 위 7.9(지면 + 7.5 m, 추정), 흰 석재(관측: 사용자 제공 거리뷰 2). 대계단과 겹친 꼭짓점은 계단 옆면 밖으로 옮김
거리뷰 요소(28단계, 위치 P0 ±3~5 m·치수 추정): feature/heunghak_parking_entrance: 흥학관 벽 차량 개구부(폭 6 m·높이 2.3 m, 추정, 같은 자리 출입구 use=차량이라 보행 문 없음) + 간판 + 차단기 + 노란 턱; feature/memorial_stone: 받침 위 돌(높이 1.3 m, 추정); feature/back_gate_frame: 도로 way/239719824를 가로지르는 문틀(폭 10.0 m, 높이 5 m, 추정; 현수막 없음); feature/86gil_bollard_railing: U자 스테인리스 난간 12개(높이 0.8 m·간격 1.5 m 추정, 남색 판은 하나 걸러, 글자 생략); feature/nuri_sign_wall: 낮은 석판 벽(2.4×2.0 m, 추정; 다이아몬드 무늬는 생략)
계단 측벽(28단계): 난간벽 자료가 있는 계단 2곳에 측벽 6개(두께 0.35 m, 디딤 경사선 위 1.1 m, 추정). 거리뷰 난간벽 1개(지면 위 1 m, 추정), 흰 저층 매스 1개
테라스·브리지(28단계): 필로티 물린 선으로 잘린 모서리 바닥·천장 조각 2개(통로가 짧은 변을 지나 끝까지 열림, P0 099c097); 필로티 P0 099c097: 띠 2개(W면 회랑 녹색 유리 커튼월, 통로 짙은 회색 판 + 유리문 2곳·세로 루버 3 m(위치 추정)), 통로 천장 밝은 회색 타공판 + 원형 매입등(등 17개, 간격 추정), 바깥 포장 모서리 쐐기 채움 0곳; 필로티(P0 e8c5d78): 바닥 붉은 벽돌색 포장·짙은 천장·매입등 232 m², 바깥 변 밖 포장 최대 4.0 m(길 0.3 m 앞까지), 안쪽 벽 43 m(회랑 녹색 유리 커튼월·통로 짙은 회색 판, 입면 창·모듈은 필로티 높이에서 끊음), 둥근 기둥(지름 P0 값, 간격 7.5 m 추정, 유리 변 흰색·열린 변 은회색 금속), 보도 중심선 1 m 안이라 옮긴 기둥 0·뺀 기둥 0; 물린 층 기둥 25개(간격 약 7.5 m, 0.6 m 각, 추정), 테라스 포장 166 m², 난간 33개, 벤치 3·화분 6(추정), 안쪽 벽 유리 커튼월·유리문 2곳(겉모양, 관측: 참고 그림 5·항공 사진 7); 브리지 북쪽 끝을 호천관 벽 면까지 0.10 m 늘림; 브리지 단면(가정): 두 끝 높이차 2.00 m, 길이 18.7 m → 기울기 10.7% > 8.3%라 호천관 문 앞 단 2 m + 계단 12단(단 높이 0.167 m·디딤 0.3 m, 길이 3.6 m) + 남은 13.1 m 평탄(Y 12.65), 지붕은 수평(Y 15.35); 브리지 feature/glass_bridge: (44.2, 85.6) Y 10.65(호천관 4층, P0 추정; 유리문은 호천관 실내 4층 문) → (44.2, 66.9) Y 12.65(흥학관 테라스, P0 추정), 길이 18.7 m·폭 4.5 m, 벽 높이 2.7 m·멀리언 1.5 m(추정). 투명 유리 벽·지붕(처마 0.4 m)·실내 바닥, 테라스 쪽은 열린 개구부; 테라스 끝 계단(32단계, 규칙 b, 추정): (6.5, 53.6) 테라스 12.65 → 지면 12.00: 4단(단 0.162 m, 디딤 0.3 m, 폭 3.0 m)
도로 보도(28단계, P0 sidewalk_m): way/239719824 south 2 m × 35 m — 붉은 도색(#9A4A3E, 추정) + 가운데 노란 점자블록 줄(위치 추정)
보도 무늬·점자블록(28단계, 자리 관측·치수 추정): 무늬 자리 2곳(반경 14 m 안 보행 띠는 0.3 m 회색 블록 + 짙은 회색 7%·붉은 3%·노란 1.5%), 점자블록 줄 3개(paving/heunghak_nw_corner → 연석 (2.5, 65.4) 0.7 m; paving/motto_plaza 유리 출입구 → 연석 (10.4, 77.2) 4.6 m; paving/motto_plaza 대계단 아래 → 연석 (13.3, 88.1) 1.1 m), 차도 가장자리 붉은 띠(폭 0.25 m, 바랜 적갈색 #9A4A3E) 약 38 m, 연석 도색은 관측 자리 10 m 안
전신주(28단계, P0 e8c5d78): 8개(위치·밑동 높이 P0 추정, 높이 12 m·굵기 0.4~0.28 m 추정), 변압기 3개(P0 관측 기둥만), 가공선 6경간 194 m × 3가닥(처짐 2.5%, 추정), 충돌체 없음
길: 도로 13개, 보도 21개, 계단 24곳, 삼각형 48584 (폭·단 수는 추정(임시))
옥상 녹화·화분(28단계 항공 7, P0 green_roof): 관목 9·화단/화분 5. roof/motto_mass_planter: feature/motto_mass 지붕 Y 7.9 동쪽 가장자리 화단 띠 6.5 m(위치 관측 ±1.5 m, 화단 폭·관목 간격 추정); roof/bridge_north_green: 위치 미확보라 넣지 않음; roof/heunghak_ne_plants: 자료 선을 따라 화분 4개(2.5 m 간격·크기 추정, 녹화 지붕인지 데크 화분인지 미확인) (P0 5c9ee00: roof/heunghak_ne_plants는 지붕이 아니라 지면 계단식 화단 ground/18의 서쪽 부분)
위 단·계단식 화단(P0 5c9ee00·9d8cc4a): terrace/nuri_east pine_bed: 소나무(상록) 높이 6.8 m(DSM 관측)·수관 지름 4.9 m(추정), 위치 ±3 m, 화단 테두리 높이 미확보; ground/18 브리지 동쪽 계단식 화단: 관목 6개(관목은 관측, 자리 3 m 격자 + 흔들림 추정), 단 사이 낮은 옹벽·보도 배치는 자료 없어 그리지 않음
외부 환경: 나무 9그루, 숲 4곳(임의 배치 547그루), 옹벽·단차 7개 중 6개, 펜스 1개, 정문 섬 1개, 전신주 8개, 가로등 24개(위치 추정), 소품(추정) 벤치 12·휴지통 11·볼라드 2
B01_Heunghak: 삼각형 LOD0 3926 / LOD1 3014 / LOD2 12, 관측 입면을 적용한 벽 3개(색만 포함), 창 0개(벽에 들인 창 0개) → Assets/_Project/Buildings/B01_Heunghak/Prefabs/B01_Heunghak_Exterior.prefab
  B01_Heunghak 경고: B01_Heunghak#214 물린 층 Y 0.0~3.7: 블록 높이에 맞춰 0.3~3.7으로 자름
  B01_Heunghak B01_Heunghak#214 물린 층 Y 0.0~3.7: 물린 깊이 미확보 → 추정(임시) 0.60 m
  B01_Heunghak B01_Heunghak#214 물린 층 Y 12.7~16.8: 물린 깊이 미확보 → 추정(임시) 3.00 m
  B01_Heunghak 문: 출입구 0 (8.7, 59.0)는 차량 출입구(use: 차량 (지하주차장 출입)) → 보행 문 없음, 주차장 개구부는 StreetFeatures
  B01_Heunghak 출입구 1 (45.7, 67.9) 문 점 (45.6, 66.9, door_*): 문 앞 외부 계단(추정): 문 (45.6, 66.8) 1F 바닥 Y 8.50, 계단 아래 지면 Y 5.82 → 16단(단 0.167 m, 디딤 0.30 m, 벽에 수직), 참 1.5 m, 폭 2.4 m. 데이터의 오르는 높이(출입구 점 기준) 1.4 m, 근거: OSM 계단 way/1416050581이 N벽을 지나는 점(OSM 출입구 노드는 보정 외곽선 안쪽)
  B01_Heunghak 문: 출입구 1 (45.7, 67.9) 문 점 (45.6, 66.9, door_*) B01_Heunghak#214 변 3: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B01_Heunghak 문: 출입구 1 (45.7, 67.9) 문 점 (45.6, 66.9, door_*) → B01_Heunghak#214 변 3 1층 유리문 — 출입구 1 (45.7, 67.9) 문 점 (45.6, 66.9, door_*): 추정(문 종류 자료 없음 → 유리문)
  B01_Heunghak 캐노피: 출입구 1 (45.7, 67.9) 문 점 (45.6, 66.9, door_*) → B01_Heunghak#214 변 3 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B01_Heunghak 외벽 재질(P0 facade_materials 50474dd): N curtain_wall→metal_panel(관측), E curtain_wall→metal_panel(추정), S curtain_wall→metal_panel(추정), W curtain_wall→metal_panel(관측)
  B01_Heunghak 외관 디테일(추정): 파라펫 캡 1블록, 옥탑 문 0, 환기구 0, 실외기 9대, 물탱크 1, 걸레받이 약 0 m
  B01_Heunghak 간판 W: 글자 '서일대학교' / 'SEOIL UNIVERSITY'(관측 (로드뷰 확대에서 "서일대학교"로 읽힘. 건물 이름이 아니라 학교 이름)) / 자리: B01_Heunghak#214 변 0(17.6 m)(자료), 가로 t_center 0.35, 엠블럼이 벽 끝에 막혀 글자 줄을 +0.39 m 옮김, 세로 center_y 25.20(자료 관측 (로드뷰, 가로 ±0.1, 세로 ±0.5 m)) / 글자 높이 1.20 m(자료 1.2, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 7.5 m(자료 7.5), 자간 0.34 m, 영문 높이 0.48 m(한글의 0.4, 추정)·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "짙은 남색(거의 검정) 글자" → '짙은 남색' #1F2D4F(추정) / 이 변은 관측 벽 색이 없어 기본 벽 #F0F0EA과 견줌 / 엠블럼: "흰 원형 엠블럼 지름 약 2.5 m(추정), 글자 왼쪽(t 약 0.08)" → 지름 2.5 m, 가로 -7.45, 남색 테두리 #1F2D4F·흰 원판 #F1F1EE(색값·문양 없음은 추정)
  B01_Heunghak 창 안쪽 가짜 실내(추정): 유리 재질 1종, 방 높이 4.15 m(주 블록 B01_Heunghak#214 층고), 바닥 기준 8.50
B02_Hocheon: 삼각형 LOD0 15422 / LOD1 4152 / LOD2 108, 관측 입면을 적용한 벽 11개(색만 포함), 창 121개(벽에 들인 창 117개) → Assets/_Project/Buildings/B02_Hocheon/Prefabs/B02_Hocheon_Exterior.prefab
  B02_Hocheon B02_Hocheon/N/tower B02_Hocheon#286: 엇갈린 묶음이 서쪽 끝 여백에 닿아 그 아래층은 멈춤(추정)
  B02_Hocheon B02_Hocheon/N/tower B02_Hocheon#286: 엇갈린 묶음이 서쪽 끝 여백에 닿아 그 아래층은 멈춤(추정)
  B02_Hocheon 출입구 0 (24.6, 105.0): 문 앞 외부 계단(추정): 문 (23.0, 105.8)  바닥 Y 0.00, 계단 아래 지면 Y -0.15 → 1단(단 0.152 m, 디딤 0.30 m, 벽에 수직), 참 1.5 m, 폭 2.4 m
  B02_Hocheon 문: 출입구 0 (24.6, 105.0) → B02_Hocheon#290 변 3 1층 유리문 — 출입구 0 (24.6, 105.0): "유리" (출입구 메모)
  B02_Hocheon 캐노피: 출입구 0 (24.6, 105.0) → B02_Hocheon#290 변 3 문 위 (폭 2.76 m, 깊이 1.50 m, 데이터)
  B02_Hocheon 외벽 재질(P0 facade_materials 50474dd): N metal_panel→metal_panel(관측), E metal_panel→metal_panel(추정), S metal_panel→metal_panel(관측), W metal_panel→metal_panel(관측)
  B02_Hocheon 외관 디테일(추정): 파라펫 캡 5블록, 옥탑 문 1, 환기구 1, 실외기 9대, 물탱크 1, 걸레받이 약 142 m
  B02_Hocheon 간판 S: 글자 '호천관'(관측 (로드뷰 확대에서 세 글자, 흐리지만 "호천관" 모양. 공식 사진도 3글자)) / 자리: B02_Hocheon#286 변 0(25.0 m)(자료), 가로 t_center 0.15, 세로 center_y 38.50 → 창 띠 사이 벽(Y 38.70~40.30)에 맞춰 글자 높이 1.30 m, 가운데 +1.00 m 옮김(자료 관측 (로드뷰: 모서리 바로 오른쪽, 가로 ±0.1, 세로 ±0.7 m)) / 글자 높이 1.30 m(자료 1.5, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 4.3 m(자료 5), 자간 0.09 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "밝은 금색·베이지 글자" → '금색' #C9B27C(추정) → 벽 #B8BBBE과 대비 1.1:1 < 4.5:1이라 #1B1E23(추정, 대비 8.7:1)
  B02_Hocheon B02_Hocheon#279: 보류(hold) → 매스 생성 안 함. 호천관 E면 남쪽 끝의 낮은 돌출물(항공사진). 용도 미확인. 남쪽 연결 다리는 다른 구조물(environment.json)
  B02_Hocheon B02_Hocheon#284: 보류(hold) → 매스 생성 안 함. 지붕 둘레를 따라 이어진 태양광 패널 골조(항공사진). 속이 찬 매스가 아님. 만들 때는 Y 44.7의 골조로 따로 모델링할 대상
  B02_Hocheon B02_Hocheon#284b: 보류(hold) → 매스 생성 안 함. 지붕 둘레를 따라 이어진 태양광 패널 골조(항공사진). 속이 찬 매스가 아님. 만들 때는 Y 44.7의 골조로 따로 모델링할 대상
  B02_Hocheon 창 안쪽 가짜 실내(추정): 유리 재질 2종, 방 높이 3.55 m(주 블록 B02_Hocheon#286 층고), 바닥 기준 0.00
B03_Sejong: 삼각형 LOD0 15120 / LOD1 4630 / LOD2 76, 관측 입면을 적용한 벽 4개(색만 포함), 창 171개(벽에 들인 창 171개) → Assets/_Project/Buildings/B03_Sejong/Prefabs/B03_Sejong_Exterior.prefab
  B03_Sejong 문: 출입구 0 (58.7, 31.1) B03_Sejong#174 변 9: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B03_Sejong 문: 출입구 0 (58.7, 31.1) → B03_Sejong#174 변 9 1층 유리문 — 출입구 0 (58.7, 31.1): 추정(문 종류 자료 없음 → 유리문)
  B03_Sejong 캐노피: 출입구 0 (58.7, 31.1) → B03_Sejong#174 변 9 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B03_Sejong 외벽 재질(P0 facade_materials 50474dd): N painted_concrete→painted_concrete(추정), E painted_concrete→painted_concrete(추정), S painted_concrete→painted_concrete(관측), W painted_concrete→painted_concrete(관측)
  B03_Sejong 외관 디테일(추정): 파라펫 캡 1블록, 옥탑 문 2, 환기구 2, 실외기 6대, 물탱크 1, 걸레받이 약 109 m
  B03_Sejong 간판 W: 글자 '세종관'(추정 (글자 수가 건물 이름 글자 수와 같고 자리가 건물 이름 간판 자리라 건물 이름으로 봄. 글자 모양은 판독 못 함)) / 자리: B03_Sejong#174 변 9(28.6 m)(자료), 가로 t_center 0.85, 세로 center_y 40.10, 가운데 +0.55 m 옮김(자료 추정 (사진 비율로 본 값, 원근 보정 없음. 가로 ±0.15, 세로 ±0.5 m)) / 글자 높이 1.00 m(자료 1, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 3.4 m(자료 3.4), 자간 0.15 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "어두운 회청색 글자" → '어두운 회청색' #36475C(추정)
  B03_Sejong 창 안쪽 가짜 실내(추정): 유리 재질 1종, 방 높이 3.21 m(주 블록 B03_Sejong#174 층고), 바닥 기준 11.50
B04_Seoil: 삼각형 LOD0 8848 / LOD1 1922 / LOD2 326, 관측 입면을 적용한 벽 10개(색만 포함), 창 54개(벽에 들인 창 54개) → Assets/_Project/Buildings/B04_Seoil/Prefabs/B04_Seoil_Exterior.prefab
  B04_Seoil B04_Seoil#79: 블록 바닥 Y 14.0보다 지면이 0.9 m 낮음 → 기초 스커트
  B04_Seoil B04_Seoil#ring: 고리 안쪽 반지름 미확보 → 추정(임시) 두께 0.50 m
  B04_Seoil 문: 출입구 0 (14.4, -38.7) B04_Seoil#79 변 0: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B04_Seoil 문: 출입구 0 (14.4, -38.7) → B04_Seoil#79 변 0 1층 유리문 — 출입구 0 (14.4, -38.7): 추정(문 종류 자료 없음 → 유리문)
  B04_Seoil 캐노피: 출입구 0 (14.4, -38.7) → B04_Seoil#79 변 0 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B04_Seoil 외벽 재질(P0 facade_materials 50474dd): N stone→stone(관측), E stone→stone(추정), S stone→stone(추정), W stone→stone(추정)
  B04_Seoil 외관 디테일(추정): 파라펫 캡 1블록, 옥탑 문 2, 환기구 2, 실외기 12대, 물탱크 1, 걸레받이 약 139 m
  B04_Seoil 간판 N: 글자 '서일관'(추정 (글자 수가 건물 이름 글자 수와 같고 자리가 건물 이름 간판 자리라 건물 이름으로 봄. 글자 모양은 판독 못 함)) / 자리: B04_Seoil#79 변 0(33.0 m)(자료), 가로 t_center 0.85, 세로 center_y 32.80(자료 추정 (사진 비율로 본 값, 원근 보정 없음. 가로 ±0.15, 세로 ±0.5 m)) / 글자 높이 0.90 m(자료 0.9, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 3.0 m(자료 3), 자간 0.11 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "어두운 회색 글자" → '어두운 회색' #3E4146(추정)
  B04_Seoil B04_Seoil#porch: 보류(hold) → 매스 생성 안 함. 기둥으로 받친 열린 포치(공식 사진). 속이 찬 매스로 압출하면 현관이 막힘. 기둥과 지붕으로 따로 모델링할 대상
  B04_Seoil 창 안쪽 가짜 실내(추정): 유리 재질 1종, 방 높이 3.12 m(주 블록 B04_Seoil#79 층고), 바닥 기준 14.00
B05_Jideok: 삼각형 LOD0 15284 / LOD1 4598 / LOD2 96, 관측 입면을 적용한 벽 14개(색만 포함), 창 162개(벽에 들인 창 155개) → Assets/_Project/Buildings/B05_Jideok/Prefabs/B05_Jideok_Exterior.prefab
  B05_Jideok B05_Jideok/W/placeholder B05_Jideok#90: 4칸 창이 벽 길이 3.2 m에 들어가지 않아 가로 띠창으로 단순화
  B05_Jideok B05_Jideok/W/placeholder B05_Jideok#136: 4칸 창이 벽 길이 1.3 m에 들어가지 않아 가로 띠창으로 단순화
  B05_Jideok 출입구 0 (-27.0, -22.5) 문 점 (-20.9, -31.3, door_*): 문 앞 외부 경사로(31단계, 추정): 문 (-20.9, -31.3) 1F 바닥 Y 14.70, 경사로 아래 지면 Y 13.03 → 높이 1.68 m를 기울기 10 %로 16.8 m(참에서 벽을 따라, 양쪽 중 지면에 먼저 닿는 쪽), 참 2.4 m, 폭 2.4 m, 양옆 난간. 경사로인 것은 자료 문장("경사로"), 기울기·길이·방향은 추정. 근거: 항공사진(2026-12-08): N벽을 따라 약 22 m 길이의 회색 띠(난간 있는 경사로·캐노피로 보임), 공식 사진 N면: 3개 구간 폭 캐노피 아래 유리문. 문은 띠의 가운데로 놓음. 벽 앞 지면은 Y 12.3~12.5라 벽 바로 앞에서는 오르는 높이가 약 1.5~1.7 m
  B05_Jideok 문: 출입구 0 (-27.0, -22.5) 문 점 (-20.9, -31.3, door_*) → B05_Jideok#90 변 8 1층 유리문 — 출입구 0 (-27.0, -22.5) 문 점 (-20.9, -31.3, door_*): "유리" (문 위치 근거(door_basis))
  B05_Jideok 캐노피: 출입구 0 (-27.0, -22.5) 문 점 (-20.9, -31.3, door_*) → B05_Jideok#90 변 8 문 위 (폭 2.76 m, 깊이 1.50 m, 데이터)
  B05_Jideok 문: 출입구 1 (-33.2, -79.2) 문 점 (-34.9, -75.6, door_*) B05_Jideok#75 변 3: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B05_Jideok 문: 출입구 1 (-33.2, -79.2) 문 점 (-34.9, -75.6, door_*) → B05_Jideok#75 변 3 1층 유리문 — 출입구 1 (-33.2, -79.2) 문 점 (-34.9, -75.6, door_*): 추정(문 종류 자료 없음 → 유리문)
  B05_Jideok 캐노피: 출입구 1 (-33.2, -79.2) 문 점 (-34.9, -75.6, door_*) → B05_Jideok#75 변 3 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B05_Jideok 외벽 재질(P0 facade_materials 50474dd): N painted_concrete→painted_concrete(관측), E painted_concrete→painted_concrete(관측), S painted_concrete→painted_concrete(추정), W painted_concrete→painted_concrete(추정)
  B05_Jideok 외관 디테일(추정): 파라펫 캡 3블록, 옥탑 문 2, 환기구 2, 실외기 6대, 물탱크 1, 걸레받이 약 140 m
  B05_Jideok 간판 N: 글자 '지덕관'(추정 (글자 수가 건물 이름 글자 수와 같고 자리가 건물 이름 간판 자리라 건물 이름으로 봄. 글자 모양은 판독 못 함)) / 자리: B05_Jideok#90 변 8(17.3 m)(자료), 가로 t_center 0.85, 세로 center_y 35.70, 가운데 +0.15 m 옮김(자료 추정 (2026-12-15 공식 사진 5배 확대: 마지막 기둥 칸 위 띠, 가로 ±0.1, 세로 ±0.4 m)) / 글자 높이 0.80 m(자료 0.8, 추정 (층 띠 간격 3.0 m와 비교해 글자 높이 약 0.25층, ±30%)), 폭 2.6 m(자료 2.6), 자간 0.06 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "어두운 남색 글자" → '어두운 남색' #1F2D4F(추정)
  B05_Jideok 창 안쪽 가짜 실내(추정): 유리 재질 2종, 방 높이 3.00 m(주 블록 B05_Jideok#90 층고), 바닥 기준 14.70
B06_Nuri: 삼각형 LOD0 7056 / LOD1 3190 / LOD2 156, 관측 입면을 적용한 벽 11개(색만 포함), 창 22개(벽에 들인 창 22개) → Assets/_Project/Buildings/B06_Nuri/Prefabs/B06_Nuri_Exterior.prefab
  B06_Nuri B06_Nuri#77 물린 층 Y 10.9~16.1 변 '10': 자료에 통로 입구로 적혀 물리지 않음(통로 띠가 이 변까지 열림)
  B06_Nuri B06_Nuri#77 물린 층 Y 9.5~16.1: 변 11 물린 깊이 6.5 m가 이웃 짧은 변보다 깊어 물린 선으로 외곽선을 자름(열린 바닥 220 m², 그중 모서리 쪽 19 m²)
  B06_Nuri B06_Nuri#77 물린 층 Y 10.9~16.1: 변 11 물린 깊이 6.5 m가 이웃 짧은 변보다 깊어 물린 선으로 외곽선을 자름(열린 바닥 220 m², 그중 모서리 쪽 19 m²)
  B06_Nuri 외벽 재질(P0 facade_materials 50474dd): N exposed_concrete→concrete(관측), E exposed_concrete→concrete(추정), S stone→stone(관측), W curtain_wall→metal_panel(관측)
  B06_Nuri 외관 디테일(추정): 파라펫 캡 4블록, 옥탑 문 1, 환기구 1, 실외기 6대, 물탱크 1, 걸레받이 약 109 m
  B06_Nuri 간판 S: 글자 '누리관'(관측 (사용자 제공 거리뷰 4에서 "누리관"으로 읽힘)) / 자리: B06_Nuri#77 변 8(12.0 m)(자료 변 없음 → S쪽 가장 긴 변), 가로 t_center 0.5, 세로 center_y 32.20(자료 관측 (거리뷰 4, 탑 면 기준 가로 ±0.15. 탑이 #77의 어느 변인지는 모델 외곽선 오차로 확정 못 해 edge = -1, ±5 m)) / 글자 높이 1.20 m(자료 1.2, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 3.8 m(자료 3.8), 자간 0.04 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "밝은 회색·흰 글자" → '흰' #F1F1EE(추정) / 이 변은 관측 벽 색이 없어 기본 벽 #F0F0EA과 견줌 → 벽 #F0F0EA과 대비 1.0:1 < 4.5:1이라 #1B1E23(추정, 대비 14.6:1)
  B06_Nuri 창 안쪽 가짜 실내(추정): 유리 재질 2종, 방 높이 3.30 m(주 블록 B06_Nuri#77 층고), 바닥 기준 9.50
B07_Library: 삼각형 LOD0 24980 / LOD1 5602 / LOD2 196, 관측 입면을 적용한 벽 10개(색만 포함), 창 492개(벽에 들인 창 108개) → Assets/_Project/Buildings/B07_Library/Prefabs/B07_Library_Exterior.prefab
  B07_Library 문: 출입구 0 (0.2, -79.0) 문 점 (0.2, -79.0, door_*) → B07_Library#cylinder 변 8 1층 유리문 — 출입구 0 (0.2, -79.0) 문 점 (0.2, -79.0, door_*): "유리" (문 위치 근거(door_basis))
  B07_Library 캐노피: 출입구 0 (0.2, -79.0) 문 점 (0.2, -79.0, door_*) → B07_Library#cylinder 변 8 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B07_Library 외벽 재질(P0 facade_materials 50474dd): N painted_concrete→painted_concrete(관측), E painted_concrete→painted_concrete(추정), S painted_concrete→painted_concrete(추정), W painted_concrete→painted_concrete(추정)
  B07_Library 외관 디테일(추정): 파라펫 캡 2블록, 옥탑 문 2, 환기구 2, 실외기 6대, 물탱크 1, 걸레받이 약 133 m
  B07_Library 간판 N: 글자 '도서관'(추정 (글자 수가 건물 이름 글자 수와 같고 자리가 건물 이름 간판 자리라 건물 이름으로 봄. 글자 모양은 판독 못 함)) / 자리: 원통 N쪽 원호(반지름 5.4 m), 가로 원호 가운데, 세로 center_y 59.90, 가운데 +0.55 m 옮김(자료 추정 (원통이라 edge 대신 방위 약 0도(북)를 가운데로, ±20도)) / 글자 높이 1.00 m(자료 1, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 3.4 m(자료 3.4), 자간 0.15 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "흰 글자" → '흰' #F1F1EE(추정) → 벽 #6E7C8A과 대비 3.8:1 < 4.5:1이라 #F4F4F1(추정, 대비 3.9:1)
  B07_Library B07_Library#53: 보류(hold) → 매스 생성 안 함. 원통을 가로지르는 폭 약 3 m, 주 지붕보다 12.3 m 높은 띠. 공식 사진과 항공사진에 모두 보이지 않아 모형 오류일 수 있음(정체 미확인, 삭제하지 않고 보류)
  B07_Library 창 안쪽 가짜 실내(추정): 유리 재질 1종, 방 높이 3.65 m(주 블록 B07_Library#31 층고), 바닥 기준 16.40
B08_Baeyang: 삼각형 LOD0 21512 / LOD1 6948 / LOD2 988, 관측 입면을 적용한 벽 28개(색만 포함), 창 138개(벽에 들인 창 130개) → Assets/_Project/Buildings/B08_Baeyang/Prefabs/B08_Baeyang_Exterior.prefab
  B08_Baeyang 문: 출입구 0 (-39.5, -102.5) 문 점 (-41.8, -108.3, door_*) B08_Baeyang#4 변 0: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B08_Baeyang 문: 출입구 0 (-39.5, -102.5) 문 점 (-41.8, -108.3, door_*) → B08_Baeyang#4 변 0 1층 유리문 — 출입구 0 (-39.5, -102.5) 문 점 (-41.8, -108.3, door_*): 추정(문 종류 자료 없음 → 유리문)
  B08_Baeyang 캐노피: 출입구 0 (-39.5, -102.5) 문 점 (-41.8, -108.3, door_*) → B08_Baeyang#4 변 0 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B08_Baeyang 문: 출입구 1 (-62.5, -77.8) 문 점 (-64.0, -81.5, door_*) → B08_Baeyang#26 변 6 B3층 유리문 — 출입구 1 (-62.5, -77.8) 문 점 (-64.0, -81.5, door_*): "유리" (출입구 메모)
  B08_Baeyang 캐노피: 출입구 1 (-62.5, -77.8) 문 점 (-64.0, -81.5, door_*) → B08_Baeyang#26 변 6 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B08_Baeyang 문: 출입구 2 (-42.5, -108.0) B08_Baeyang#4 변 0: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B08_Baeyang 문: 출입구 2 (-42.5, -108.0) → B08_Baeyang#4 변 0 1층 유리문 — 출입구 2 (-42.5, -108.0): 추정(문 종류 자료 없음 → 유리문)
  B08_Baeyang 캐노피: 출입구 2 (-42.5, -108.0) → B08_Baeyang#4 변 0 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B08_Baeyang 외벽 재질(P0 facade_materials 50474dd): N stone→stone(관측), E stone→stone(추정), S stone→stone(추정), W stone→stone(관측)
  B08_Baeyang 외관 디테일(추정): 파라펫 캡 10블록, 옥탑 문 1, 환기구 1, 실외기 9대, 물탱크 1, 걸레받이 약 218 m
  B08_Baeyang 간판 W: 글자 '배양관'(관측 (사용자 제공 거리뷰 4에서 "배양관"으로 읽힘)) / 자리: B08_Baeyang#26 변 6(35.6 m)(자료), 가로 t_center 0.2, 세로 center_y 33.50, 가운데 +0.15 m 옮김(자료 관측 (거리뷰 4, 가로 ±0.15. 블록이 #26인지 #15인지는 이 구역 외곽선 오차(5~9 m)로 추정)) / 글자 높이 1.00 m(자료 1, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 3.6 m(자료 3.6), 자간 0.25 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "짙은 회색 글자" → '짙은 회색' #3E4146(추정) / 이 변은 관측 벽 색이 없어 기본 벽 #F0F0EA과 견줌
  B08_Baeyang 간판 N: 글자 '배양관'(추정 (글자 수가 건물 이름 글자 수와 같고 자리가 건물 이름 간판 자리라 건물 이름으로 봄. 글자 모양은 판독 못 함)) / 자리: B08_Baeyang#1 변 10(17.7 m)(자료 변 없음 → N쪽 가장 긴 변), 가로 t_center 0.5, 세로 center_y 41.40, 가운데 +0.10 m 옮김(자료 추정 (어느 변인지 확정 못 함, edge = -1)) / 글자 높이 0.90 m(자료 0.9, 추정 (층 높이·창 띠와 비교한 눈대중, ±40%)), 폭 3.0 m(자료 3), 자간 0.11 m·두께 0.06 m·벽에서 0.08 m는 추정 / 색 "어두운 회색 글자" → '어두운 회색' #3E4146(추정) / 이 변은 관측 벽 색이 없어 기본 벽 #F0F0EA과 견줌
  B08_Baeyang B08_Baeyang#33: 포르티코 → 지붕판 Y 25.8~27.6 + 기둥 10개 (간격 3 m·지름 0.6 m·지붕판 두께 0.6 m는 추정(임시))
  B08_Baeyang 창 안쪽 가짜 실내(추정): 유리 재질 2종, 방 높이 3.67 m(주 블록 B08_Baeyang#1 층고), 바닥 기준 19.30
B09_Club: 삼각형 LOD0 2766 / LOD1 308 / LOD2 12, 관측 입면을 적용한 벽 4개(색만 포함), 창 10개(벽에 들인 창 8개) → Assets/_Project/Buildings/B09_Club/Prefabs/B09_Club_Exterior.prefab
  B09_Club 문: 출입구 0 (-19.4, 17.1) 문 점 (-18.4, 16.7, door_*) B09_Club#162 변 3: 문 종류 자료 없음(메모·구역 문장에 유리/철문 없음) → 유리문(추정)
  B09_Club 문: 출입구 0 (-19.4, 17.1) 문 점 (-18.4, 16.7, door_*) → B09_Club#162 변 3 B1층 유리문 — 출입구 0 (-19.4, 17.1) 문 점 (-18.4, 16.7, door_*): 추정(문 종류 자료 없음 → 유리문)
  B09_Club 캐노피: 출입구 0 (-19.4, 17.1) 문 점 (-18.4, 16.7, door_*) → B09_Club#162 변 3 문 위 (폭 2.76 m, 깊이 1.50 m, 추정)
  B09_Club 외벽 재질(P0 facade_materials 50474dd): N metal_panel→metal_panel(추정), E metal_panel→metal_panel(추정), S metal_panel→metal_panel(관측), W metal_panel→metal_panel(관측)
  B09_Club 외관 디테일(추정): 파라펫 캡 1블록, 옥탑 문 0, 환기구 0, 실외기 6대, 물탱크 1, 걸레받이 약 96 m
  B09_Club 창 안쪽 가짜 실내(추정): 유리 재질 2종, 방 높이 3.90 m(주 블록 B09_Club#162 층고), 바닥 기준 8.00
B10_MainGate: 삼각형 LOD0 0 / LOD1 0 / LOD2 0, 관측 입면을 적용한 벽 0개(색만 포함), 창 0개(벽에 들인 창 0개) → Assets/_Project/Buildings/B10_MainGate/Prefabs/B10_MainGate_Exterior.prefab
  B10_MainGate 매스 없음 (마커만)
B11_Kindergarten: 삼각형 LOD0 5984 / LOD1 1426 / LOD2 24, 관측 입면을 적용한 벽 7개(색만 포함), 창 52개(벽에 들인 창 52개) → Assets/_Project/Buildings/B11_Kindergarten/Prefabs/B11_Kindergarten_Exterior.prefab
  B11_Kindergarten B11_Kindergarten#227: 블록 바닥 Y -0.5보다 지면이 0.6 m 낮음 → 기초 스커트
  B11_Kindergarten 외벽 재질(P0 facade_materials 50474dd): N stone→stone(관측), E stone→stone(추정), S stone→stone(추정), W stone→stone(추정)
  B11_Kindergarten 외관 디테일(추정): 파라펫 캡 1블록, 옥탑 문 0, 환기구 0, 실외기 3대, 물탱크 0, 걸레받이 약 92 m
  B11_Kindergarten 창 안쪽 가짜 실내(추정): 유리 재질 1종, 방 높이 3.25 m(주 블록 B11_Kindergarten#227 층고), 바닥 기준 -0.50
입면 공용 모듈: 공용 메시 140개(삼각형 13860), 인스턴스 canopy 12, curtain 43, door_glass 12, railing 83, window 1222
28단계 규칙 b(출입구 문턱 0.1 m 넘으면 문 앞 계단, 추정): 문 11곳, 계단 3곳, 자료 계단 우선 0곳, 지면이 문보다 높음 0곳 | B01_Heunghak#1 문 Y 8.50·앞 지면 7.10(차 +1.40) → 16단; B02_Hocheon#0 문 Y 0.00·앞 지면 -0.11(차 +0.11) → 1단; B03_Sejong#0 문 Y 11.50·앞 지면 11.44(차 +0.06) → 계단 없음(0.1 m 이하); B04_Seoil#0 문 Y 14.00·앞 지면 14.01(차 -0.01) → 계단 없음(0.1 m 이하); B05_Jideok#0 문 Y 14.70·앞 지면 11.46(차 +3.24) → 1단; B05_Jideok#1 문 Y 14.70·앞 지면 14.64(차 +0.06) → 계단 없음(0.1 m 이하); B07_Library#0 문 Y 16.40·앞 지면 16.43(차 -0.03) → 계단 없음(0.1 m 이하); B08_Baeyang#0 문 Y 19.30·앞 지면 19.35(차 -0.05) → 계단 없음(0.1 m 이하); B08_Baeyang#1 문 Y 10.30·앞 지면 10.32(차 -0.02) → 계단 없음(0.1 m 이하); B08_Baeyang#2 문 Y 19.30·앞 지면 19.32(차 -0.02) → 계단 없음(0.1 m 이하); B09_Club#0 문 Y 4.10·앞 지면 4.16(차 -0.06) → 계단 없음(0.1 m 이하)
내부 B01_Heunghak: 6개 층, 계단실 1개, 부속 블록 0개(막힌 창 0개), 표지 10개, 막힌 창 0개
  내부 B01_Heunghak 창 깊이 검사: 외관 모듈 창 11개, 실내 유리 면과 맞음 11개, 어긋남 0개
  내부 B01_Heunghak 가구(추정, 방 종류: 데이터 room_type 10실, 이름 규칙 0실): 사무실 5, 빈 방 4, 휴게 1, 카페·식당 1 / 가구 19점, 삼각형 5260, 방 조명 5개, 자리 없어 뺀 가구 2점 / 방 크기 못 잼: 복도 벽 밖 6 (그중 종류 있는 방: 사무실 3, 카페·식당 1)
  복도 소품(27단계, 추정): 6개 층, 소화기함 8, 비상구 유도등 6, 게시판 0, 방 이름판 10(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B01_Heunghak **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u 6.2~12.0)
  내부 B01_Heunghak 출입구 (15.0, 77.0)는 주 블록 B01_Heunghak#214에서 7.3 m 떨어져 있고, 주 블록까지 곧은 길이 한 블록 안으로 이어지지 않아 쓰지 않음 (블록 밖을 지남). 실내가 있는 블록 벽까지 가장 가까운 거리 7.3 m로 2.5 m 넘음 → 문 위치 미확보
  내부 B01_Heunghak 출입구 (45.6, 66.9) → 1층 (지면과 가장 가까운 층) — **문 위치는 door_***: 출입구 점 (45.7, 67.9)에서 벽 위 문 (45.6, 66.9) 1F Y 8.50 (추정 (±2 m))
  내부 B01_Heunghak +v쪽 실 폭(m, u 0.2~6.2, 같은 폭 1칸 → 창 피해 옮긴 뒤): 6.0
  내부 B01_Heunghak −v쪽 실 폭(m, u 0.2~6.2, 같은 폭 1칸 → 창 피해 옮긴 뒤): 6.0
  내부 B01_Heunghak B2층 시설 "택배보관함"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak B2층 시설 "주차장"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "진입마당"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "서일스퀘어"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "담소마당"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "스터디룸"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "주차장"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "서일라운지(IT 라운지)"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 1층 시설 "서일스퀘어"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 2층(바닥 12.65)은 옥외 테라스 층(Y 12.65~16.80) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)
  내부 B01_Heunghak 2층 시설 "CAFÉ ING"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 2층 시설 "ATM"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 3층 시설 "사무처(총무팀)"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 3층 시설 "교무처"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 3층 시설 "회의실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 4층 시설 "회의실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 4층 시설 "처장실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 4층 시설 "탕비실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B01_Heunghak 보행 경로: (46.3, 74.6) Y 5.50에서 문 앞 외부 계단(추정) 아래 (46.1, 73.1) Y 5.82로, 16단을 올라 문으로
  내부 B01_Heunghak 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 3개 점으로 돌아감(격자 길찾기)
내부 B02_Hocheon: 12개 층, 계단실 1개, 부속 블록 4개(막힌 창 0개), 표지 30개, 막힌 창 0개
  내부 B02_Hocheon 창 깊이 검사: 외관 모듈 창 136개, 실내 유리 면과 맞음 136개, 어긋남 0개
  내부 B02_Hocheon 가구(추정, 방 종류: 데이터 room_type 30실, 이름 규칙 0실): 사무실 14, 빈 방 7, 강의실 7, 휴게 4, 메이커실 1 / 가구 427점, 삼각형 60810, 방 조명 55개, 자리 없어 뺀 가구 41점
  복도 소품(27단계, 추정): 12개 층, 소화기함 24, 비상구 유도등 12, 게시판 11, 방 이름판 30(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B02_Hocheon [B02_Hocheon#283] 홀 하나(가정) — 좁음(폭 7.4 m, 길이 34.9 m)
  내부 B02_Hocheon [B02_Hocheon#283] B02_Hocheon#283 ↔ B02_Hocheon#324 맞닿은 벽 8.4 m, 가운데 (52.6, 118.6)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.00), 4(10.50), 5(14.00), 6(17.50), 7(21.00), 8(24.50), 9(28.00)
  내부 B02_Hocheon [B02_Hocheon#311] 홀 하나(가정) — 좁음(폭 2.2 m, 길이 19.9 m)
  내부 B02_Hocheon [B02_Hocheon#311] B02_Hocheon#311 ↔ B02_Hocheon#290 맞닿은 벽 2.9 m, 가운데 (27.4, 112.5)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.70), 3(7.40)
  내부 B02_Hocheon [B02_Hocheon#290] 홀 하나(가정) — 좁음(폭 2.6 m, 길이 19.0 m)
  내부 B02_Hocheon [B02_Hocheon#324] 홀 하나(가정) — 좁음(폭 5.6 m, 길이 9.3 m)
  내부 B02_Hocheon B02_Hocheon#286 ↔ B02_Hocheon#283 맞닿은 벽 33.6 m, 가운데 (46.6, 102.0)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.55), 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
  내부 B02_Hocheon B02_Hocheon#286 ↔ B02_Hocheon#311 맞닿은 벽 16.0 m, 가운데 (32.1, 119.7)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.55), 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
  내부 B02_Hocheon B02_Hocheon#286 ↔ B02_Hocheon#290 맞닿은 벽 18.6 m, 가운데 (25.4, 103.6)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
  내부 B02_Hocheon B02_Hocheon#286 ↔ B02_Hocheon#324 맞닿은 벽 6.1 m, 가운데 (48.1, 121.7)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.11), 4(10.66), 5(14.22), 6(17.77), 7(21.33), 8(24.88), 9(28.44), 10(31.99), 11(35.55)
  내부 B02_Hocheon B02_Hocheon#283 ↔ B02_Hocheon#324 맞닿은 벽 8.4 m, 가운데 (52.6, 118.6)에 **연결 개구부(가정)**: 연 층 B1, 1, 2 / 층 높이가 달라 막은 층 3(7.00), 4(10.50), 5(14.00), 6(17.50), 7(21.00), 8(24.50), 9(28.00)
  내부 B02_Hocheon B02_Hocheon#311 ↔ B02_Hocheon#290 맞닿은 벽 2.9 m, 가운데 (27.4, 112.5)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(3.70), 3(7.40)
  내부 B02_Hocheon 출입구 점 (24.6, 105.0)이 부속 블록 B02_Hocheon#290 외곽선 안에 있음 → 그 블록의 맞닿지 않은 바깥 벽 가장 가까운 곳 (23.0, 105.8)을 문으로 봄(가정)
  내부 B02_Hocheon **부속 블록을 거쳐 진입(가정)**: 출입구 (24.6, 105.0) → B02_Hocheon#290 → B02_Hocheon#286 (1층 높이 0.00, 지나는 부속 블록의 이 층은 홀)
  내부 B02_Hocheon 출입구 (24.6, 105.0) → 1층 (지면과 가장 가까운 층)
  내부 B02_Hocheon **브리지 문(28단계, 가정)**: B02_Hocheon#286 4층(바닥 10.66, 브리지 10.65) 벽 (43.5, 85.9)에 폭 1.8 m 두 짝 문, 문 안쪽 실 자리(폭 6 m)는 비워 복도와 이음
  내부 B02_Hocheon +v쪽 실 폭(m, u 89.9~104.8, 같은 폭 2칸 → 창 피해 옮긴 뒤): 7.5 7.5
  내부 B02_Hocheon −v쪽 실 경계 u 97.3: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B02_Hocheon −v쪽 실 폭(m, u 89.9~104.8, 같은 폭 2칸 → 창 피해 옮긴 뒤): 14.9
  내부 B02_Hocheon 1층 시설 "학생지원서비스센터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 1층 시설 "학생지원서비스센터(DO 드림)"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 1층 시설 "학생지원서비스센터(UP 드림)"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 2층 시설 "가치공유본부"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 2층 시설 "인권센터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 2층 시설 "예비군대대본부"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 2층 시설 "인권센터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 2층 시설 "보건실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 3층 시설 "일학습병행공동훈련센터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 4층 시설 "컴퓨터전자공학과(학과사무실)"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 4층 시설 "강사연구실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 4층 시설 "학생상담센터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 11층 시설 "혁신지원사업단"은 남는 실이 없어 표지를 붙이지 못함
  내부 B02_Hocheon 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 2개 점으로 돌아감(격자 길찾기)
내부 B03_Sejong: 10개 층, 계단실 2개, 부속 블록 0개(막힌 창 0개), 표지 18개, 막힌 창 0개
  내부 B03_Sejong 창 깊이 검사: 외관 모듈 창 171개, 실내 유리 면과 맞음 171개, 어긋남 0개
  내부 B03_Sejong 가구(추정, 방 종류: 데이터 room_type 18실, 이름 규칙 0실): 빈 방 60, 실습실 7, 사무실 3, 강의실 3, 헬스장 2, 창고 1, 조리실 1, 간호실습실 1 / 가구 169점, 삼각형 15550, 방 조명 88개, 자리 없어 뺀 가구 26점
  복도 소품(27단계, 추정): 10개 층, 소화기함 20, 비상구 유도등 20, 게시판 20, 방 이름판 18(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B03_Sejong 출입구 (58.7, 31.1) → 1층 (지면과 가장 가까운 층)
  내부 B03_Sejong +v쪽 실 경계 u 36.0 → 36.6 (창을 피해 옮김)
  내부 B03_Sejong +v쪽 실 경계 u 42.5 → 43.6 (창을 피해 옮김)
  내부 B03_Sejong +v쪽 실 폭(m, u 23.1~49.0, 같은 폭 4칸 → 창 피해 옮긴 뒤): 6.5 7.0 7.0 5.4
  내부 B03_Sejong −v쪽 실 경계 u 29.6 → 28.6 (창을 피해 옮김)
  내부 B03_Sejong −v쪽 실 폭(m, u 23.1~49.0, 같은 폭 4칸 → 창 피해 옮긴 뒤): 5.5 7.4 6.5 6.5
내부 B04_Seoil: 6개 층, 계단실 1개, 부속 블록 0개(막힌 창 0개), 표지 12개, 막힌 창 0개
  내부 B04_Seoil 창 깊이 검사: 외관 모듈 창 54개, 실내 유리 면과 맞음 54개, 어긋남 0개
  내부 B04_Seoil 가구(추정, 방 종류: 데이터 room_type 12실, 이름 규칙 0실): 빈 방 23, 사무실 6, 실습실 2, 디자인실 2, 화학실험실 1, 제도실 1 / 가구 278점, 삼각형 47260, 방 조명 29개, 자리 없어 뺀 가구 6점 / 방 크기 못 잼: 복도 벽 밖 12 (그중 종류 있는 방: 사무실 1)
  복도 소품(27단계, 추정): 6개 층, 소화기함 12, 비상구 유도등 6, 게시판 6, 방 이름판 12(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B04_Seoil 경고: 계단실 B04_Seoil#73: 폭이나 길이가 모자라 계단을 만들지 않음
  내부 B04_Seoil **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u -28.6~-22.7)
  내부 B04_Seoil 출입구 (14.4, -38.7) → 1층 (데이터의 문 층 1F, 추정 (문 앞 포치 바닥 Y 14.2 = 1층 14.0))
  내부 B04_Seoil +v쪽 실 경계 u -16.4 → -14.1 (창을 피해 옮김)
  내부 B04_Seoil +v쪽 실 경계 u -10.0 → -9.8 (창을 피해 옮김)
  내부 B04_Seoil +v쪽 실 폭(m, u -22.7~-3.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 8.6 4.3 6.1
  내부 B04_Seoil −v쪽 실 폭(m, u -22.7~-3.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 6.4 6.4 6.4
내부 B05_Jideok: 8개 층, 계단실 2개, 부속 블록 2개(막힌 창 0개), 표지 17개, 막힌 창 0개
  내부 B05_Jideok 창 깊이 검사: 외관 모듈 창 212개, 실내 유리 면과 맞음 212개, 어긋남 0개
  내부 B05_Jideok 가구(추정, 방 종류: 데이터 room_type 17실, 이름 규칙 0실): 빈 방 51, 사무실 11, 강의실 4 / 가구 266점, 삼각형 46740, 방 조명 76개, 자리 없어 뺀 가구 28점 / 방 크기 못 잼: 복도 벽 밖 10
  복도 소품(27단계, 추정): 13개 층, 소화기함 26, 비상구 유도등 16, 게시판 13, 방 이름판 17(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B05_Jideok [B05_Jideok#75] 장축 중앙 복도와 양쪽 실(가정) — 폭 17.9 m, 길이 15.9 m
  내부 B05_Jideok [B05_Jideok#75] +v쪽 실 경계 u -69.3 → -70.8 (창을 피해 옮김)
  내부 B05_Jideok [B05_Jideok#75] +v쪽 실 폭(m, u -76.9~-61.6, 같은 폭 2칸 → 창 피해 옮긴 뒤): 6.2 9.2
  내부 B05_Jideok [B05_Jideok#75] −v쪽 실 경계 u -69.3 → -67.2 (창을 피해 옮김)
  내부 B05_Jideok [B05_Jideok#75] −v쪽 실 폭(m, u -76.9~-61.6, 같은 폭 2칸 → 창 피해 옮긴 뒤): 9.8 5.6
  내부 B05_Jideok [B05_Jideok#136] 홀 하나(가정) — 좁음(폭 4.0 m, 길이 13.7 m)
  내부 B05_Jideok B05_Jideok#90 ↔ B05_Jideok#75 맞닿은 벽 9.9 m, 가운데 (-31.2, -63.7)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(17.70), 3(20.70), 4(23.70), 5(26.70), 6(29.70), 7(32.70)
  내부 B05_Jideok B05_Jideok#90 ↔ B05_Jideok#136 맞닿은 벽 13.1 m, 가운데 (-31.3, -34.4)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(17.70), 3(20.70), 4(23.70), 5(26.70), 6(29.70), 7(32.70)
  내부 B05_Jideok 출입구 (-20.9, -31.3) → 1층 (데이터의 문 층 1F, 추정 (공식 사진: 문이 앞 지면보다 높고 흰 난간벽의 경사로 또는 계단이 있음. 벽 앞 지면 Y 12.3~12.5, 1층 14.7(2026-12-15 판정))) — **문 위치는 door_***: 출입구 점 (-27.0, -22.5)에서 벽 위 문 (-20.9, -31.3) 1F Y 14.70 (추정 (벽을 따라 ±4 m))
  내부 B05_Jideok **보조 출입구(31단계)**: (-34.9, -75.6) → B05_Jideok#75 1층(바닥 14.70, 문 바닥 14.70) 실내 벽 개구부·포털 상자로 연결, 그 층은 홀(가정)
  내부 B05_Jideok +v쪽 실 경계 u -62.7 → -64.2 (창을 피해 옮김)
  내부 B05_Jideok +v쪽 실 경계 u -55.5 → -56.4 (창을 피해 옮김)
  내부 B05_Jideok +v쪽 실 폭(m, u -70.0~-48.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 5.7 7.9 8.0
  내부 B05_Jideok −v쪽 실 폭(m, u -70.0~-48.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 7.2 7.2 7.2
  내부 B05_Jideok 경고: 계단실 B05_Jideok#132의 문 앞이 다른 계단실 안 → 이 계단실로는 들어갈 수 없음(보행 경로는 다른 계단실)
  내부 B05_Jideok 보행 경로: (-2.1, -36.3) Y 13.11에서 문 앞 외부 계단(추정) 아래 (-3.5, -35.8) Y 13.03로, 1단을 올라 문으로
  내부 B05_Jideok 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 5개 점으로 돌아감(격자 길찾기)
내부 B06_Nuri: 8개 층, 계단실 1개, 부속 블록 3개(막힌 창 0개), 표지 12개, 막힌 창 0개
  내부 B06_Nuri 창 깊이 검사: 외관 모듈 창 36개, 실내 유리 면과 맞음 36개, 어긋남 0개
  내부 B06_Nuri 가구(추정, 방 종류: 데이터 room_type 12실, 이름 규칙 0실): 빈 방 21, 실습실 6, 사무실 3, 자동차정비실 1, 강의실 1 / 가구 53점, 삼각형 11220, 방 조명 24개, 자리 없어 뺀 가구 7점 / 방 크기 못 잼: 복도 벽 밖 14 (그중 종류 있는 방: 실습실 1, 사무실 1, 자동차정비실 1)
  복도 소품(27단계, 추정): 8개 층, 소화기함 12, 비상구 유도등 6, 게시판 6, 방 이름판 12(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B06_Nuri [B06_Nuri#94] 홀 하나(가정) — 좁음(폭 7.4 m, 길이 31.7 m)
  내부 B06_Nuri [B06_Nuri#94] B06_Nuri#94 ↔ B06_Nuri#141 맞닿은 벽 18.1 m, 가운데 (-61.8, -33.2)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.45), 3(15.40), 4(18.35)
  내부 B06_Nuri [B06_Nuri#94] B06_Nuri#94 ↔ B06_Nuri#110 맞닿은 벽 10.3 m, 가운데 (-61.7, -43.1)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.45), 3(15.40), 4(18.35)
  내부 B06_Nuri [B06_Nuri#141] 홀 하나(가정) — 좁음(폭 4.7 m, 길이 18.3 m)
  내부 B06_Nuri [B06_Nuri#110] 홀 하나(가정) — 좁음(폭 6.9 m, 길이 10.5 m)
  내부 B06_Nuri 경고: 계단실 B06_Nuri#102: 폭이나 길이가 모자라 계단을 만들지 않음
  내부 B06_Nuri **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u -81.6~-75.8)
  내부 B06_Nuri B06_Nuri#77 ↔ B06_Nuri#94 맞닿은 벽 4.0 m, 가운데 (-71.3, -51.9)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.80), 3(16.10), 4(19.40), 5(22.70), 6(26.00), 7(29.30)
  내부 B06_Nuri B06_Nuri#77 ↔ B06_Nuri#110 맞닿은 벽 7.4 m, 가운데 (-63.4, -50.4)에 **연결 개구부(가정)**: 연 층 B1, 1, 2, 3, 4 / 층 높이가 달라 막은 층 5(22.70), 6(26.00), 7(29.30)
  내부 B06_Nuri B06_Nuri#94 ↔ B06_Nuri#141 맞닿은 벽 18.1 m, 가운데 (-61.8, -33.2)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.45), 3(15.40), 4(18.35)
  내부 B06_Nuri B06_Nuri#94 ↔ B06_Nuri#110 맞닿은 벽 10.3 m, 가운데 (-61.7, -43.1)에 **연결 개구부(가정)**: 연 층 B1, 1 / 층 높이가 달라 막은 층 2(12.45), 3(15.40), 4(18.35)
  내부 B06_Nuri 출입구 미확보 → 진입 장치·보행 테스트 없음
  내부 B06_Nuri +v쪽 실 폭(m, u -75.8~-55.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 6.8 6.8 6.8
  내부 B06_Nuri −v쪽 실 경계 u -69.0: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B06_Nuri −v쪽 실 경계 u -62.1: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B06_Nuri −v쪽 실 폭(m, u -75.8~-55.3, 같은 폭 3칸 → 창 피해 옮긴 뒤): 20.5
  내부 B06_Nuri 1층(바닥 9.50)은 옥외 테라스 층(Y 9.50~16.10) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)
  내부 B06_Nuri 2층(바닥 12.80)은 옥외 테라스 층(Y 9.50~16.10) → 바닥·벽·칸막이는 물린 외곽선 안쪽, 테라스 쪽 창은 커튼월(TerraceBridge)
  내부 B06_Nuri 보행 테스트 없음: 출입구 미확보
내부 B07_Library: 12개 층, 계단실 1개 + 원통 1개, 부속 블록 0개(막힌 창 0개), 표지 27개, 막힌 창 0개
  내부 B07_Library 창 깊이 검사: 외관 모듈 창 98개, 실내 유리 면과 맞음 98개, 어긋남 0개
  내부 B07_Library 가구(추정, 방 종류: 데이터 room_type 27실, 이름 규칙 0실): 빈 방 13, 사무실 8, 강의실 4, 열람 4, 서가 3, 휴게 2, PC실 1 / 가구 440점, 삼각형 103740, 방 조명 58개, 자리 없어 뺀 가구 22점
  복도 소품(27단계, 추정): 12개 층, 소화기함 24, 비상구 유도등 12, 게시판 12, 방 이름판 27(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B07_Library 경고: 계단실 B07_Library#39: 폭이나 길이가 모자라 계단을 만들지 않음
  내부 B07_Library 계단실 단서 B07_Library#cylinder: 원통 계단실 B07_Library#cylinder와 겹쳐 쓰지 않음(원통을 계단실로 봄)
  내부 B07_Library **원통 계단실 진입(가정)**: 출입구 (0.2, -79.0)는 B07_Library#cylinder 벽 → 원통 1층을 출입구 홀로 봄
  내부 B07_Library 출입구 (0.2, -79.0) → 1층 (데이터의 문 층 1F, 추정 (원통 출입구층 = 1층, 1층 바닥 16.4로 정함. comparison.md 27)) — **문 위치는 door_***: 출입구 점 (0.2, -79.0)에서 벽 위 문 (0.2, -79.0) 1F Y 16.40 (추정 (±2 m))
  내부 B07_Library **원통 계단실 B07_Library#cylinder(가정)**: 계단은 각 층 참(각도 72°~208°)에서 시작해 벽을 따라 반시계로 224° 감겨 다음 층 참에 닿음. 가운데 지름 2.4 m는 뚫림. 주 블록 쪽 문(각도 190°)은 층 높이가 같은 12개 층에 둠, 1층 출입구 각도 90°
  내부 B07_Library +v쪽 실 경계 u -73.3: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B07_Library +v쪽 실 경계 u -66.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B07_Library +v쪽 실 폭(m, u -79.6~-60.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 19.1
  내부 B07_Library −v쪽 실 경계 u -73.3 → -75.8 (창을 피해 옮김)
  내부 B07_Library −v쪽 실 경계 u -66.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B07_Library −v쪽 실 폭(m, u -79.6~-60.6, 같은 폭 3칸 → 창 피해 옮긴 뒤): 3.9 15.2
  내부 B07_Library 1층 시설 "서일어울림라운지"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 1층 시설 "도서자동반납기"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 1층 시설 "프린터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 2층 시설 "서일어울림라운지 스터디룸"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 9층 시설 "정보검색실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 10층 시설 "도서자동대출반납기"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 12층 시설 "영상정보실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B07_Library 보행 경로: 원통 계단실로 1층 → 12층
내부 B08_Baeyang: 9개 층, 계단실 2개, 부속 블록 10개(막힌 창 0개), 표지 25개, 막힌 창 0개
  내부 B08_Baeyang 창 깊이 검사: 외관 모듈 창 171개, 실내 유리 면과 맞음 171개, 어긋남 0개
  내부 B08_Baeyang 가구(추정, 방 종류: 데이터 room_type 25실, 이름 규칙 0실): 빈 방 66, 사무실 6, 휴게 6, 강의실 5, PC실 3, 실습실 2, 카페·식당 1 / 가구 453점, 삼각형 29590, 방 조명 64개, 자리 없어 뺀 가구 269점 / 방 크기 못 잼: 복도 벽 밖 25 (그중 종류 있는 방: 사무실 5, 실습실 1, 휴게 3, PC실 2, 강의실 1)
  복도 소품(27단계, 추정): 17개 층, 소화기함 32, 비상구 유도등 18, 게시판 24, 방 이름판 25(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B08_Baeyang [B08_Baeyang#26] 홀 하나(가정) — 좁음(폭 7.5 m, 길이 35.6 m)
  내부 B08_Baeyang [B08_Baeyang#26] B08_Baeyang#26 ↔ B08_Baeyang#15 맞닿은 벽 18.4 m, 가운데 (-67.0, -107.9)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.83), 3(26.35), 4(29.88)
  내부 B08_Baeyang [B08_Baeyang#26] B08_Baeyang#26 ↔ B08_Baeyang#63 맞닿은 벽 5.5 m, 가운데 (-56.1, -86.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.83), 3(26.35), 4(29.88)
  내부 B08_Baeyang [B08_Baeyang#15] 장축 중앙 복도와 양쪽 실(가정) — 폭 13.1 m, 길이 18.5 m
  내부 B08_Baeyang [B08_Baeyang#15] B08_Baeyang#15 ↔ B08_Baeyang#9 맞닿은 벽 5.8 m, 가운데 (-57.1, -119.1)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
  내부 B08_Baeyang [B08_Baeyang#15] B08_Baeyang#15 ↔ B08_Baeyang#4nw 맞닿은 벽 5.5 m, 가운데 (-51.9, -107.4)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
  내부 B08_Baeyang [B08_Baeyang#15] B08_Baeyang#15 ↔ B08_Baeyang#4w 맞닿은 벽 7.0 m, 가운데 (-54.5, -113.2)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
  내부 B08_Baeyang [B08_Baeyang#15] +v쪽 실 폭(m, u 116.7~134.7, 같은 폭 3칸 → 창 피해 옮긴 뒤): 6.0 6.0 6.0
  내부 B08_Baeyang [B08_Baeyang#15] −v쪽 실 폭(m, u 116.7~134.7, 같은 폭 3칸 → 창 피해 옮긴 뒤): 6.0 6.0 6.0
  내부 B08_Baeyang [B08_Baeyang#4] 홀 하나(가정) — 특이 형상(gable)
  내부 B08_Baeyang [B08_Baeyang#4] B08_Baeyang#4 ↔ B08_Baeyang#4se 맞닿은 벽 6.4 m, 가운데 (-44.4, -124.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang [B08_Baeyang#4] B08_Baeyang#4 ↔ B08_Baeyang#24 맞닿은 벽 6.2 m, 가운데 (-39.1, -112.9)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang [B08_Baeyang#4] B08_Baeyang#4 ↔ B08_Baeyang#9 맞닿은 벽 6.1 m, 가운데 (-53.7, -120.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang [B08_Baeyang#4] B08_Baeyang#4 ↔ B08_Baeyang#4nw 맞닿은 벽 6.0 m, 가운데 (-48.4, -108.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang [B08_Baeyang#4] B08_Baeyang#4 ↔ B08_Baeyang#4w 맞닿은 벽 7.0 m, 가운데 (-51.0, -114.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang [B08_Baeyang#4] B08_Baeyang#4 ↔ B08_Baeyang#4e 맞닿은 벽 6.5 m, 가운데 (-41.7, -118.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang [B08_Baeyang#4se] 홀 하나(가정) — 좁음(폭 3.5 m, 길이 7.8 m)
  내부 B08_Baeyang [B08_Baeyang#4se] B08_Baeyang#4se ↔ B08_Baeyang#4e 맞닿은 벽 3.9 m, 가운데 (-41.3, -122.6)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.47), 3(27.64), 4(31.81), 5(35.99), 6(40.16), 7(44.33)
  내부 B08_Baeyang [B08_Baeyang#63] 홀 하나(가정) — 좁음(폭 3.9 m, 길이 7.4 m)
  내부 B08_Baeyang [B08_Baeyang#24] 홀 하나(가정) — 좁음(폭 3.5 m, 길이 7.3 m)
  내부 B08_Baeyang [B08_Baeyang#24] B08_Baeyang#24 ↔ B08_Baeyang#4e 맞닿은 벽 3.9 m, 가운데 (-38.5, -116.6)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.49), 3(27.67), 4(31.86), 5(36.04), 6(40.23), 7(44.41)
  내부 B08_Baeyang [B08_Baeyang#9] 홀 하나(가정) — 좁음(폭 3.3 m, 길이 7.7 m)
  내부 B08_Baeyang [B08_Baeyang#9] B08_Baeyang#9 ↔ B08_Baeyang#4w 맞닿은 벽 3.7 m, 가운데 (-54.1, -117.2)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.50), 3(27.70), 4(31.90), 5(36.10), 6(40.30), 7(44.50)
  내부 B08_Baeyang [B08_Baeyang#4nw] 홀 하나(가정) — 좁음(폭 3.3 m, 길이 7.2 m)
  내부 B08_Baeyang [B08_Baeyang#4nw] B08_Baeyang#4nw ↔ B08_Baeyang#4w 맞닿은 벽 3.7 m, 가운데 (-51.4, -110.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.49), 3(27.67), 4(31.86), 5(36.04), 6(40.23), 7(44.41)
  내부 B08_Baeyang [B08_Baeyang#4w] 홀 하나(가정) — 좁음(폭 3.3 m, 길이 7.1 m)
  내부 B08_Baeyang [B08_Baeyang#4e] 홀 하나(가정) — 좁음(폭 3.5 m, 길이 6.6 m)
  내부 B08_Baeyang **복도 대체 규칙(가정)**: 계단실 문 사이 u -72.2~-73.9(-1.7 m)가 최소 2.5 m보다 짧아 복도를 장축 전체 u -84.3~-57.6로 잡음. 계단실 자리의 실·가구는 계단실을 피함
  내부 B08_Baeyang B08_Baeyang#1 ↔ B08_Baeyang#4se 맞닿은 벽 5.7 m, 가운데 (-40.5, -126.1)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.97), 3(26.63), 4(30.30), 5(33.97), 6(37.63)
  내부 B08_Baeyang B08_Baeyang#1 ↔ B08_Baeyang#24 맞닿은 벽 6.6 m, 가운데 (-35.4, -114.3)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.97), 3(26.63), 4(30.30), 5(33.97), 6(37.63)
  내부 B08_Baeyang B08_Baeyang#1 ↔ B08_Baeyang#4e 맞닿은 벽 6.4 m, 가운데 (-38.1, -120.3)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.97), 3(26.63), 4(30.30), 5(33.97), 6(37.63)
  내부 B08_Baeyang B08_Baeyang#26 ↔ B08_Baeyang#15 맞닿은 벽 18.4 m, 가운데 (-67.0, -107.9)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.83), 3(26.35), 4(29.88)
  내부 B08_Baeyang B08_Baeyang#26 ↔ B08_Baeyang#63 맞닿은 벽 5.5 m, 가운데 (-56.1, -86.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.83), 3(26.35), 4(29.88)
  내부 B08_Baeyang B08_Baeyang#15 ↔ B08_Baeyang#9 맞닿은 벽 5.8 m, 가운데 (-57.1, -119.1)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
  내부 B08_Baeyang B08_Baeyang#15 ↔ B08_Baeyang#4nw 맞닿은 벽 5.5 m, 가운데 (-51.9, -107.4)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
  내부 B08_Baeyang B08_Baeyang#15 ↔ B08_Baeyang#4w 맞닿은 벽 7.0 m, 가운데 (-54.5, -113.2)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(22.95), 3(26.60), 4(30.25), 5(33.90), 6(37.55)
  내부 B08_Baeyang B08_Baeyang#4 ↔ B08_Baeyang#4se 맞닿은 벽 6.4 m, 가운데 (-44.4, -124.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang B08_Baeyang#4 ↔ B08_Baeyang#24 맞닿은 벽 6.2 m, 가운데 (-39.1, -112.9)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang B08_Baeyang#4 ↔ B08_Baeyang#9 맞닿은 벽 6.1 m, 가운데 (-53.7, -120.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang B08_Baeyang#4 ↔ B08_Baeyang#4nw 맞닿은 벽 6.0 m, 가운데 (-48.4, -108.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang B08_Baeyang#4 ↔ B08_Baeyang#4w 맞닿은 벽 7.0 m, 가운데 (-51.0, -114.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang B08_Baeyang#4 ↔ B08_Baeyang#4e 맞닿은 벽 6.5 m, 가운데 (-41.7, -118.8)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.74), 3(28.19), 4(32.63), 5(37.07), 6(41.51), 7(45.96)
  내부 B08_Baeyang B08_Baeyang#4se ↔ B08_Baeyang#4e 맞닿은 벽 3.9 m, 가운데 (-41.3, -122.6)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.47), 3(27.64), 4(31.81), 5(35.99), 6(40.16), 7(44.33)
  내부 B08_Baeyang B08_Baeyang#24 ↔ B08_Baeyang#4e 맞닿은 벽 3.9 m, 가운데 (-38.5, -116.6)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.49), 3(27.67), 4(31.86), 5(36.04), 6(40.23), 7(44.41)
  내부 B08_Baeyang B08_Baeyang#9 ↔ B08_Baeyang#4w 맞닿은 벽 3.7 m, 가운데 (-54.1, -117.2)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.50), 3(27.70), 4(31.90), 5(36.10), 6(40.30), 7(44.50)
  내부 B08_Baeyang B08_Baeyang#4nw ↔ B08_Baeyang#4w 맞닿은 벽 3.7 m, 가운데 (-51.4, -110.7)에 **연결 개구부(가정)**: 연 층 B3, B2, B1, 1 / 층 높이가 달라 막은 층 2(23.49), 3(27.67), 4(31.86), 5(36.04), 6(40.23), 7(44.41)
  내부 B08_Baeyang **부속 블록을 거쳐 진입(가정)**: 출입구 (-41.8, -108.3) → B08_Baeyang#4 → B08_Baeyang#4se → B08_Baeyang#1 (1층 높이 19.30, 지나는 부속 블록의 이 층은 홀)
  내부 B08_Baeyang 출입구 (-41.8, -108.3) → 1층 (지면과 가장 가까운 층) — **문 위치는 door_***: 출입구 점 (-39.5, -102.5)에서 벽 위 문 (-41.8, -108.3) 1F Y 19.30 (추정 (±2 m))
  내부 B08_Baeyang **보조 출입구(31단계)**: (-64.0, -81.5) → B08_Baeyang#26 B3층(바닥 10.30, 문 바닥 10.30) 실내 벽 개구부·포털 상자로 연결, 그 층은 홀(가정)
  내부 B08_Baeyang **보조 출입구(31단계)**: (-42.5, -108.0) → B08_Baeyang#4 1층(바닥 19.30, 문 바닥 19.40) 실내 벽 개구부·포털 상자로 연결, 그 층은 홀(가정)
  내부 B08_Baeyang +v쪽 실 경계 u -77.6 → -79.4 (창을 피해 옮김)
  내부 B08_Baeyang +v쪽 실 경계 u -70.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B08_Baeyang +v쪽 실 폭(m, u -84.3~-57.6, 같은 폭 4칸 → 창 피해 옮긴 뒤): 4.9 15.2 6.7
  내부 B08_Baeyang −v쪽 실 경계 u -77.6: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B08_Baeyang −v쪽 실 경계 u -70.9: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B08_Baeyang −v쪽 실 폭(m, u -84.3~-57.6, 같은 폭 4칸 → 창 피해 옮긴 뒤): 20.1 6.7
  내부 B08_Baeyang 1층 시설 "산학협력단"은 남는 실이 없어 표지를 붙이지 못함
  내부 B08_Baeyang 1층 시설 "SU대학일자리본부"은 남는 실이 없어 표지를 붙이지 못함
  내부 B08_Baeyang 1층 시설 "교육혁신본부(교수학습지원센터, 원격교육지원센터)"은 남는 실이 없어 표지를 붙이지 못함
  내부 B08_Baeyang 1층 시설 "강의실"은 남는 실이 없어 표지를 붙이지 못함
  내부 B08_Baeyang 1층 시설 "서일대학교 일자리 카페"은 남는 실이 없어 표지를 붙이지 못함
  내부 B08_Baeyang 1층 시설 "프린터"은 남는 실이 없어 표지를 붙이지 못함
  내부 B08_Baeyang 보행 경로: 로비 층의 곧은 길이 벽·계단실에 걸려 2개 점으로 돌아감(격자 길찾기)
내부 B09_Club: 4개 층, 계단실 1개, 부속 블록 0개(막힌 창 0개), 표지 6개, 막힌 창 0개
  내부 B09_Club 창 깊이 검사: 외관 모듈 창 8개, 실내 유리 면과 맞음 8개, 어긋남 0개
  내부 B09_Club 가구(추정, 방 종류: 데이터 room_type 6실, 이름 규칙 0실): 빈 방 8, 헬스장 2, 카페·식당 1 / 가구 11점, 삼각형 450, 방 조명 14개, 자리 없어 뺀 가구 0점 / 방 크기 못 잼: 복도 벽 밖 4 (그중 종류 있는 방: 헬스장 1)
  복도 소품(27단계, 추정): 4개 층, 소화기함 8, 비상구 유도등 4, 게시판 4, 방 이름판 6(기존 시설 이름 표지 뒤; 이름 없는 방은 판 없음). 충돌체 없음, 층마다 메시 1개·재질 5개 공유
  내부 B09_Club **쓸 수 있는 계단실 단서가 없어 계단 위치는 추정**: 출입구 가까운 복도 축 위(u -3.0~2.9)
  내부 B09_Club 출입구 (-18.4, 16.7) → B1층 (데이터의 문 층 B1, 추정 (층 높이 맞춤 추론. 아래 door_basis)) — **문 위치는 door_***: 출입구 점 (-19.4, 17.1)에서 벽 위 문 (-18.4, 16.7) B1 Y 4.10 (추정 (사진 근거 없음, 높이로만 고른 자리. W벽 위 위치 ±5 m. 문이 실제로 없을 수도 있음))
  내부 B09_Club **보조 출입구(31단계)**: (-9.4, 1.8) → B09_Club#162 2층(바닥 11.90, 문 바닥 11.90) 실내 벽 개구부·포털 상자로 연결
  내부 B09_Club +v쪽 실 경계 u 8.7 → 11.8 (창을 피해 옮김)
  내부 B09_Club +v쪽 실 폭(m, u 2.9~14.5, 같은 폭 2칸 → 창 피해 옮긴 뒤): 8.9 2.7
  내부 B09_Club −v쪽 실 경계 u 8.7: 바깥벽 창 사이에 틈이 없어 칸막이를 빼고 실을 합침
  내부 B09_Club −v쪽 실 폭(m, u 2.9~14.5, 같은 폭 2칸 → 창 피해 옮긴 뒤): 11.6
Occlusion Culling 굽기: 성공, Campus_Main + 실내 씬 9개 함께, 3 초, 데이터 1226 KB (smallestOccluder 5 m, smallestHole 0.25 m)
```
