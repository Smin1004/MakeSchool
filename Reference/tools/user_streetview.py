"""User-provided Naver street-view captures (2026-12-10), kept OUTSIDE the repo (MakeSchool_ref/streetview_user_2026-12-10/1~4.webp).

usage (repo root): python -I -X utf8 Reference/tools/user_streetview.py <vw_grid.json, kept outside the repo> Reference
Adds or updates views SV1~SV4 in compare_views.json (other views untouched) and writes streetview_features.json/md. Camera position and heading were read from each
capture's mini-map, compass and the buildings and signs in it. The images are not copied anywhere.
Other modules import SRC / VIEWS from here.
"""
import json
import os
import sys

SRC = {1: '사용자 제공 거리뷰 1(2026-02 촬영)', 2: '사용자 제공 거리뷰 2(2026-02 촬영)',
       3: '사용자 제공 거리뷰 3(2026-03 촬영)', 4: '사용자 제공 거리뷰 4(2026-06 촬영)', 7: '사용자 제공 항공 사진 7(촬영일 미확보)'}
USER = '사용자 설명(2026-12-11, 브레인 전달: 흥학관 중간층 옥외 휴게 테라스, 호천관 4층에서 테라스로 가는 연결 통로)'
SKY = '카카오맵 스카이뷰 레벨 0(8 px/m), 2026-12-11 화면으로만 봄(저장 안 함)'
# view 7 is an elevated (drone-like) photo; its camera was fitted from 4 building points, so it is much looser than the street views
AERIAL7 = dict(x=-20.0, z=110.0, heading=135, eye_y=35.0,
               note='흥학관 북서쪽 위에서 남동쪽을 봄. 앞쪽 흥학관(N면이 넓게, 중간 열린 층), 왼쪽 대계단·유리 박스·연결 브리지, 아래 흰 매스와 정문 도로, 뒤 운동장(연두색)과 고층동, 배경 산. '
                    '위치·방위는 흥학관 NE·NW 모서리, 흰 매스 출입구, 호천관 SW 모서리 4점에 맞춘 값인데 점 조합마다 (-15, 116) 144도 ~ (-24, 98) 124도 ~ (-72, 149) 132도로 흔들림. 망원 촬영으로 보임(가로 시야 약 30~55도)')
FILE = 'MakeSchool_ref/streetview_user_2026-12-10/{n}.webp (저장소 밖, 사용자 제공. 복사·커밋하지 않음)'
POS = '추정 (캡처의 미니맵 핀 위치 + 보이는 건물·도로로 판정, ±5 m)'
HEAD = '추정 (캡처 오른쪽 나침반의 빨간 바늘 = 북쪽, ±10도)'
PITCH = '추정 (지평선이 화면 세로 가운데 근처)'

