"""Outdoor level changes on campus: stairs, ramps, steps at building entrances, deck stairs.

usage (repo root): python -I -X utf8 Reference/tools/build_outdoor_stairs.py <vw_grid.json, kept outside the repo> Reference
Writes outdoor_stairs.json and outdoor_stairs.md.
Sources, in order: OSM (highway=steps/ramp/incline; the raw file has only one steps way and no ramp/incline tags),
items already in environment.json, observed items (OBSERVED, official photos / aerial / road view on screen only),
and candidates computed from the VWorld terrain along OSM footways and at building entrances.
Unknown numbers are -1, unknown texts ''.
"""
import json
import math
import os
import sys
import xml.etree.ElementTree as ET

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from user_streetview import SRC as SV  # noqa: E402

GRID, OUT = sys.argv[1], sys.argv[2]
d = json.load(open(os.path.join(OUT, 'campus_local.json'), encoding='utf-8'))
env = json.load(open(os.path.join(OUT, 'environment.json'), encoding='utf-8'))
g = json.load(open(GRID))
DATUM = d['meta']['elevation_datum_m']
G = g['G']
ST = G['st']
NX = int((G['x1'] - G['x0']) // ST) + 1
NZ = int((G['z1'] - G['z0']) // ST) + 1
T = [int(v) / 10 for v in g['dtm'].split(',')]

CALC = '추정(높이차 계산)'
CALC_NOTE = 'VWorld 지형(DTM, 1.5 m 격자)을 OSM 보도선 위 1 m마다 읽은 값. 격자가 단을 뭉개므로 실제 계단 길이는 더 짧고 위치는 ±3 m'
STEP_H = 0.15  # assumed riser height for step_count estimates
SLOPE_MIN = 0.12  # steeper than this over 3 m (more than a 1:8 ramp) counts as a level change
RISE_MIN = 0.5


def ground(x, z):
    i, j = (x - G['x0']) / ST, (z - G['z0']) / ST
    if not (0 <= i < NX - 1 and 0 <= j < NZ - 1):
        return None
    a, b = int(i), int(j)
    u, v = i - a, j - b
    k = b * NX + a
    return (T[k] * (1 - u) + T[k + 1] * u) * (1 - v) + (T[k + NX] * (1 - u) + T[k + NX + 1] * u) * v - DATUM


def inside(x, z, r):
    c = False
    for a in range(len(r)):
        (x1, z1), (x2, z2) = r[a], r[a - 1]
        if (z1 > z) != (z2 > z) and x < (x2 - x1) * (z - z1) / (z2 - z1) + x1:
            c = not c
    return c


def ring(f):
    return [(p['x'], p['z']) for p in f]


campus = ring(next(a for a in d['areas'] if a['role'] == 'campus_boundary')['footprint'])
blds = [(b['code'], ring(b['footprint_corrected'])) for b in d['buildings'] if b.get('footprint_corrected')]


def in_building(x, z):
    return next((c for c, r in blds if inside(x, z, r)), '')


def P(x, z, y=None):
    y = ground(x, z) if y is None else y
    return dict(x=round(x, 1), y=round(y, 1) if y is not None else -1, z=round(z, 1))


def item(id, name, type, pts, source, conf, width=-1, width_conf='미확보', steps=-1, steps_conf='미확보', handrail='', handrail_conf='미확보',
         material='', material_conf='미확보', note='', pass_no=1, y_conf='관측 (VWorld 지형, 점 위치에서 읽음)', located=True):
    if len(pts) > 1 and -1 not in (pts[0]['y'], pts[-1]['y']) and pts[0]['y'] > pts[-1]['y']:
        pts = pts[::-1]  # low end first
    ys = [p['y'] for p in pts if p['y'] != -1]
    length = sum(math.dist((a['x'], a['z']), (b['x'], b['z'])) for a, b in zip(pts, pts[1:])) if pts else -1
    rise = round(max(ys) - min(ys), 1) if len(ys) > 1 else -1
    return dict(id=id, name=name, type=type, located=located, points=pts, width_m=width, width_conf=width_conf,
                low_y=round(min(ys), 1) if ys else -1, high_y=round(max(ys), 1) if ys else -1, y_conf=y_conf,
                rise_m=rise, length_m=round(length, 1) if pts else -1,
                slope=round(rise / length, 2) if pts and length > 0 and rise >= 0 else -1,
                step_count=steps, step_count_conf=steps_conf, handrail=handrail, handrail_conf=handrail_conf,
                material=material, material_conf=material_conf, source=source, conf=conf, note=note, pass_no=pass_no)


items = []

# ---- a. OSM: every highway=steps / ramp / incline way in the raw file ----
osm = ET.parse(os.path.join(OUT, 'raw', 'osm_map_20261202.osm')).getroot()
osm_steps = []
for w in osm.iter('way'):
    tags = {t.get('k'): t.get('v') for t in w.findall('tag')}
    if tags.get('highway') == 'steps' or 'ramp' in tags or 'incline' in tags or tags.get('highway') == 'ramp':
        osm_steps.append((w.get('id'), tags))
for s in env['stairs']:
    if s['id'].startswith('way/'):
        tags = next((t for i, t in osm_steps if 'way/' + i == s['id']), {})
        items.append(item(s['id'], s['name'], 'stairs', [P(p['x'], p['z'], p['y']) for p in s['points']], 'OSM ' + s['id'] + ' (highway=steps)', '관측 (OSM)',
                          note='OSM 태그: ' + ', '.join(f'{k}={v}' for k, v in tags.items()) + '. 높이는 지형 양 끝 값이라 계단 자체 높이와 다를 수 있음'))
assert len(osm_steps) == sum(1 for s in env['stairs'] if s['id'].startswith('way/')), 'OSM steps not all in environment.json'

# ---- already in environment.json (not OSM) ----
for s in env['stairs']:
    if not s['id'].startswith('way/'):
        items.append(item(s['id'], s['name'], 'stairs', [P(p['x'], p['z'], p['y']) for p in s['points']], 'environment.json ' + s['id'] + ', 로드뷰 A2·G1(comparison.md 5-2), ' + SV[2], '관측 (위치는 추정 ±3 m)',
                          width=7.0, width_conf='추정 (로드뷰 A2 시야각 약 20도, 거리 21 m 가정. 거리뷰 2에서도 5~7 m로 보임)',
                          steps=26, steps_conf='추정 (거리뷰 2에서 한 줄로 약 25단 보임 ±3, 오름 4.0 m / 0.15 = 27)',
                          material='화강석', material_conf='관측 (공식 사진, 거리뷰 2, 화면 인상)', handrail='난간벽 + 금속 손잡이', handrail_conf='관측 (거리뷰 2: 양쪽 흰 석재 난간벽, 왼쪽 벽 위 금속 손잡이)',
                          note=s['note'] + '. 위치: ' + s['xz_conf']))
for s in env['structures']:
    if s['id'] == 'structure/jideok_ramp':
        items.append(item('ramp/jideok_front', s['name'], 'stairs_or_ramp', [P(-27.0, -23.0, 12.4), P(-27.0, -26.5, 14.0)],
                          'environment.json ' + s['id'] + ', 공식 사진 ' + 'https://www.seoil.ac.kr/sites/seoil/atchmnfl/campusMap/temp_1705206128899100.jpg' + ', comparison.md 출입구 표(지덕관 북측)',
                          '관측 (공식 사진), 위치 추정 ±3 m', handrail='난간벽', handrail_conf='관측 (공식 사진: 흰 난간벽)', material='흰 도장 난간벽', material_conf='관측 (화면 인상)',
                          note=s['note'] + ' 문(1층 Y 14.0)이 앞 지면(12.3~12.5)보다 높음. 아래 점 = OSM 출입구 노드 근처 벽 앞 지면(comparison.md 12.3~12.5, OSM 노드 자리 지형은 10.7), 위 점 = N벽 쪽으로 3.5 m(추정). 경사로인지 계단인지 미확인', pass_no=2,
                          y_conf='아래 = 벽 앞 지면(comparison.md), 위 = 1층 바닥(campus_local)'))

# ---- b/c. observed on screen (official photos, aerial, road view). Notes in comparison.md / facades.md, plus the 2026-12-10 aerial check ----
PH = 'https://www.seoil.ac.kr/sites/seoil/atchmnfl/campusMap/'
SKY = '카카오맵 스카이뷰 레벨 0(8 px/m), 2026-12-10 화면으로만 봄(저장 안 함)'
OBSERVED = [
    item('obs/seoil_porch', '서일관 북쪽 현관 포치 앞 계단', 'stairs', [P(14.4, -31.0), P(14.4, -33.5, 14.2)],
         '공식 사진 ' + PH + 'temp_1705206085339100.jpg, comparison.md 출입구 표(B04 포치 바닥 14.2, 앞마당 13.0)', '관측 (공식 사진), 위치 추정 ±2 m',
         width=8.0, width_conf='추정 (포치 폭 x 9~20 m 중 사진에서 계단이 덮는 폭)', steps=round(1.2 / STEP_H), steps_conf=f'추정 (오름 약 1.2 m, 단 높이 {STEP_H} m 가정)',
         material='석재', material_conf='관측 (화면 인상)', note='포치 바닥 Y 14.2(VWorld 포치 매스), 앞마당 지형. 계단 방향은 북쪽으로 내려감(추정)', pass_no=2,
         y_conf='아래 = 지형, 위 = 포치 바닥(VWorld 3D)'),
    item('obs/jideok_south_plaza', '지덕관 둥근 남쪽 끝 아래 곡선 계단 광장', 'stairs', [P(-33.2, -79.2), P(-31.0, -84.0)],
         '항공사진(comparison.md B05 제안 8, 출입구 표 지덕관 남측), environment.json wall/jideok_south', '관측 (항공사진), 위치 추정 ±3 m',
         steps=-1, steps_conf='미확보 (곡선이라 단 수를 세지 않음)', note='곡선 계단. 높이차 3.0~4.6 m(wall/jideok_south 지형 차). 위쪽이 남쪽(도서관 쪽). 중심선은 두 점으로 줄인 것', pass_no=2),
    item('obs/hocheon_se_deck', '호천관 남동쪽 광장 곡선 계단(데크)', 'deck_stairs', [P(55.0, 92.0), P(55.0, 85.0)],
         '항공사진(comparison.md 호천관 남동쪽 날개 = 건물 아님), 공식 사진 ' + PH + 'temp_1705206164519100.jpg(동쪽 끝 외부 계단·연결 다리)', '관측 (항공사진·공식 사진), 위치 추정 ±3 m',
         note='OSM 남동쪽 날개(B02 #279, hold) 자리의 밝은 포장 광장과 곡선 계단. 흥학관 쪽 데크와 연결 다리(structure/hocheon_bridge)로 이어짐. 높이는 지형 값이라 데크 높이와 다를 수 있음', pass_no=2),
    item('obs/pitch_nw_corner_stairs', '운동장 북서 모서리(흥학관 남서 모서리 옆) 직선 계단', 'stairs', [P(0.7, 47.2, -1), P(4.4, 53.1, -1)],
         '카카오맵 스카이뷰 2026-12-14 화면(저장 안 함). 사용자 제공 거리뷰 1·항공 사진 7과 대조', '관측 (스카이뷰에서 디딤판 줄무늬가 보이는 직선 계단), 위치 추정 ±4 m',
         width=3.0, width_conf='추정 (스카이뷰, ±1 m)', steps=-1, steps_conf='미확보 (줄무늬 12~14개가 보이나 해상도로 단 수를 셀 수 없음)',
         note='아래 끝은 정문 남쪽 차로 동쪽의 낮은 띠(도로 높이 보도, 그늘), 위 끝은 흥학관 남서 모서리 옆, 운동장 둘레 밝은 포장 띠의 북서 끝. 길이 약 7 m(±2)라 한 번에 12 m(도로 0.3 -> 운동장 12.0)를 오를 수 없음: '
              '도로에서 중간 높이(VWorld 지형이 이 자리에서 1.4~4.2로 읽힘, 흥학관 B1 4.4 근처)까지 오르는 계단이거나, 운동장 쪽에서 내려가는 계단의 일부로 봄. 어느 쪽인지와 양 끝 높이는 미확보. '
              '거리뷰 1(북쪽에서 남쪽을 봄)에서는 흥학관 W면과 루버 벽 매스 사이에 가려 보이지 않음',
         pass_no=3, y_conf='미확보 (양 끝 높이를 근거로 정할 수 없음)'),
    item('sv/1_side_ramp', '정문 남쪽 차로 서쪽 보행 경사로', 'ramp', [P(-4.0, 47.0), P(-13.5, 26.5, -1)],
         SV[1], '관측 (거리뷰 1), 위치 추정 ±5 m', width=3.0, width_conf='추정 (사진: 차로의 절반쯤)',
         handrail='없음(연석)', handrail_conf='관측 (사진에서 난간 안 보임)', material='밝은 회색 보도블록', material_conf='관측 (화면 인상)',
         note='차로 오른쪽(서쪽)에 나란히 오르는 보도. 바깥쪽은 돌을 쌓은 사면. 계단은 보이지 않음(1차 커밋 sv/1_gate_stairs를 고침). 위 끝 높이 미확보', pass_no=2),
    item('sv/1_driveway', '정문 남쪽 차량 경사 진입로(차단기 뒤)', 'ramp', [P(-9.5, 44.5, 0.5), P(-11.6, 38.0, 1.6), P(-13.2, 32.5, 2.4), P(-13.2, 25.0, 2.9), P(-24.1, 14.7, 4.8)],
         SV[1] + ', OSM way/1416050578 선(태그는 footway)', '관측 (거리뷰 1), 위치 OSM ±3 m', width=6.0, width_conf='추정 (거리뷰 1: 차로 1개 + 보도 폭)',
         material='아스팔트·보도블록', material_conf='관측 (화면 인상)',
         note='2026-12-14 선을 고침: 이전 선(-2.1, 42.8) -> (-11.6, 22.0)은 낮은 보도(Y 0.3) 위를 지나 기울기가 안 나왔음. VWorld 원 격자에서 x 약 -10 서쪽의 높은 띠를 따라 다시 그림. '
              '같은 날 두 번째 고침: 선을 중심선으로 보고 옹벽 wall/driveway_east에서 서쪽으로 약 3 m(차로 폭 6 m의 절반) 떨어지게 옮김(북쪽 끝이 벽 동쪽 낮은 쪽에 걸리던 것). '
              '구간 기울기: 아래 (-9.5, 44.5) 0.5 -> (-13.2, 32.5) 2.4 약 0.15, 가운데 -> (-13.2, 25.0) 2.9 약 0.07, 위 -> (-24.1, 14.7) 4.8 약 0.12. Y는 VWorld 지형. 동쪽 변은 옹벽 environment.json wall/driveway_east(위에 난간벽). '
              '이동식 차단 펜스 뒤에서 남쪽으로 오르는 차로(블록 포장). 왼쪽(동쪽)에 난간벽이 있고 그 너머는 흥학관 쪽 낮은 보도. 차로 접근 경로. 지형 격자로는 z 23 근처까지 거의 평탄하게 나오므로 실제 기울기는 사진보다 작게 읽힘', pass_no=1),
    item('sv/3_pilotis_stairs', '누리관 필로티 통로 동쪽 계단', 'stairs', [P(-50.5, -71.5, 11.2), P(-47.0, -66.5, 12.9)],
         SV[3], '관측 (거리뷰 3), 위치 추정 ±5 m', width=3.0, width_conf='추정 (사진: 2~3명이 나란히 오름)', steps=14, steps_conf='추정 (사진에서 보이는 단 약 14, ±3)',
         handrail='금속 손잡이', handrail_conf='관측 (가운데·양옆 금속 손잡이)', material='석재 디딤판', material_conf='관측 (화면 인상)',
         note='필로티 통로 입구 오른쪽(동쪽)에서 북동쪽으로 오름. 아래 끝은 통로 붉은 벽돌 바닥(거리뷰 3). 위 끝은 소나무 화단이 있는 위 단(environment.json raised_terraces terrace/nuri_east). 거리뷰 4의 누리관 옆 계단(sv/4_nuri_side_stairs)과는 다른 계단: 그 계단은 86길에서 통로 입구까지, 이 계단은 통로에서 동쪽 위 단까지(2026-12-14 판정). 2026-12-14 위치 고침: 이전 (-62.5, -74) -> (-57, -69)는 모델 외곽선 기준이라 누리관 안에 들어감. VWorld DSM에서 누리관 동쪽 끝(z -71에서 x 약 -55)과 지덕관 사이 빈 띠로 옮기고 위 끝을 위 단 서쪽 변에 둠(±3 m)', pass_no=1,
         y_conf='아래 = 통로 동쪽 띠 지형(VWorld 11.1~11.4, 통로 바닥 11.3과 같은 면), 위 = environment.json raised_terraces terrace/nuri_east top_y 12.9(2026-12-14: 단 수로 잡았던 13.4에서 고침. 14단 x 0.15 = 2.1보다 낮아 실제 단은 약 11~12단 또는 단 높이 약 0.12 m)'),
    item('sv/4_nuri_side_stairs', '누리관 남쪽 길가 계단(다이아몬드 무늬 석판 옆)', 'stairs', [P(-67.5, -75.5), P(-67.0, -72.5, round(ground(-67.5, -75.5) + 1.2, 1))],
         SV[4] + ', facades.md 누리관 S면(로드뷰)', '관측 (거리뷰 4, 이전 로드뷰), 위치 추정 ±5 m', width=3.0, width_conf='추정 (사진)',
         steps=8, steps_conf='추정 (사진에서 보이는 단 약 8, ±2)', handrail='금속 손잡이', handrail_conf='관측 (계단 오른쪽 금속 손잡이)',
         material='석재', material_conf='관측 (화면 인상)',
         note='86길 끝 북쪽 길가에서 누리관 탑 아래(필로티 통로 입구) 쪽으로 오르는 계단. 옆에 다이아몬드 무늬 석판(사인 벽). 이전 obs/nuri_south(좌표 없음)를 대신함. 위 끝 = 필로티 통로 남쪽 바닥(campus_local B06_Nuri#77 pilotis.floor_y_south 11.3). 거리뷰 4에서 계단 위 통로 너머로 동쪽 계단(sv/3_pilotis_stairs)이 보임', pass_no=1,
         y_conf='아래 = 지형, 위 = 단 수로 추정'),
]
items += OBSERVED

# ---- d. terrain steps along OSM footways / paths inside the campus ----
cand = []
for ln in d['lines']:
    if ln['kind'] not in ('footway', 'path', 'steps'):
        continue
    pts = ln['points']
    samp = []
    for a, b in zip(pts, pts[1:]):
        n = max(1, math.ceil(math.dist((a['x'], a['z']), (b['x'], b['z']))))
        samp += [(a['x'] + (b['x'] - a['x']) * t / n, a['z'] + (b['z'] - a['z']) * t / n) for t in range(n)]
    samp.append((pts[-1]['x'], pts[-1]['z']))
    s_acc = [0.0]
    for p, q in zip(samp, samp[1:]):
        s_acc.append(s_acc[-1] + math.dist(p, q))
    ys = [ground(x, z) for x, z in samp]
    ok = [y is not None and inside(x, z, campus) and not in_building(x, z) for (x, z), y in zip(samp, ys)]
    # local slope over +-1.5 m
    steep = [False] * len(samp)
    for i in range(len(samp)):
        j0 = max(0, i - 2)
        j1 = min(len(samp) - 1, i + 2)
        while j0 < i and s_acc[i] - s_acc[j0] > 1.5:
            j0 += 1
        while j1 > i and s_acc[j1] - s_acc[i] > 1.5:
            j1 -= 1
        if ok[i] and ok[j0] and ok[j1] and s_acc[j1] > s_acc[j0]:
            steep[i] = abs(ys[j1] - ys[j0]) / (s_acc[j1] - s_acc[j0]) >= SLOPE_MIN
    i = 0
    while i < len(samp):
        if not steep[i]:
            i += 1
            continue
        j = i
        while j + 1 < len(samp) and steep[j + 1]:
            j += 1
        a, b = max(0, i - 1), min(len(samp) - 1, j + 1)
        rise = abs(ys[b] - ys[a])
        length = s_acc[b] - s_acc[a]
        if rise >= RISE_MIN and length <= 40:
            cand.append((ln['osm_id'], ln['kind'], samp[a], ys[a], samp[b], ys[b], rise, length))
        i = j + 1

n = 0
for osm_id, kind, (x0, z0), y0, (x1, z1), y1, rise, length in cand:
    if any(math.dist((x0, z0), (p['x'], p['z'])) < 4 or math.dist((x1, z1), (p['x'], p['z'])) < 4 for it in items for p in it['points']):
        continue  # already covered by an OSM / observed item
    n += 1
    slope = rise / length
    lo, hi = ((x0, z0, y0), (x1, z1, y1)) if y0 <= y1 else ((x1, z1, y1), (x0, z0, y0))
    t = 'stairs' if slope >= 0.25 else 'stairs_or_ramp'
    items.append(item(f'calc/{n:02d}', f'{osm_id} {kind} 위 높이차 구간', t, [P(*lo[:2], lo[2]), P(*hi[:2], hi[2])],
                      f'OSM {osm_id} 선 + VWorld 지형', CALC, steps=round(rise / STEP_H) if t == 'stairs' else -1,
                      steps_conf=f'추정 (단 높이 {STEP_H} m 가정)' if t == 'stairs' else '미확보 (경사로일 수 있음)',
                      note=f'평균 기울기 {slope:.2f} ({"계단으로 봄" if t == "stairs" else "1:4보다 완만해 경사로일 수도 있음"}). ' + CALC_NOTE,
                      y_conf='관측 계산 (VWorld 지형)'))

# ---- d2. building entrances whose floor level is off the terrain ----
ENT = []
for b in d['buildings']:
    fh, gf = b.get('floor_height_m') or 0, b.get('ground_floor_y')
    if not fh or gf is None:
        continue
    levels = [gf + k * (b.get('basement_floor_height_m') or fh) for k in range(-(b.get('floors_below') or 0), 0)] + [gf + k * fh for k in range(0, (b.get('floors_above') or 0))]
    for e in b.get('entrances', []):
        if 'x' not in e:
            continue
        y = ground(e['x'], e['z'])
        if y is None:
            continue
        lv = min(levels, key=lambda v: abs(v - y))
        diff = lv - y
        if RISE_MIN <= abs(diff) <= 3.0:
            ENT.append((b['code'], e, y, lv, diff))
for k, (code, e, y, lv, diff) in enumerate(ENT, 1):
    if any(math.dist((e['x'], e['z']), (p['x'], p['z'])) < 4 for it in items for p in it['points']):
        continue
    items.append(item(f'entrance/{k:02d}', f'{code} 출입구 앞 단차', 'entrance_steps_or_ramp',
                      [P(e['x'], e['z'], y), P(e['x'], e['z'], lv)], f"{e.get('source', '')} + VWorld 지형 + campus_local 층 높이", CALC,
                      steps=round(abs(diff) / STEP_H), steps_conf=f'추정 (단 높이 {STEP_H} m 가정, 경사로면 해당 없음)',
                      note=f"출입구 점의 지형 Y {y:.1f}와 가장 가까운 층 바닥 Y {lv:.1f}의 차 {diff:+.1f} m. 출입구 앞에 계단이나 경사로가 있을 것으로 봄. "
                           f"벽 가까이 지형 격자가 건물과 섞일 수 있어 차이가 과장될 수 있음. 출입구 메모: {e.get('note', '')}",
                      y_conf='관측 계산 (아래 = 지형, 위 = 층 바닥)'))

counts = {'관측': 0, '추정': 0, '추정(높이차 계산)': 0}
for it in items:
    it['conf_class'] = '추정(높이차 계산)' if it['conf'] == CALC else ('관측' if it['conf'].startswith('관측') else '추정')
    counts[it['conf_class']] += 1
data = dict(meta=dict(updated='2026-12-10', axes='x 동, z 북, Y = 해발 - 40.0', units='m',
                      sources='a. OSM raw/osm_map_20261202.osm 재검토: highway=steps 1개(way/1416050581), ramp·incline 태그 0개. '
                              'b·c. 공식 사진·항공사진·로드뷰 화면 대조(보기만, 저장 안 함). d. VWorld 지형으로 계산한 후보',
                      calc_rule=f'OSM footway/path를 1 m마다 지형 Y로 읽어 3 m 구간 기울기가 {SLOPE_MIN} 이상인 연속 구간 중 오르내림이 {RISE_MIN} m 이상인 것. '
                                f'기울기 0.25 이상은 stairs, 그 아래는 stairs_or_ramp. 건물 외곽선 안과 캠퍼스 밖은 뺌. 이미 있는 항목에서 4 m 안이면 뺌. '
                                f'출입구 후보: 출입구 점 지형과 가장 가까운 층 바닥의 차가 {RISE_MIN}~3 m',
                      fields='points = 중심선(아래 끝 → 위 끝), y = 그 점의 높이. width_m·handrail·material은 관측이 없으면 비움(-1, ""). '
                             'type: stairs, ramp, stairs_or_ramp(구분 못 함), entrance_steps_or_ramp, deck_stairs. pass_no: 1 = OSM·계산, 2 = 화면 대조. '
                             'conf_class: 관측(사진·항공·로드뷰·OSM에서 계단이 보임, 위치는 따로 적음) / 추정 / 추정(높이차 계산). located=false는 좌표가 없어 생성 불가',
                      counts=counts),
            items=items)
with open(os.path.join(OUT, 'outdoor_stairs.json'), 'w', encoding='utf-8', newline='\n') as f:
    json.dump(data, f, ensure_ascii=False, indent=1)
    f.write('\n')

md = ['# 옥외 계단·경사로·단차 (2026-12-10)', '', data['meta']['sources'] + '.', '', '계산 규칙: ' + data['meta']['calc_rule'] + '.', '',
      '좌표는 로컬(x 동, z 북), Y = 해발 - 40.0. 계산 후보는 위치 ±3 m이고, 실제로 계단인지 경사로인지 화면으로 확인하지 않은 것입니다.', '',
      '| id | 이름 | 종류 | 아래→위 (x, z) | 아래 Y | 위 Y | 오름 m | 길이 m | 단 수 | 난간 | 재질 | conf |', '|---|---|---|---|---|---|---|---|---|---|---|---|']
for it in items:
    pts = it['points']
    xz = f"({pts[0]['x']}, {pts[0]['z']}) → ({pts[-1]['x']}, {pts[-1]['z']})" if pts else '미확보'
    md.append(f"| {it['id']} | {it['name']} | {it['type']} | {xz} | {it['low_y']} | {it['high_y']} | {it['rise_m']} | {it['length_m']} | "
              f"{it['step_count']} | {it['handrail']} | {it['material']} | {it['conf']} |")
md += ['', '메모:', ''] + [f"- {it['id']}: {it['note']}" for it in items if it['note']]
with open(os.path.join(OUT, 'outdoor_stairs.md'), 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(md) + '\n')
print(len(items), counts)
