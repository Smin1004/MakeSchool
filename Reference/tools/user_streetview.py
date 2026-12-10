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
       3: '사용자 제공 거리뷰 3(2026-03 촬영)', 4: '사용자 제공 거리뷰 4(2026-06 촬영)'}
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
    3: (-65.0, -74.8, 25, 2.0, '2026-03', ['B06_Nuri', 'B05_Jideok'],
        '용마산로86길 끝에서 누리관 필로티 통로(OSM 보도 way/1416050568)로 들어가는 자리. 미니맵에서 거리뷰 4보다 동쪽 약 20 m, 남쪽 약 7~10 m. 화면 오른쪽 석재·파란 유리 건물이 누리관인지 배양관인지 확정 못 함(위치·방위 신뢰 낮음). 위 왼쪽은 누리관 필로티(짙은 회색 석재 천장, 둥근 기둥), 오른쪽은 석재 + 파란 틀 유리 벽과 북동쪽으로 오르는 계단, 뒤 가운데는 지덕관 서쪽 면. 도보 촬영으로 보여 눈높이를 낮게 둠'),
    4: (-87.0, -67.6, 105, 2.4, '2026-06', ['B06_Nuri', 'B08_Baeyang', 'B05_Jideok'],
        '용마산로86길에서 동쪽(캠퍼스 후문 쪽)을 봄. 방위는 나침반(약 100도)과 길 소실점(86길 방향 112도가 화면 약 7도 오른쪽)으로 105도(2026-12-11 수정). 왼쪽 누리관 서남쪽 유리 매스와 흰 둥근 기둥, 가운데 "누리관" 글자가 있는 짙은 회색 탑과 다이아몬드 무늬 석판 옆 계단, 오른쪽 "배양관" 글자의 석재 건물, 길 끝 현수막 달린 문틀, 왼쪽 길가 볼라드형 금속 난간. 오른쪽 앞은 캠퍼스 밖 건물'),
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
    ('feature/glass_bridge', '대계단 위 유리 연결 브리지', 'bridge', [2], True, [(44.5, 82.0), (44.5, 66.0)],
     dict(top_y=-1, top_y_conf='미확보'),
     '기존 값 사용 (environment.json structure/hocheon_bridge, 항공사진 ±2 m)', ['environment.json structure/hocheon_bridge'],
     '거리뷰 2에서 대계단 위 끝 너머로 보임(시선 방위 약 103도). 호천관 저층 유리 상자에서 흥학관 쪽으로 건너는 유리 커튼월 통로. 새 위치를 재지 않았고, 기존 structure/hocheon_bridge와 같은 것으로 판단(추정)'),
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
                          xz_conf=xz_conf, **size, refs=refs, source=' + '.join(SRC[n] for n in photos),
                          source_views=['SV%d' % n for n in photos], note=note))
    meta = dict(created='2026-12-11', coords='campus_local.json과 같음 (+X 동, +Z 북, Y = 표고 - 40.0)',
                source='사용자 제공 네이버 거리뷰 캡처 4장(저장소 밖, 복사·커밋하지 않음). 촬영 위치는 compare_views.json SV1~SV4',
                rule='사람·차량은 기록하지 않음. 크기를 잴 근거가 없으면 -1. 위치는 시선 방위와 모델 벽·OSM 선의 교점으로 잡은 추정값',
                tool='Reference/tools/user_streetview.py', counts=dict(located=sum(i['located'] for i in items), not_located=sum(not i['located'] for i in items)))
    with open(os.path.join(out, 'streetview_features.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(dict(meta=meta, items=items), f, ensure_ascii=False, indent=1)
        f.write('\n')
    md = ['# 사용자 제공 거리뷰 요소 (2026-12-11)', '',
          '사용자가 준 네이버 거리뷰 캡처 4장(저장소 밖)에서 읽은 요소입니다. 사진은 저장소에 넣지 않았습니다. 촬영 위치·방위는 `compare_views.json`의 SV1~SV4입니다.',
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
           '- 거리뷰 1의 차로 옆 보행로는 계단이 아니라 경사로입니다(1차 커밋의 sv/1_gate_stairs를 sv/1_side_ramp로 고침).', '']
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
    cv['views'] = views
    cv['meta']['updated'] = '2026-12-10'
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(cv, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print(len(views), 'views,', write_features(out, ground), 'features')


if __name__ == '__main__':
    main()