# n: (x, z, heading, eye_height, captured, codes, note)
VIEWS = {
    1: (1.5, 74.0, 158, 2.4, '2026-02', ['B01_Heunghak'],
        '정문 남쪽 도로. 왼쪽 흥학관 W면(차콜 격자 유리 + 타공 패널 벽, 지하주차장 OUT/IN 입구), 앞쪽 차단기와 남쪽으로 오르는 차로, 차로 왼쪽 흰 난간벽 보행 계단. 미니맵 핀: 캠퍼스 북쪽 끝, 서일대학교 표시 바로 위'),
    2: (2.0, 87.0, 95, 2.4, '2026-02', ['B02_Hocheon', 'B01_Heunghak'],
        '정문 횡단보도 위. 위치는 대계단 아래 끝(13.5, 87.0)이 화면 가운데 근처(방위 약 93도), 호천관 SW 모서리가 왼쪽 35도쯤에 오도록 맞춤(2026-12-11, 처음 값 (2.0, 84.0)에서 옮김). 왼쪽 호천관 SW 모서리, 오른쪽 흥학관(차콜 격자), 가운데 대계단(흰 난간벽)과 그 위 유리 연결 브리지, 계단 아래 기념석, 오른쪽 흰 저층 매스("知行結合 初志一貫" 글자)와 유리 출입구. 왼쪽 뒤 차량 게이트'),
    3: (-60.0, -74.2, 45, 2.0, '2026-03', ['B06_Nuri', 'B05_Jideok'],
        '용마산로86길 끝에서 누리관 필로티 통로(OSM 보도 way/1416050568)로 들어가는 자리. 미니맵에서 거리뷰 4보다 동쪽 약 20 m, 남쪽 약 7~10 m. 화면 오른쪽 석재·파란 유리 건물이 누리관인지 배양관인지 확정 못 함(위치·방위 신뢰 낮음). 위 왼쪽은 누리관 필로티(짙은 회색 석재 천장, 둥근 기둥), 오른쪽은 석재 + 파란 틀 유리 벽과 북동쪽으로 오르는 계단, 뒤 가운데는 지덕관 서쪽 면. 도보 촬영으로 보여 눈높이를 낮게 둠'),
    4: (-87.0, -67.6, 105, 2.4, '2026-06', ['B06_Nuri', 'B08_Baeyang', 'B05_Jideok'],
        '용마산로86길에서 동쪽(캠퍼스 후문 쪽)을 봄. 방위는 나침반(약 100도)과 길 소실점(86길 방향 112도가 화면 약 7도 오른쪽)으로 105도(2026-12-11 수정). 왼쪽 누리관 서남쪽 유리 매스와 흰 둥근 기둥, 가운데 "누리관" 글자가 있는 짙은 회색 탑과 다이아몬드 무늬 석판 옆 계단, 오른쪽 "배양관" 글자의 석재 건물, 길 끝 현수막 달린 문틀, 왼쪽 길가 볼라드형 금속 난간. 오른쪽 앞은 캠퍼스 밖 건물'),
}
# 2026-12-14: SV3 re-placed against the model outline (P1's comparison camera sat inside the 누리관 columns at (-65.0, -74.8), heading 25).
VIEW_FIX = {
    3: dict(ground_y=11.3, ground_conf='추정 (누리관 필로티 통로 남쪽 바닥 = campus_local B06_Nuri#77 pilotis.floor_y_south. 발밑 오른쪽에 86길 쪽으로 내려가는 계단이 보여 통로 높이에 선 것으로 봄)',
            position_conf='추정 (모델 외곽선 기준, ±2 m): 통로 축(#77 변 11에서 안쪽 3.25 m = 통로 폭 6.5 m의 가운데, 방향 23.5도)과 남쪽 변 10이 만나는 점 (-59.42, -72.78)에서 축을 따라 1.5 m 밖(남쪽). '
                          '변 10에서 1.5 m, 변 11(동쪽 기둥 줄)에서 3.25 m 떨어져 벽·기둥에 붙지 않음. 이전 값 (-65.0, -74.8)은 미니맵 핀 기준이라 모델 W변(변 9) 쪽 기둥 자리에 걸렸음',
            heading_conf='추정 (±5도): 사진에서 통로 끝 밝은 출구(통로 축 방위 23.5도)가 화면 가운데에서 왼쪽 약 25도, 동쪽 기둥 줄이 가운데 약간 오른쪽, 오른쪽 끝에 동쪽 계단과 지덕관 쪽 석재·파란 유리 벽. 시야 110도로 계산한 값. 이전 25도는 나침반 판독',
            hfov_deg=110, hfov_conf='추정 (캡처 폭 1896 px, 사람 키·기둥 지름 1.2 m로 맞춘 초점 거리 약 664 px에서 계산, ±10도)',
            fix_note='2026-12-14 다시 잡음: x -65.0 -> -60.0, z -74.8 -> -74.2, 방위 25 -> 45, 지면 10.2(지형) -> 11.3(통로 바닥), 눈 Y 12.2 -> 13.3'),
}

