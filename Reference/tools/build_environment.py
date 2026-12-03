"""Write Reference/environment.json (P4 input). OFFLINE: terrain heights come from an already collected grid.

usage (repo root): python -I -X utf8 Reference/tools/build_environment.py <vw_grid.json, kept outside the repo> Reference
Positions come from OSM, heights from the VWorld terrain samples. Unknown numbers are -1, unknown texts ''.
"""
import sys, json, math
from collections import defaultdict

d = json.load(open(f'{sys.argv[2]}/campus_local.json', encoding='utf-8'))
g = json.load(open(sys.argv[1]))
DATUM = d['meta']['elevation_datum_m']
G = g['G']
ST = G['st']
NX = int((G['x1'] - G['x0']) // ST) + 1
NZ = int((G['z1'] - G['z0']) // ST) + 1
T = [int(v) / 10 for v in g['dtm'].split(',')]
Y_CONF = '관측 (VWorld 지형, OSM 점 위치에서 읽음)'
XZ_CONF = 'OSM'


def ground(x, z):
    """Terrain Y (bilinear) or None outside the sampled area."""
    i, j = (x - G['x0']) / ST, (z - G['z0']) / ST
    if not (0 <= i < NX - 1 and 0 <= j < NZ - 1):
        return None
    a, b = int(i), int(j)
    u, v = i - a, j - b
    k = b * NX + a
    return round((T[k] * (1 - u) + T[k + 1] * u) * (1 - v) + (T[k + NX] * (1 - u) + T[k + NX + 1] * u) * v - DATUM, 1) + 0.0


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
bld = [(b['code'], ring(b['footprint_corrected'])) for b in d['buildings'] if b.get('footprint_corrected')]


def line(pts, step=8.0):
    """OSM vertices plus intermediate points every <= step m, each with the terrain height; outside the sampled area: dropped."""
    out, cut = [], False
    for a, b in zip(pts, pts[1:]):
        n = max(1, math.ceil(math.dist((a['x'], a['z']), (b['x'], b['z'])) / step))
        for t in range(n):
            x, z = a['x'] + (b['x'] - a['x']) * t / n, a['z'] + (b['z'] - a['z']) * t / n
            out.append((x, z))
    out.append((pts[-1]['x'], pts[-1]['z']))
    res = []
    for x, z in out:
        y = ground(x, z)
        if y is None:
            cut = True
        else:
            res.append(dict(x=round(x, 2), y=y, z=round(z, 2)))
    return res, cut


roads, paths, stairs = [], [], []
for l in d['lines']:
    p, cut = line(l['points'])
    if len(p) < 2:
        continue
    frac = sum(inside(q['x'], q['z'], campus) for q in p) / len(p)
    e = dict(osm_id=l['osm_id'], kind=l['kind'], name=l['name'], zone='campus' if frac >= 0.5 else 'outside',
             clipped=cut, oneway=l['tags'].get('oneway') == 'yes', crossing=l['tags'].get('footway') == 'crossing', points=p, xz_conf=XZ_CONF, y_conf=Y_CONF,
             width_m=-1, width_conf='미확보', surface='', surface_conf='미확보', note='')
    if l['osm_id'] == 'way/1235287658':
        e['note'] = '이웃 아파트 주차장 통로'
    if l['kind'] == 'steps':
        stairs.append(dict(id=l['osm_id'], name='흥학관 북동쪽 계단', points=p, width_m=-1, rise_m=round(abs(p[-1]['y'] - p[0]['y']), 1), step_count=-1,
                           xz_conf=XZ_CONF, y_conf=Y_CONF, rise_conf='관측 계산 (지형 양 끝 차. 계단 자체를 잰 값 아님)', width_conf='미확보', step_count_conf='미확보', note=''))
    elif l['kind'] in ('footway', 'path'):
        paths.append(e)
    else:
        roads.append(e)
grand = next(p for p in paths if p['osm_id'] == 'way/1416050580')
up = [q for q in grand['points'] if q['x'] <= 31]
stairs.append(dict(id='stairs/grand', name='흥학관·호천관 사이 대계단', points=up, width_m=-1, rise_m=round(max(q['y'] for q in up) - up[0]['y'], 1), step_count=-1,
                   xz_conf='추정 (OSM 보도 way/1416050580 앞부분을 대계단으로 판단: 로드뷰·공식 사진의 위치와 지형이 급히 오르는 구간이 겹침)', y_conf=Y_CONF,
                   rise_conf='관측 계산 (지형 양 끝 차. 계단 자체를 잰 값 아님)', width_conf='미확보', step_count_conf='미확보', note='공식 사진에서 여러 단으로 나뉜 넓은 화강석 계단과 낮은 난간벽이 보임'))

# steep terrain: 8 m tiles of cells with slope >= 0.8 (about 39 degrees); drop measured across +-4.5 m along the gradient
tile = defaultdict(list)
for k in range(NX * NZ):
    i, j = k % NX, k // NX
    if 0 < i < NX - 1 and 0 < j < NZ - 1:
        gx, gz = (T[k + 1] - T[k - 1]) / (2 * ST), (T[k + NX] - T[k - NX]) / (2 * ST)
        if math.hypot(gx, gz) >= 0.8:
            tile[(i * ST // 8, j * ST // 8)].append((G['x0'] + i * ST, G['z0'] + j * ST, gx, gz))
edges = []
for c in tile.values():
    if len(c) < 4:
        continue
    x, z, gx, gz = (sum(q[n] for q in c) / len(c) for n in range(4))
    m = math.hypot(gx, gz)
    if m < 0.5:
        continue
    near = any(inside(x + dx, z + dz, campus) for dx in (-10, 0, 10) for dz in (-10, 0, 10))
    lo, hi = ground(x - 4.5 * gx / m, z - 4.5 * gz / m), ground(x + 4.5 * gx / m, z + 4.5 * gz / m)
    if not near or lo is None or hi is None or hi - lo < 2:
        continue
    edges.append(dict(x=round(x, 1), z=round(z, 1), low_y=lo, high_y=hi, drop_m=round(hi - lo, 1), downhill_azimuth_deg=round(math.degrees(math.atan2(-gx, -gz)) % 360),
                      under_building=next((code for code, r in bld if inside(x, z, r)), ''), zone='campus' if inside(x, z, campus) else 'outside'))
edges.sort(key=lambda e: (e['z'], e['x']))

pitch = next(a for a in d['areas'] if a['name'] == '대운동장')
py = sorted(v for v in (ground(p['x'], p['z']) for p in pitch['footprint']) if v is not None)
inner = [ground(G['x0'] + i * ST, G['z0'] + j * ST) for i in range(NX - 1) for j in range(NZ - 1) if inside(G['x0'] + i * ST, G['z0'] + j * ST, ring(pitch['footprint']))]
env = dict(
    meta=dict(updated='2026-12-03', elevation_datum_m=DATUM, y_definition=f'Y = 해발 - {DATUM}', unknown='숫자 -1(폭, 단 수, 높이, 대수), 빈 문자열, conf "미확보" = 모르는 값. located=false인 항목은 좌표가 없음. 좌표의 음수는 정상 값',
              sources='위치: OpenStreetMap (c) OpenStreetMap contributors, ODbL 1.0. 높이: VWorld 지형(2026-12-02에 받은 1.5 m 간격 표본, 실제 지형 해상도는 더 거칠 수 있음)',
              accuracy='OSM 선의 평면 위치 오차는 모름(건물 중심은 VWorld와 0.3~2.8 m 차이). 급경사 위치는 지형 해상도 때문에 수 m 번질 수 있음',
              sampled_area=dict(x0=G['x0'], x1=G['x1'], z0=G['z0'], z1=G['z1'], note='이 밖의 선은 잘라냄(clipped=true)')),
    boundary=dict(osm_id='way/416825608', points=[dict(x=x, z=z) for x, z in campus], conf='OSM. 실제 담장 위치는 미확보'),
    pitch=dict(osm_id=pitch['osm_id'], name='대운동장', footprint=pitch['footprint'], footprint_conf=XZ_CONF, area_m2=pitch['area_m2'],
               y=sorted(inner)[len(inner) // 2], y_min=min(inner), y_max=max(inner), y_conf='관측 (안쪽 지형 중앙값·최소·최대)',
               surface='잔디', surface_conf='관측 (세종관 공식 사진의 잔디마당. 2026-01 위성사진은 겨울이라 갈색)', track='', track_conf='미확보. 둘레 보도(way/1416050573)는 OSM에 있음. 육상 트랙 여부는 미확인',
               below='운동장 아래 지하 주차장 109면(대학저널 2019-12). 범위와 깊이는 미확보'),
    roads=roads, paths=paths, stairs=stairs,
    slope_edges=edges, slope_edges_note='급한 지형을 8 m 칸마다 한 점으로 나타냄. 옹벽·사면·건물로 가려진 단차를 구분하지 못함(구분 미확보). low_y/high_y는 경사 방향 앞뒤 4.5 m 지점의 지형 Y라 실제 단차보다 작을 수 있음. under_building이 있으면 건물이 덮은 단차',
    walls=[dict(id='wall/86gil', name='용마산로86길 쪽 콘크리트 옹벽', located=False, height_m=-1, height_conf='미확보', material='콘크리트, 위에 난간', material_conf='관측 (로드뷰 2026-07)',
                xz_conf='미확보 (로드뷰 촬영 지점을 좌표로 재지 않음. 배양관 북서쪽 86길 끝 부근)', note='안쪽 높은 단에 아이보리색 건물(배양관으로 추정)')],
    structures=[
        dict(id='structure/hocheon_bridge', name='호천관 남쪽 연결 다리', mass_status='hold', located=True, x=44.5, z=74.0, x0=43.0, z0=82.0, x1=45.5, z1=66.0, width_m=5.0, top_y=-1, xz_conf='추정 (항공사진, ±2 m. B02 #279와는 다른 구조물)', width_conf='추정 (항공사진)', top_y_conf='미확보 (VWorld 3 m 이상 칸에 없음)', note='호천관 남동쪽에서 흥학관 쪽 데크로 이어지는 다리. 항공사진과 로드뷰에서 보임. 생성하지 않음'),
        dict(id='structure/pitch_west_louver', name='운동장 서쪽 세로 루버 벽 매스', mass_status='hold', located=False, top_y=-1, xz_conf='미확보 (흥학관 남쪽에서 동아리관 쪽으로 이어짐)', top_y_conf='미확보', note='로드뷰 A2·A3에서 보임. 크기 미확보, 생성하지 않음'),
        dict(id='structure/blue_roof', name='누리관 북쪽 하늘색 지붕 건물', mass_status='hold', located=True, x=-59.0, z=-13.0, top_y=-1, xz_conf='추정 (항공사진, ±2 m)', top_y_conf='미확보', note='공식 사진의 하늘색 금속 지붕 부속물과 같은 것으로 보임(추정). 생성하지 않음'),
        dict(id='structure/seoil_porch', name='서일관 북쪽 현관 포치', located=True, x=14.2, z=-35.9, top_y=round(57.7 - DATUM, 1), xz_conf='관측 계산 (VWorld의 낮은 매스 중심)', top_y_conf='관측 (VWorld 3D)', note='공식 사진의 중앙 포치와 같은 것으로 판단(추정)'),
        dict(id='structure/unknown_63', name='배양관·도서관 사이 낮은 구조물', located=True, x=-18.2, z=-102.2, top_y=round(63.0 - DATUM, 1), xz_conf='관측 (VWorld 3D)', top_y_conf='관측 (VWorld 3D)', note='지형보다 약 3.6 m 높음. 정체 미확인. 도서관 사진의 경사로 또는 덮개 구조일 수 있음'),
        dict(id='structure/jideok_ramp', name='지덕관 현관 앞 경사로 또는 계단', located=False, top_y=-1, xz_conf='미확보', top_y_conf='미확보', note='공식 사진: 흰 난간벽.')],
    gate=dict(code='B10_MainGate', x=1.6, z=80.5, y=ground(1.6, 80.5), xz_conf='확정 (학교 캠퍼스맵 마커)', y_conf=Y_CONF, facing='', facing_conf='미확보',
              parts=['노란 연석의 중앙 섬', '차단기 달린 기둥 2개', '오른쪽에 기둥형 기기 1개', '노란 점토색 포장', '흰 화살표 노면 표시'], parts_conf='관측 (공식 정문 사진, 로드뷰 2026-07). 각 부품의 좌표·치수는 미확보',
              info_window='B11 건물 1층 모서리의 "안내" 창구', info_window_conf='관측 (공식 정문 사진, 로드뷰)'),
    parking=[dict(name='흥학관·운동장 지하 주차장', entrance='흥학관 서쪽에 차량 출구("OUT") 개구부', capacity=-1, located=False, conf='위치 관측(좌표 미확보). 보도된 수: 운동장 지하 109면, 흥학관 포함 172대'),
             dict(name='호천관 지하 주차장', entrance='1층 출입구(24.6, 105.0)를 바라볼 때 왼쪽 램프', capacity=-1, located=False, conf='관측 (로드뷰, 좌표 미확보)'),
             dict(name='지상 주차 구획', entrance='', capacity=-1, located=False, conf='미확보. 안내도 그림에 구획이 있으나 좌표로 옮기지 않음')],
    trees=[], trees_conf='미확보. OSM에 수목이 없고, 위성사진은 위치 오차(약 8.5 m)가 커서 나무 좌표를 뽑지 않음',
    tree_notes=['배양관 현관 양옆에 소나무류와 침엽수 (공식 사진)', '호천관 출입구 앞 화단에 소나무 여러 그루와 자연석 (로드뷰)', '세종관 앞 잔디 가장자리에 작은 나무들 (공식 사진)', '캠퍼스 동쪽·남쪽은 숲 (위성사진)'])
json.dump(env, open(f'{sys.argv[2]}/environment.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('roads', len(roads), 'paths', len(paths), 'in campus', sum(e['zone'] == 'campus' for e in roads + paths), 'edges', len(edges), 'of which under building', sum(bool(e['under_building']) for e in edges))
print('pitch y', env['pitch']['y'], env['pitch']['y_min'], env['pitch']['y_max'], 'gate y', env['gate']['y'])
for q in stairs:
    print(q['name'], 'rise', q['rise_m'], q['points'][0], q['points'][-1])
print('max drops', sorted(((e['drop_m'], e['x'], e['z'], e['under_building'], e['zone']) for e in edges), reverse=True)[:12])