G = 'VWorld 지형 (관측, vw_grid.json에서 읽음)'
# id, name, kind, source photo(s), located, points [(x, z)], size dict, xz_conf, refs, note
FEATURES = [
    ('feature/heunghak_parking_entrance', '흥학관 지하주차장 차량 출입구', 'parking_entrance', [1], True, [(7.4, 59.5)],
     dict(width_m=-1, width_conf='미확보 (사진에서 차로 2개 폭 정도로 보이나 재지 않음)', height_m=-1, height_conf='미확보'),
     '추정 (시선 방위 158도와 흥학관 W벽 교점, ±3 m)', ['campus_local B01_Heunghak entrances[0]', 'environment.json parking[0]'],
     '짙은 회색 타공 패널 벽(세로 리브) 아래 개구부. 위 표지 "OUT"(빨간 원), "지하주차장", "IN". 출구 쪽 차단기 1개. 도로(B2)와 같은 높이. environment.json parking[0]의 "OUT" 개구부와 같은 것'),
    ('feature/gate_south_driveway_parapet', '정문 남쪽 차로 동쪽 난간벽', 'parapet_wall', [1], True, [(1.0, 47.0), (-3.5, 37.0)],
     dict(height_m=-1, height_conf='미확보 (차로 바닥에서 약 1 m로 보이나 재지 않음)'),
     '추정 (±5 m. 차로 왼쪽 가장자리)', ['outdoor_stairs sv/1_driveway'],
     '밝은 베이지 석재(또는 도장 콘크리트) 낮은 벽. 오르는 차로와 흥학관 쪽 낮은 보도(도로 높이 그대로)를 나눔'),
    ('feature/gate_south_barrier', '정문 남쪽 차로 아래 이동식 차단 펜스', 'barrier', [1], True, [(-1.0, 50.0), (-6.0, 47.0)],
     dict(height_m=-1, height_conf='미확보'),
     '추정 (±5 m)', ['outdoor_stairs sv/1_driveway'],
     '노랑·검정 줄무늬 가로대 + 노란 안내판 2장이 달린 이동식 펜스. 2026-02 촬영 시점의 임시 물건일 수 있음(고정 시설로 만들지 말 것)'),
    ('feature/motto_mass', '대계단 남쪽 흰 저층 매스("知行結合 初志一貫")', 'low_mass', [2], True, [(14.0, 70.5), (22.0, 70.0), (22.0, 82.5), (14.5, 85.0)],
     dict(top_y=-1, top_y_conf='미확보 (대계단 위 끝(4.3)보다 조금 높아 보임)'),
     '추정 (±3 m. 서쪽 면은 흥학관 W벽 연장선, 북쪽 면은 대계단 남쪽 난간, 남쪽은 흥학관 N벽, 동쪽 끝은 미확보라 광장 단차(x 약 22)로 둠)',
     ['campus_local B01_Heunghak entrances (2026-12-11 후보)', 'outdoor_stairs stairs/grand'],
     '흰 석재 판 마감. 서쪽 면 윗부분에 금색 한자 "知行結合 初志一貫", 그 위 작은 글자판. 아래에 짙은 틀 유리 출입구. 모델에는 없는 매스(흥학관 외곽선 밖). 지형 격자는 이 자리를 도로 높이(0.4)로 줌'),
    ('feature/memorial_stone', '대계단 아래 기념석', 'monument', [2], True, [(15.0, 84.5)],
     dict(height_m=-1, height_conf='미확보 (옆 난간벽보다 조금 낮음)'),
     '추정 (±3 m. 계단 아래 끝 남쪽, 흰 매스 앞)', ['outdoor_stairs stairs/grand'],
     '회색 돌 1개를 낮은 받침 위에 세움. 글자는 읽을 수 없음. 옆에 작은 관목'),
    ('feature/glass_bridge', '호천관 4층 - 흥학관 테라스 연결 브리지', 'bridge', [2, 7, USER, SKY], True, [(44.2, 85.5), (44.2, 66.9)],
     dict(length_m=18.5, length_conf='추정 (항공사진: 다리 지붕이 호천관 S면(z 85.5)에서 흥학관 N면(z 66.9)까지. ±1.5 m)',
          width_m=4.5, width_conf='추정 (항공사진 지붕 폭 x 42.0~46.5, ±0.5 m. environment.json의 5.0보다 좁음)',
          landing='호천관 쪽 끝은 T자로 넓어짐(x 42~49, z 81~85.5, 항공사진). 계단·승강기 코어인지 넓은 참인지 미확인',
          north_floor_y=10.65, north_floor_conf='추정 (호천관 4층 바닥 = 1층 0.0 + 3 x 평균 층고 3.55. 4층이라는 것은 사용자 설명)',
          south_floor_y=12.65, south_floor_conf='추정 (흥학관 테라스 = 2층 바닥, campus_local B01_Heunghak#214 recess_bands[1].floor_basis. 2026-12-14에 11.3에서 고침)',
          deck_y=-1, deck_conf='하나로 정하지 않음: 두 끝이 2.0 m 다름(남쪽이 높음, 18.5 m에 약 11 %). 다리 안 경사로·계단인지, 호천관 저층 층고가 평균 3.55 m보다 커서 4층이 더 높은지는 미확인. north_floor_y·south_floor_y를 쓸 것',
          height_check_note='거리뷰 2에서 브리지로 보이는 유리 띠 아랫면을 시선으로 계산하면 약 Y 8.7(±1.5)이지만, 그 띠가 브리지인지 계단 위 유리 박스 동인지 확실하지 않아 근거로 쓰지 않음',
          clearance_note='아래는 계단 위 광장(지형 Y 약 6.2)이라 아래 빈 높이는 약 4 m(추정). 가운데 기둥은 항공사진으로 확인 못 함',
          same_as_sv2='같은 것으로 판정(추정). 항공사진에서 두 건물 사이 다리는 이것 하나뿐이고, 거리뷰 2 (2.0, 87.0)에서 계산한 방위 97~116도와 보인 방위 약 106~126도가 나침반 오차(±10도) 안에서 맞음. 사진 7에서도 같은 높이의 다리가 테라스 띠 높이에서 왼쪽(호천관)으로 이어짐',
          ref_image_note='사용자 참고 그림 6_bridge_ref.png(다른 3D 모델 화면)는 사용자 말로 부정확해 근거로 쓰지 않음'),
     '추정 (항공사진 2026-12-11 화면, ±1.5 m)', ['environment.json structure/hocheon_bridge', 'campus_local B01_Heunghak#214 recess_bands[1]'],
     '거리뷰 2에서는 대계단 위 끝 너머 유리 커튼월 통로로 보임. 위치는 기존 structure/hocheon_bridge(x 43~45.5, z 66~82)와 같음'),
    ('feature/heunghak_terrace', '흥학관 중간층 옥외 휴게 테라스', 'terrace', [7, USER], True, [(52.0, 66.2), (11.8, 70.0), (4.9, 53.8)],
     dict(floor_y=12.65, floor='2F', floor_conf='추정 (흥학관 2층 바닥 = recess_bands[1] y0, 판정 근거는 campus_local B01_Heunghak#214 recess_bands[1].floor_basis. 2026-12-14에 11.3에서 고침)', open_edges='N, W',
          open_edges_conf='N: 관측 (사진 7), W: 관측 (로드뷰 A2·A3), S·E: 미확인', inset_m=-1, inset_conf='미확보'),
     '모델 외곽선 N변·W변 (campus_local B01_Heunghak#214)', ['campus_local B01_Heunghak#214 recess_bands[1]', 'feature/glass_bridge'],
     '위 매스 아래 기둥만 있는 열린 층에 난간. N변 동쪽(x 42~46.5)에 호천관 브리지가 닿음. W 끝은 운동장 높이의 낮은 루버 매스 지붕과 이어져 보임(추정). 사용자 참고 그림 5_terrace_ref.png(다른 3D 모델)는 모양 참고로만 봄'),
    ('feature/terraced_plaza', '흥학관 북서쪽 계단식 광장(대계단 + 조경 단)', 'stepped_plaza', [7, 2, SKY], True,
     [(13.0, 89.0), (28.0, 83.0), (28.0, 71.0), (22.0, 70.5), (22.0, 82.5), (14.0, 85.0)],
     dict(step_note='대계단: 노란 점자블록 줄 2개(중간 참 1곳 + 아래 또는 위 끝)로 보임. 단 수는 사진 7 해상도로 셀 수 없음(거리뷰 2 기준 약 26단, outdoor_stairs stairs/grand). 대계단 남쪽 조경 단: 돌·식재 단 약 3~4단(추정)'),
     '추정 (±3 m. 대계단 띠 + 흰 매스 동쪽 조경 단. 항공사진에서 계단 줄무늬와 밝은 광장 바닥으로 경계를 잡음)', ['outdoor_stairs stairs/grand', 'feature/motto_mass'],
     '양옆 흰 난간벽 사이로 대계단이 동쪽으로 오르고, 계단과 흥학관 사이에는 돌과 식재로 된 낮은 단이 겹겹이 오름. 위 끝은 유리 박스 동 앞 광장(지형 Y 약 6.2)'),
    ('feature/glass_box', '대계단 위 낮은 유리 박스 동', 'low_mass', [7, 2, SKY], True, [(27.0, 81.0), (41.0, 79.0), (41.0, 70.0), (27.0, 70.0)],
     dict(storeys_seen=2, storeys_conf='관측 (사진 7: 유리 2개 층, 위에 난간 있는 옥상)', top_y=-1, top_y_conf='미확보'),
     '추정 (±5 m, 신뢰 낮음. 사진 7에서 대계단 위 끝과 브리지 사이에 있음. VWorld 3D에는 이 자리에 매스가 없음)', ['feature/glass_bridge', 'feature/terraced_plaza'],
     '짙은 틀의 유리 상자. 옥상에 난간이 있고 왼쪽(북쪽)으로 연결 브리지 쪽과 이어져 보임. VWorld 격자에 매스가 없어 바닥이 광장보다 낮을(옥상 = 광장 근처) 가능성도 있음(미확인)'),
    ('feature/vehicle_gate_north', '정문 북쪽 도로의 차량 게이트(경비 초소·차단기)', 'vehicle_gate', [2], False, [],
     dict(), '미확보 (거리뷰 2 (2.0, 87.0)에서 방위 약 48~56도, 거리 미확보)', ['environment.json gate'],
     '호천관 서쪽으로 올라가는 도로 끝에 지붕 있는 작은 초소와 차단기. 차량은 기록하지 않음'),
    ('feature/nuri_pilotis', '누리관 남쪽 필로티 통로', 'pilotis', [3, 4], True, [(-63.7, -71.7), (-58.0, -58.0)],
     dict(column_count_seen=2, column_diameter_m=0.8, column_diameter_conf='추정 (사진, ±0.2 m)', clear_height_m=4.0, clear_height_conf='추정 (사진에서 기둥 높이를 주변과 비교, ±1 m)'),
     '추정 (OSM 보도 way/1416050568이 누리관 외곽선 안을 지나는 앞부분. 길이는 미확보)', ['campus_local B06_Nuri', 'outdoor_stairs sv/3_pilotis_stairs'],
     '짙은 회색 석재로 덮인 매스가 위로 튀어나오고 그 아래 둥근 기둥(은회색 금속 마감)이 받침. 천장은 짙은 판에 매입등. 바닥은 붉은 벽돌색 포장. 통로 끝이 밝게 뚫려 반대쪽으로 이어짐. 입구에 나무 화분 벤치'),
    ('feature/back_gate_frame', '86길 끝 후문 문틀', 'gate_frame', [4], True, [(-63.0, -77.5)],
     dict(width_m=-1, width_conf='미확보 (도로 폭을 가로지름)', height_m=-1, height_conf='미확보'),
     '추정 (86길 OSM 끝점(-62.5, -77.8) 근처, 거리뷰 4 시선 방위 약 115도, ±4 m)', ['campus_local B08_Baeyang entrances (북서측 차량 진입)'],
     '도로를 가로지르는 문틀에 현수막 여러 장. 옆 기둥 위에 "서일대학교" 글자판. 차량 진입 경로(배양관 B3 레벨 차량 진입과 같은 자리)'),
    ('feature/86gil_bollard_railing', '86길 북쪽 길가 볼라드형 금속 난간', 'railing', [4], True, [(-85.0, -65.8), (-69.0, -72.3)],
     dict(height_m=-1, height_conf='미확보 (허리 높이 정도로 보임)', module_note='U자형 금속 난간을 같은 간격으로 이음. 일부 기둥에 "서일대학교" 판'),
     '추정 (도로 중심선에서 북동쪽으로 약 2.5 m, ±3 m)', ['environment.json paths way/1416050569'],
     '도로와 누리관 앞 보도(OSM way/1416050569) 사이 경계. 끝(동쪽)은 누리관 탑 아래 계단 근처'),
    ('feature/nuri_sign_wall', '누리관 탑 아래 다이아몬드 무늬 석판 벽', 'sign_wall', [4], True, [(-67.5, -74.0)],
     dict(height_m=-1, height_conf='미확보'),
     '추정 (±5 m)', ['outdoor_stairs sv/4_nuri_side_stairs', 'signage.json B06'],
     '흰·회색 다이아몬드(마름모) 무늬 판을 붙인 낮은 벽. 바로 옆에 계단. 탑 꼭대기 "누리관" 글자는 signage.json과 같은 것'),
    ('feature/pitch_turf', '운동장 바닥과 둘레(사진 7)', 'pitch', [7], True, [],
     dict(fence_height_m=-1, fence_conf='미확인 (사진 해상도로 펜스가 안 보임)'),
     '기존 environment.json pitch 외곽 사용', ['environment.json pitch'],
     '밝은 연두색 고른 바닥(인조잔디로 보임, 색만으로 판정한 추정). 북서쪽 모서리 근처에 기둥 1개. 둘레 펜스는 확인 못 함'),
    ('roof/motto_mass_planter', '흰 매스 지붕 화단', 'green_roof', [7, SKY], True, [(21.0, 77.5), (25.0, 71.0)],
     dict(), '관측 (항공사진 초록 띠 x 21~25, z 71~77.5, ±1.5 m)', ['feature/motto_mass'], '긴 화단 띠(관목). 흰 매스 지붕 동쪽 가장자리'),
    ('roof/bridge_north_green', '브리지 북쪽 끝 근처 녹화 지붕', 'green_roof', [7], False, [],
     dict(), '미확보 (사진 7에서 유리 박스 왼쪽 뒤, 브리지 높이 근처. 항공사진에서 구분 못 함)', ['feature/glass_bridge'], '풀·관목으로 덮인 낮은 지붕'),
    ('roof/heunghak_ne_plants', '흥학관 N면 동쪽 앞 화분·식재', 'green_roof', [SKY], True, [(47.0, 74.0), (52.0, 67.0)],
     dict(), '추정 (항공사진, ±2 m)', ['feature/glass_bridge'], '브리지 동쪽, 낮은 지붕(또는 데크) 위에 화분·나무로 보이는 점들. 2026-12-14 판정: 지붕이 아니라 지면의 계단식 화단(VWorld DSM - DTM 약 0, 항공 사진 7). environment.json ground_cover "브리지 동쪽 계단식 화단" 항목 참조. kind는 이전 값을 그대로 둠'),
    ('paving/heunghak_nw_corner', '흥학관 북서 모서리 보도 포장', 'paving', [1], True, [(3.0, 66.0)],
     dict(), '추정 (±4 m)', [],
     '밝은 회색 사각 블록에 짙은 회색·붉은색·노란색 블록을 드문드문 섞음. 노란 점자블록 줄이 도로 쪽으로 이어짐. 둥근 모서리 연석은 빨강·노랑 도색'),
    ('paving/motto_plaza', '흰 매스 앞(정문 쪽) 보도 포장', 'paving', [2], True, [(10.0, 80.0)],
     dict(), '추정 (±4 m)', [],
     '흥학관 모서리와 같은 무늬(밝은 회색 + 짙은·붉은 블록). 노란 점자블록 줄이 유리 출입구와 대계단 아래로 이어짐. 도로 쪽 연석은 노랑, 그 바깥 차도 가장자리에 붉은 띠'),
    ('paving/nuri_pilotis_floor', '필로티 통로 바닥', 'paving', [3], True, [(-62.0, -68.0)],
     dict(), '추정 (±4 m)', ['feature/nuri_pilotis'], '붉은 벽돌색 블록 포장'),
    ('paving/86gil_south_walk', '86길 남쪽 보도(캠퍼스 밖)', 'paving', [4], True, [(-78.0, -74.0)],
     dict(), '추정 (±5 m)', [],
     '붉은 도색 보도 + 노란 점자블록, 연석 노란 도색, 짧은 금속 보행 난간. 캠퍼스 경계 밖이라 참고만'),
]


def write_features(out, ground):
    items = []
    for fid, name, kind, photos, located, pts, size, xz_conf, refs, note in FEATURES:
        items.append(dict(id=fid, name=name, kind=kind, located=located,
                          points=[dict(x=x, z=z, y=ground(x, z)) for x, z in pts], y_conf=G if pts else '',
                          xz_conf=xz_conf, **size, refs=refs, source=' + '.join(SRC[n] if isinstance(n, int) else n for n in photos),
                          source_views=['SV%d' % n for n in photos if isinstance(n, int)], note=note))
    meta = dict(created='2026-12-11', coords='campus_local.json과 같음 (+X 동, +Z 북, Y = 표고 - 40.0)',
                source='사용자 제공 네이버 거리뷰 캡처 4장 + 항공 사진 7 + 사용자 설명(저장소 밖, 복사·커밋하지 않음). 촬영 위치는 compare_views.json SV1~SV4, SV7',
                rule='사람·차량은 기록하지 않음. 크기를 잴 근거가 없으면 -1. 위치는 시선 방위와 모델 벽·OSM 선의 교점으로 잡은 추정값',
                tool='Reference/tools/user_streetview.py', counts=dict(located=sum(i['located'] for i in items), not_located=sum(not i['located'] for i in items)))
    with open(os.path.join(out, 'streetview_features.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(dict(meta=meta, items=items), f, ensure_ascii=False, indent=1)
        f.write('\n')
    md = ['# 사용자 제공 거리뷰·항공 사진 요소 (2026-12-11)', '',
          '사용자가 준 네이버 거리뷰 캡처 4장, 항공 사진 1장(7), 사용자 설명(테라스·브리지)에서 읽은 요소입니다. 사진은 저장소에 넣지 않았습니다. 촬영 위치·방위는 `compare_views.json`의 SV1~SV4, SV7입니다.',
          '', '- 계단·경사로는 `outdoor_stairs.json`(id가 `sv/`로 시작), 출입구는 `campus_local.json` 각 건물 `entrances`(status=candidate)에 있습니다.',
          '- 여기에는 나머지 요소를 둡니다. 위치는 모두 추정(±3~5 m)이고, 치수는 근거가 없으면 -1입니다.',
          '- 사람·차량은 기록하지 않았습니다.', '',
          '| id | 이름 | 사진 | 위치 | 메모 |', '|---|---|---|---|---|']
    for i in items:
        loc = ' -> '.join('(%.1f, %.1f)' % (p['x'], p['z']) for p in i['points']) if i['located'] else '미확보'
        md.append('| %s | %s | %s | %s | %s |' % (i['id'], i['name'], ', '.join(i['source_views']), loc, i['note'].replace('|', '/')))
    md += ['', '## 모델과 다른 점', '',
           '- 흥학관: 대계단 남쪽의 흰 저층 매스(`feature/motto_mass`)가 모델 외곽선 밖에 있어 모델에 없습니다. 그 아래 유리 출입구는 흥학관 출입구 후보로 넣었습니다.',
           '- 흥학관 OSM 출입구(8.7, 59.0)는 사진상 지하주차장 차량 출입구 자리입니다(`use` 필드).',
           '- 누리관: 86길 끝의 "누리관" 탑과 필로티가 공식 사진 설명("창 없는 코어 아래 유리 현관, 둥근 기둥 필로티")과 닮았습니다. 출입구 후보 2개를 넣었습니다.',
           '- 거리뷰 1의 차로 옆 보행로는 계단이 아니라 경사로입니다(1차 커밋의 sv/1_gate_stairs를 sv/1_side_ramp로 고침).',
           '- 호천관-흥학관 브리지: 거리뷰 2의 유리 연결 브리지와 같은 것으로 판정(추정). 길이 약 18.5 m, 폭 약 4.5 m, 호천관 4층 바닥 10.65, 흥학관 테라스 바닥 12.65 = 2층(2026-12-14에 11.3에서 고침. 두 끝 차 2.0 m는 미해결, 둘 다 추정). environment.json structure/hocheon_bridge 폭 5.0과 조금 다름.',
           '- 흥학관 테라스(recess_bands 두 번째 띠): 옥외 휴게 테라스, 열린 변 N·W(S·E 미확인).',
           '- 대계단 위 유리 박스 동(`feature/glass_box`)은 VWorld 3D에 매스가 없어 높이·바닥을 정하지 못함.',
           '- 사용자 참고 그림 5_terrace_ref.png, 6_bridge_ref.png는 다른 3D 모델 화면이라 근거로 쓰지 않음.', '']
    with open(os.path.join(out, 'streetview_features.md'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(md))
    return len(items)


def main():
    grid, out = sys.argv[1], sys.argv[2]
    sys.path.insert(0, os.path.dirname(__file__))
    d = json.load(open(os.path.join(out, 'campus_local.json'), encoding='utf-8'))
    g = json.load(open(grid))
    G, D = g['G'], d['meta']['elevation_datum_m']
    st = G['st']
    nx = int((G['x1'] - G['x0']) // st) + 1
    T = [int(v) / 10 for v in g['dtm'].split(',')]

    def ground(x, z):
        i, j = (x - G['x0']) / st, (z - G['z0']) / st
        a, b = int(i), int(j)
        u, v = i - a, j - b
        k = b * nx + a
        return round((T[k] * (1 - u) + T[k + 1] * u) * (1 - v) + (T[k + nx] * (1 - u) + T[k + nx + 1] * u) * v - D, 1)

    path = os.path.join(out, 'compare_views.json')
    cv = json.load(open(path, encoding='utf-8'))
    views = [v for v in cv['views'] if not v['view_id'].startswith('SV')]
    for n, (x, z, h, eye, cap, codes, note) in VIEWS.items():
        gy = ground(x, z)
        views.append(dict(view_id=f'SV{n}', service='네이버 거리뷰(사용자 제공 캡처)', captured=cap, pano_id='', x=x, z=z, position_conf=POS,
                          ground_y=gy, ground_conf='관측 (VWorld 지형)', eye_height_m=eye,
                          eye_height_conf='추정 (도보 촬영 장비로 보임)' if eye < 2.4 else '추정 (촬영 차량 카메라 높이 미확인)', eye_y=round(gy + eye, 1),
                          heading_deg=h, heading_conf=HEAD, pitch_up_deg=0, pitch_conf=PITCH, codes=codes,
                          source=SRC[n], source_file=FILE.format(n=n),
                          fov_note='캡처 화면 가로 시야 미확보(약 100~120도로 보임). 사진은 저장소에 없으므로 비교는 사용자 쪽 파일로 함',
                          note=note))
        if n in VIEW_FIX:
            views[-1].update(VIEW_FIX[n])
            views[-1]['eye_y'] = round(views[-1]['ground_y'] + eye, 1)
    gy = ground(AERIAL7['x'], AERIAL7['z'])
    views.append(dict(view_id='SV7', service='사용자 제공 항공 사진(드론 촬영으로 보임)', captured='', pano_id='', x=AERIAL7['x'], z=AERIAL7['z'],
                      position_conf='추정 (건물 4점에 맞춘 값, ±25 m. 사진 해상도 315x250)', ground_y=gy, ground_conf='관측 (VWorld 지형)',
                      eye_height_m=round(AERIAL7['eye_y'] - gy, 1), eye_height_conf='추정 (흥학관 지붕(26.3)보다 위, 호천관 지붕 높이쯤. ±10 m)', eye_y=AERIAL7['eye_y'],
                      heading_deg=AERIAL7['heading'], heading_conf='추정 (±12도)', pitch_up_deg=-15, pitch_conf='추정 (내려다봄, ±10도)',
                      codes=['B01_Heunghak', 'B02_Hocheon'], source=SRC[7],
                      source_file='MakeSchool_ref/streetview_user_2026-12-10/7_aerial_heunghak.png (저장소 밖, 사용자 제공. 복사·커밋하지 않음)',
                      fov_note='가로 시야 미확보(망원으로 보여 약 30~55도)', note=AERIAL7['note']))
    cv['views'] = views
    cv['meta']['updated'] = '2026-12-10'
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(cv, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print(len(views), 'views,', write_features(out, ground), 'features')


if __name__ == '__main__':
    main()
