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
    if l['osm_id'] == 'way/239719824':          # user street view 4 (2026-06) + Kakao aerial screen 2026-12-11
        e.update(width_m=9.0, width_conf='추정 (카카오 항공 화면 2026-12-11에서 양쪽 연석 사이를 잼, ±1 m. 2차로, 노란 가장자리선 포함. 거리뷰 4 화면 아래쪽 노면 폭을 카메라 높이 2.5 m로 환산해도 약 9 m)',
                 sidewalk_m=dict(north=0.0, south=2.0),
                 sidewalk_conf='추정 (사용자 제공 거리뷰 4, 카카오 로드뷰 2026-07 1212509755·1212509756). 남쪽: 향군회관 앞 붉은 도색 + 노란 점자블록 보도 약 2 m(±0.7). 북쪽: 보도 없음, 볼라드형 금속 난간 뒤가 누리관 앞 마당(캠퍼스)',
                 note='사용자 제공 거리뷰 4: 북쪽(누리관 쪽) 길가에 볼라드형 금속 난간, 남쪽은 붉은 도색 보도 + 노란 점자블록(캠퍼스 밖 건물이 도로에 붙음). '
                      '동쪽 끝(후문 문틀)에서 남쪽으로 꺾이는 배양관 앞 진입로는 차로 약 3.5 m + 서쪽 붉은 보도 약 3 m이고 배양관 쪽은 차로에 바로 붙어 있음(항공 화면, ±1 m). '
                      '이 구역은 모델 외곽선·OSM 선과 항공 화면이 약 5~9 m 어긋나 보여 진입로를 선으로 넣지 않음')
    if l['osm_id'] == 'way/781980187':          # Kakao road view 2026-07, screen observation 2026-12-14
        e.update(width_m=5.0, width_conf='추정 (카카오 로드뷰 1212755512 (−83.9, −36.3)에서 화면 아래쪽 노면 폭을 카메라 높이 2.4 m로 환산, ±1 m)',
                 sidewalk_m=dict(west=0.0, east=0.0),
                 sidewalk_conf='관측 (카카오 로드뷰 2026-07): 보도 없음. 서쪽은 아파트 초록 망 펜스와 생울타리(전신주가 이 선에 섬), 동쪽은 누리관 앞 붉은 벽돌 포장 마당(캠퍼스, 연석으로 구분)',
                 note='일방통행(OSM). z 약 25 북쪽은 다세대 주택 사이 골목(폭 4~5 m로 보임, 재지 않음)')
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
SHIFT = (13.5 - up[0]['x'], 87.0 - up[0]['z'])   # brain decision 2026-12-04 (comparison.md 5-2): bottom point moved, the rest by the same amount
up = [dict(x=round(q['x'] + SHIFT[0], 2), y=ground(q['x'] + SHIFT[0], q['z'] + SHIFT[1]), z=round(q['z'] + SHIFT[1], 2)) for q in up]
stairs.append(dict(id='stairs/grand', name='흥학관·호천관 사이 대계단', points=up, width_m=-1, rise_m=round(max(q['y'] for q in up) - up[0]['y'], 1), step_count=-1,
                   xz_conf='추정 (로드뷰 2시점 교차, ±3 m). 모양은 OSM 보도 way/1416050580 앞부분을 평행 이동', y_conf=Y_CONF,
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

# ---- P4 item 1-2 (2026-12-04): trees, forest areas and terrain steps, read from the aerial photo on screen ----
SKY = '카카오맵 스카이뷰(항공사진, 출처 표시 국토지리정보원, 촬영일 미확보), 2026-12-04 화면 판독'
# aerial screen -> project coordinates: x = xc + (px - 600) / s, z = zc - (py - 300) / s (panel closed, s = px per m)
def from_sky(xc, zc, s, pts):
    return [dict(x=round(xc + (a - 600) / s, 1), z=round(zc - (b - 300) / s, 1)) for a, b in pts]


TREE_PX = [  # (view centre x, z, px/m), (px, py), crown px, leaf, note
    ((34.9, 104.1, 8), (455, 135), 45, '상록 추정', '호천관 북서쪽 화단. 로드뷰 B1의 소나무와 같은 자리'),
    ((34.9, 104.1, 8), (478, 168), 30, '상록 추정', '호천관 북서쪽 화단. 로드뷰 B1의 소나무와 같은 자리'),
    ((34.9, 104.1, 8), (520, 420), 30, '', '호천관 남서쪽'),
    ((-33.9, -9.9, 8), (310, 345), 45, '', '86길 쪽, 하늘색 지붕 건물 서쪽'),
    ((-33.9, -9.9, 8), (405, 398), 40, '', '하늘색 지붕 건물 남쪽'),
    ((-33.9, -9.9, 8), (448, 392), 40, '', '하늘색 지붕 건물 남쪽'),
    ((-33.9, -9.9, 8), (540, 305), 30, '', '붉은빛 수관(수종 미확인)'),
    ((-33.9, -9.9, 8), (405, 262), 25, '', '풋살장 남서쪽 모서리'),
    ((-33.9, -75.1, 8), (515, 465), 25, '', '배양관 앞 광장. 나무인지 화분형 식재인지 불확실'),
]
TREES = []
for n, ((xc, zc, s), p, c, leaf, note) in enumerate(TREE_PX, 1):
    q = from_sky(xc, zc, s, [p])[0]
    TREES.append(dict(id=f'tree/{n:02d}', x=q['x'], z=q['z'], y=ground(q['x'], q['z']), crown_d_m=round(c / s, 1), leaf=leaf,
                      xz_conf='추정 (항공사진 판독, ±2 m)', crown_conf='추정 (항공사진에서 본 수관 폭, ±1 m)', leaf_conf='추정 (로드뷰 B1)' if leaf else '미확보',
                      y_conf='관측 (VWorld 지형)', source=SKY, note=note))
FOREST_PX = [  # name, (view centre x, z, px/m), outline px
    ('호천관·세종관 동쪽 숲(북동쪽 언덕)', (40.1, 84.9, 4), [(548, 0), (800, 0), (800, 600), (735, 600), (730, 440), (700, 405), (665, 395), (650, 330), (663, 318), (665, 140), (640, 128), (575, 112), (560, 90)]),
    ('운동장 남동쪽·서일관 동쪽 숲(동쪽 언덕)', (40.1, -40.1, 4), [(690, 0), (800, 0), (800, 600), (470, 600), (505, 525), (560, 505), (615, 480), (612, 362), (600, 300), (640, 215), (690, 150), (700, 100)]),
    ('서일관 동쪽 수림대', (40.1, -40.1, 4), [(520, 300), (560, 300), (560, 360), (555, 480), (540, 505), (500, 500), (475, 470), (525, 440), (518, 360)]),
    ('배양관·도서관 남쪽 숲(남쪽 언덕)', (40.1, -165.1, 4), [(440, 60), (520, 40), (800, 0), (800, 600), (440, 600), (330, 470), (250, 420), (180, 330), (100, 200), (100, 170), (300, 165), (420, 130)]),
]
FORESTS = [dict(id=f'forest/{n}', name=nm, outline=from_sky(*v, pts), outline_conf='추정 (항공사진에서 수관이 이어진 범위를 손으로 그림, ±3 m)', leaf='', leaf_conf='미확보 (상록·낙엽이 섞여 보임)', source=SKY,
                note='개별 나무로 나누지 못한 숲. 남쪽 언덕에는 흰 꽃이 핀 수관과 산책로가 보임' if n == 4 else '개별 나무로 나누지 못한 숲')
           for n, (nm, v, pts) in enumerate(FOREST_PX, 1)]
FOREST_NAMES = [f['name'] for f in FORESTS]


def step_line(pts):
    """Terrain step from slope_edges points (already in this file): line, and the range of their measured drops."""
    near = [min(edges, key=lambda e: (e['x'] - x) ** 2 + (e['z'] - z) ** 2) for x, z in pts]
    return dict(points=[dict(x=e['x'], z=e['z']) for e in near], terrain_drop_min_m=min(e['drop_m'] for e in near), terrain_drop_max_m=max(e['drop_m'] for e in near))


STEP_CONF = '관측 계산 (slope_edges 점의 앞뒤 4.5 m 지형 차. 옹벽 높이 자체가 아니며 사면이 섞이면 더 큼)'

# ---- ground cover (2026-12-10): non-building ground read from the aerial photo, with a project grid drawn over the screen ----
SKY2 = '카카오맵 스카이뷰(항공사진, 출처 표시 국토지리정보원, 촬영일 미확보), 2026-12-10 화면 판독 (레벨 0·1, 프로젝트 좌표 10 m 격자와 건물 외곽선을 화면에 겹쳐 읽음, 겹침 오차 약 2~3 m)'
GC_XZ = '추정 (격자에서 읽은 손 그림, ±3 m)'
GROUND = [  # cover, name, outline (x, z), basis, material_note, note
    ('포장', '캠퍼스 중앙 보행 지면(정문~운동장 둘레~배양관·서일관·도서관 광장)',
     [(-0.4, 84.1), (5.0, 95.6), (19.0, 96.9), (44.8, 85.3), (52.6, 80.0), (52.0, 66.2), (50.5, 49.5), (57.9, 45.0), (57.9, 17.1), (60.0, 10.0),
      (62.6, -2.6), (50.1, -18.9), (40.1, -40.1), (30.7, -41.1), (29.2, -51.4), (23.2, -50.5), (19.2, -77.6), (8.9, -82.6), (15.1, -90.1), (16.4, -96.3),
      (7.6, -115.1), (0.1, -105.1), (-4.9, -122.6), (-34.9, -131.3), (-43.0, -136.5), (-85.0, -118.0), (-62.4, -75.7), (-89.4, -63.0), (-72.9, -23.5), (-47.6, -32.6)],
     '건물·숲 밖 지면이 회색 포장으로 보임: 정문 쪽 진입로와 호천관 남쪽 데크, 운동장 둘레의 밝은 타일 띠와 서쪽 산책로, 동아리관 서쪽·북쪽의 짙은 돌 포장, 운동장 남쪽, 배양관·서일관 사이와 도서관 서쪽의 마름모 무늬 광장',
     '밝은 회색 격자 블록(운동장 둘레·서쪽 산책로·광장), 짙은 회색 돌 블록(동아리관 서쪽 진입로·운동장 남쪽), 마름모 무늬 블록(도서관 서쪽 광장). 정문은 노란 점토색 포장(gate.parts)',
     '가장 먼저 칠하는 바탕. 서쪽 산책로에는 작은 나무 열이 있음(trees_conf 참조). 도서관 서쪽 광장 위의 곡선 띠는 지붕(덮개)으로 보임. 외곽은 캠퍼스 OSM 경계와 숲 가장자리를 따름'),
    ('미확인', '호천관 서쪽 띠(진입로와 화단)',
     [(5.0, 95.6), (19.0, 96.9), (29.0, 112.4), (35.2, 127.1), (25.0, 136.5)],
     '건물 그림자 속이라 포장과 화단의 경계를 읽지 못함',
     '', '로드뷰 B1: 1층 유리 출입구, 지하주차장 램프, 소나무 화단(tree/01·02)이 섞여 있음'),
    ('미확인', '지덕관·누리관 둘레 좁은 통로',
     [(-47.6, -32.6), (-72.9, -23.5), (-89.4, -63.0), (-62.4, -75.7), (-60.0, -80.0), (-44.0, -73.0), (-40.0, -45.0)],
     '건물 사이 폭 3~5 m 통로가 그림자 속이라 지면 종류를 구분하지 못함', '', '대부분 건물이 덮음. OSM 보도선은 paths 참조'),
    ('미확인', '서일관 동쪽 사면',
     [(30.15, -67.6), (41.15, -68.85), (43.0, -86.35), (29.9, -86.35)],
     '나무 그림자와 흙이 섞여 보임', '', '서일관 동쪽 단차(wall/seoil_east) 아래'),
    ('미확인', '도서관 동쪽 사면',
     [(8.9, -82.6), (19.2, -77.6), (29.9, -86.35), (16.4, -96.3), (7.6, -115.1), (5.5, -100.0)],
     '어두운 사면에 밝은 길이 지나감. 포장·흙·풀을 구분하지 못함', '', ''),
    ('잔디·관목', '대운동장(잔디마당)', None,
     '항공사진에서는 누런 갈색에 초록이 섞임(겨울 잔디 또는 닳은 잔디로 보임). 이름과 공식 사진은 잔디마당(pitch.surface)',
     '', '외곽선은 pitch.footprint. 둘레의 밝은 타일 띠는 포장'),
    ('맨흙', '서일관 동쪽 공터',
     [(29.9, -51.35), (39.9, -51.35), (41.8, -65.1), (39.9, -68.85), (30.5, -67.6)],
     '숲 가장자리 안쪽의 밝은 황토색 맨땅, 흰 물체 몇 개가 놓여 있음', '', '용도 미확인'),
    ('잔디·관목', '호천관 남쪽 데크 화단', [(23.65, 78.2), (25.15, 77.6), (22.0, 71.1), (20.5, 71.7)],
     '밝은 데크 포장 안의 길쭉한 짙은 초록 띠', '', ''),
    ('잔디·관목', '흥학관 남쪽 벽 아래 화단', [(15.0, 50.0), (32.0, 50.0), (32.0, 46.5), (15.0, 46.5)],
     '흥학관 남쪽 벽 바로 아래의 짙은 초록 띠', '', '폭이 좁아 위치 ±2 m'),
    ('잔디·관목', '운동장 남서쪽·동아리관 남동쪽 화단', [(-11.0, -9.5), (-3.5, -8.0), (0.0, -13.5), (-4.0, -17.5), (-11.0, -16.0)],
     '포장 사이의 짙은 초록 덩어리(관목과 작은 나무)', '', ''),
    ('숲', '세종관 남쪽·운동장 동쪽 나무', [(50.0, -5.0), (62.6, -2.6), (50.1, -18.9), (46.5, -14.0)],
     '숲(forest/2) 가장자리 밖으로 이어진 수관', '', 'forest_areas에 없는 가장자리'),
    ('숲', '서일관 북동쪽 나무', [(31.0, -40.1), (40.1, -40.1), (43.1, -50.0), (30.0, -51.0)],
     '서일관 북동 모서리 동쪽의 짙은 수관', '', 'forest_areas에 없는 가장자리'),
    ('숲', '배양관 남쪽 가장자리 나무', [(-85.0, -118.0), (-70.0, -116.0), (-58.0, -123.0), (-45.0, -129.0), (-34.9, -131.3), (-43.0, -136.5)],
     '건물 남쪽 벽과 숲(forest/4) 사이의 수관', '', 'forest_areas에 없는 가장자리'),
]
GROUND_COVER = []
for n, (cover, nm, pts, basis, mat, note) in enumerate(GROUND, 1):
    GROUND_COVER.append(dict(id=f'ground/{n:02d}', cover=cover, name=nm, ref='pitch' if pts is None else '',
                             outline=[] if pts is None else [dict(x=x, z=z) for x, z in pts], outline_conf=XZ_CONF if pts is None else GC_XZ,
                             cover_conf='미확인' if cover == '미확인' else '추정 (항공사진 판독)', basis=basis, material_note=mat, source=SKY2, note=note))
for f in FORESTS:
    GROUND_COVER.append(dict(id=f'ground/{len(GROUND_COVER) + 1:02d}', cover='숲', name=f['name'], ref=f['id'], outline=f['outline'], outline_conf=f['outline_conf'],
                             cover_conf='추정 (항공사진 판독)', basis='forest_areas와 같은 외곽선', material_note='', source=f['source'], note='forest_areas의 복사본'))
# 2026-12-14: P1 asked what the terrain slope (Y 5 -> 10) east of the 호천관-흥학관 bridge is. Appended after the forests so earlier ids keep their numbers
# and this entry paints over the forest/1 edge.
GROUND_COVER.append(dict(
    id=f'ground/{len(GROUND_COVER) + 1:02d}', cover='잔디·관목', name='브리지 동쪽 계단식 화단(흥학관 북동쪽 사면 아래쪽)', ref='',
    outline=[dict(x=x, z=z) for x, z in ((46.5, 67.0), (52.0, 66.2), (54.5, 66.0), (53.5, 72.0), (57.5, 79.5), (46.5, 79.5))],
    outline_conf='추정 (스카이뷰에서 브리지 동쪽 변과 수관 가장자리 사이를 손으로 그림, ±3 m. 동쪽 변은 수관 끝이라 실제 화단은 나무 아래로 더 이어질 수 있음)',
    cover_conf='추정 (사진 판독: 건물 아님은 관측, 화단·옹벽·보도 구성은 추정)',
    judgment='건물 아님. 계단식 화단(낮은 옹벽으로 나뉜 식재 단) + 사이 포장 보도. 그 동쪽(x 약 54~57 너머, 지형 Y 약 7 -> 10 이상)은 숲(forest/1, ground/14)이고 잔디 언덕이 아님',
    basis='(1) VWorld: 이 범위의 DSM - DTM이 -0.5~0.5 m로 지붕이 없음(지형 Y는 서쪽 약 5에서 동쪽 약 10으로 오름). '
          '(2) 사용자 제공 항공 사진 7: 흥학관 왼쪽(북동쪽) 브리지 너머에 낮은 옹벽으로 나뉜 식재 단, 밝은 포장 길, 붉은 꽃 관목이 보이고 그 위는 숲. '
          '(3) 카카오맵 스카이뷰(2026-12-14 화면, 저장 안 함): 브리지 동쪽에 폭 약 5~7 m의 밝은 포장 + 화분·작은 식재 띠, 그 동쪽은 수관. '
          '(4) 사용자 제공 거리뷰 2: 브리지 너머로는 낙엽수 윗부분만 보이고 사면 바닥은 브리지와 흰 저층 매스에 가려 안 보임',
    material_note='식재 단 사이 낮은 옹벽(밝은 회색, 높이 미확보), 포장 보도(밝은 회색 블록으로 보임), 관목·화초',
    steps_note='단 사이 계단은 사진 해상도로 확인 못 함(outdoor_stairs에 넣지 않음). OSM 보도 way/1416050580이 브리지 아래에서 이 화단 쪽 (54.0, 69.6)까지 들어오고, 흥학관 동쪽 출입구로 내려가는 OSM 계단 way/1416050581이 서쪽 끝에 있음',
    source='사용자 제공 항공 사진 7, 거리뷰 2 (저장소 밖), 카카오맵 스카이뷰 2026-12-14 화면, vw_grid.json(VWorld DSM·DTM)',
    note='streetview_features.json roof/heunghak_ne_plants(지붕 위 화분으로 보았던 것)는 이 화단의 서쪽 부분으로 판정. 북쪽(x 49~57.5, z 79.5~85.5)의 브리지 T자 끝 동쪽 낮은 평지붕 매스는 이 항목에 넣지 않음(높이 미확보, 거리뷰 2의 "BMW Technical Apprentice" 간판 띠가 이 매스인지 브리지인지 미확인)'))



POLE_SRC = '카카오 로드뷰 2026-07, 2026-12-14 화면 관찰 (촬영점 = 로드뷰 주소의 urlX·urlY를 프로젝트 좌표로 바꾼 값)'
POLES = [  # (id, x, z, transformer, xz_conf, note) in wire order along 86길 from the 후문 gate
    ('86gil_gate', -72.0, -74.5, '미확인', '추정 (로드뷰 1212509755 (−86.7, −67.1) 방위 118.7도와 1212509756 (−77.9, −71.5) 방위 122.7도의 교점, 항공 화면의 진입로 모서리와 비교, ±3 m)',
     '86길 동쪽 끝 남쪽, 후문 문틀 오른쪽(배양관 진입로 모서리). 밑동에 노랑·검정 줄무늬 보호대. 사용자 제공 거리뷰 4에도 보임'),
    ('86gil_junction', -95.2, -58.0, '있음 (원통형)', '추정 (로드뷰 1212509755 방위 317도와 1212755512 (−83.9, −36.3) 방위 207.5도의 교점, ±3 m)',
     '86길이 북쪽으로 꺾이는 갈림목의 북서 모서리(아파트 초록 펜스 쪽). 전선이 여러 방향으로 갈라짐'),
    ('86gil_n1', -82.6, -26.4, '미확인', '추정 (로드뷰 1212755512 방위 7.6도, 밑동 내려본 각도로 거리 약 10 m, 카메라 높이 2.4 m 가정, ±3 m)', '북쪽 가지 서쪽 펜스 선'),
    ('86gil_n2', -70.3, 3.0, '있음 (원통형 2개)', '추정 (로드뷰 1212755515 (−72.7, −8.7) 방위 11.7도, 거리 약 12 m, ±3 m)',
     '북쪽 가지 서쪽 펜스 선, 밑동에 노랑·검정 보호대. 동쪽(풋살장 쪽)으로 길을 건너는 인입선 1가닥'),
    ('86gil_n3', -57.6, 27.0, '미확인', '추정 (로드뷰 1212755520 (−52.7, 36.9) 방위 206.2도, 거리 약 11 m, ±3 m)', '주택가 골목 서쪽 가장자리'),
    ('86gil_n4', -42.5, 59.5, '미확인', '추정 (로드뷰 1212755520 방위 25.3도, 거리 약 25 m, 한 화면에서만 잼, ±5 m)', '주택가 골목'),
    ('86gil_n5', -25.2, 91.8, '있음 (원통형)', '추정 (로드뷰 1212755524 (−37.1, 73.3) 방위 32.8도, 밑동이 차에 가려 거리 약 22 m, ±5 m)', '90길과 만나는 갈림목'),
]

def _hyanggun():
    # north wall 7.0 m (vertical) south of the model 86길 centre line, ends x -91.5 / -79.0, depth 8 m perpendicular to the road
    nw, ne = (-91.5, -72.8), (-79.0, -77.9)
    d = (-0.378 * 8, -0.926 * 8)
    ring = [nw, (nw[0] + d[0], nw[1] + d[1]), (ne[0] + d[0], ne[1] + d[1]), ne]
    if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(ring, ring[1:] + ring[:1])) < 0:
        ring.reverse()
    return [dict(x=round(x, 1), z=round(z, 1)) for x, z in ring]


HYANGGUN = _hyanggun()


def road_y(x, z):
    # y of the nearest point on the two 86길 ways (poles stand at the road edge; VWorld ground there falls into the lower yards behind the fences)
    best = None
    for r in roads:
        if r['osm_id'] not in ('way/239719824', 'way/781980187'):
            continue
        for a, b in zip(r['points'], r['points'][1:]):
            dx, dz = b['x'] - a['x'], b['z'] - a['z']
            t = max(0.0, min(1.0, ((x - a['x']) * dx + (z - a['z']) * dz) / (dx * dx + dz * dz)))
            d = math.hypot(a['x'] + t * dx - x, a['z'] + t * dz - z)
            if best is None or d < best[0]:
                best = (d, round(a['y'] + t * (b['y'] - a['y']), 1))
    return best[1]
# 2026-12-14: raised level (retaining wall + planters) east of the 누리관 passage, asked by P1 (stair top read Y 11.4 on the terrain).
NURI_TERRACE = [(-47.5, -56.0), (-41.5, -56.0), (-44.9, -64.2), (-42.1, -70.8), (-43.0, -72.5), (-47.5, -72.5)]
TERRACES = [dict(
    id='terrace/nuri_east', name='누리관 통로 동쪽 위 단(옹벽 + 소나무 화단)', kind='단(옹벽·화단)', located=True,
    outline=[dict(x=x, z=z) for x, z in NURI_TERRACE],
    outline_conf='추정 (±2~3 m). 서쪽 변 = VWorld 지형이 약 11.0에서 12.7로 뛰는 선(x 약 -48~-45 사이, 1.5 m 격자라 번짐), 동쪽 변 = 지덕관 #75 W변(모델 외곽선), '
                 '남북 끝은 VWorld DSM에서 누리관·지덕관 사이 빈 띠(DSM - DTM 약 0, x 약 -51~-43, z 약 -53~-74)로 자름. 이 띠는 모델 누리관 #77 동쪽 변보다 약 3~5 m 동쪽',
    top_y=12.9, top_y_conf='관측 계산 (단 안쪽 VWorld 지형 x -45~-43, z -58~-71의 값 12.7~13.2의 가운데값, ±0.4 m). 지형 격자가 옹벽을 경사로 번지게 하므로 P1은 이 외곽선 안을 12.9 평면으로 올릴 것',
    low_side_y=11.1, low_side_conf='관측 (서쪽 변 바깥 2~3 m, 누리관 통로 동쪽 띠의 VWorld 지형 10.9~11.4)',
    retaining_edges=[dict(edge=5, x0=-47.5, z0=-72.5, x1=-47.5, z1=-56.0, drop_m=1.8, kind='옹벽(서쪽, 통로 쪽). 남쪽 부분에 계단 sv/3_pilotis_stairs가 끼어듦')],
    retaining_conf='높이 = top_y - low_side_y(관측 계산). 재질은 밝은 석재로 보임(거리뷰 3, 화면 인상). 북쪽 끝(z -56 북쪽)은 지형이 11.5~12.3으로 내려가 옹벽이 낮아지는지 경사로인지 미확인',
    planters=[dict(id='pine_bed', x=-45.0, z=-62.0, kind='소나무 등 나무가 선 화단', xz_conf='추정 (VWorld DSM - DTM이 x -45, z -59~-65에서 1.8~6.8 m로 솟음 = 나무로 봄, ±3 m)',
                   tree_height_m=6.8, tree_height_conf='관측 (DSM - DTM 최댓값, 가장 큰 나무 하나의 대략 높이)', bed_height_m=-1, bed_height_conf='미확보 (거리뷰 3에서 단 위 화단 테두리는 석재, 높이 못 잼)')],
    connects='아래(서쪽)는 누리관 필로티 통로 동쪽 띠(약 11.0~11.4), 위는 남동쪽으로 지덕관·배양관 사이 광장(지형 13.5~14.8)과 이어짐',
    basis='거리뷰 3: 통로 바닥에서 약 14단(±3) 계단을 올라 화단·나무가 있는 위 단에 닿음. VWorld: DTM 단차 약 1.8 m와 DSM 나무 높이. 스카이뷰는 이 띠가 그늘이라 판독 못 함',
    source='사용자 제공 거리뷰 3(저장소 밖), vw_grid.json(VWorld DSM·DTM), 카카오맵 스카이뷰 2026-12-14 화면(그늘로 판독 불가)',
    note='모델 좌표가 아니라 지형 격자(실제 지면) 기준. 모델 누리관 #77 동쪽 변이 이 띠 쪽으로 3~5 m 나와 있어 외곽선 일부와 겹칠 수 있음(겹치는 곳은 건물 우선)')]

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
    walls=[dict(id='wall/86gil', name='용마산로86길 쪽 콘크리트 옹벽', located=True, **step_line([(-83.0, -97.2), (-84.5, -102.8), (-89.6, -112.7), (-90.3, -126.7)]), terrain_drop_conf=STEP_CONF, height_m=-1, height_conf='미확보', material='콘크리트, 위에 난간', material_conf='관측 (로드뷰 2026-07)', material_south='자연석 석축(막돌), 위에 나무 울타리', material_south_conf='관측 (로드뷰 G (−93.0, −125.8), 2026-12-09. 남쪽 구간만)',
                located_by='배양관 서쪽 86길을 따라 이어진 급경사 점 4개(아래쪽이 서쪽). 2026-12-02 로드뷰 메모의 "배양관 북서쪽 86길 끝, 안쪽 높은 단에 배양관"과 맞음. 로드뷰 F1에서 배양관 W면 아래 낮은 옹벽이 보임',
                xz_conf='추정 (급경사 점을 이은 선, ±4 m. 옹벽이 길의 어느 쪽 가장자리인지는 미확보)', note='안쪽 높은 단에 아이보리색 건물(배양관으로 추정)'),
           dict(id='wall/pitch_west', name='운동장 서쪽 단차(루버 벽 매스)', located=True, **step_line([(-4.8, 9.2), (-4.2, 23.3), (-2.3, 32.2), (2.7, 39.7), (4.8, 48.2)]), terrain_drop_conf=STEP_CONF, height_m=-1, height_conf='미확보',
                material='세로 리브 타공 금속 패널', material_conf='관측 (로드뷰 A2·A3의 세로 루버, 사용자 제공 거리뷰 1에서 타공 금속 패널로 보임)', xz_conf='추정 (급경사 점을 이은 선, 항공사진의 운동장 서쪽 데크 가장자리와 같은 방향)',
                crossings='없음(관측): 흥학관 남쪽 끝에서 동아리관 북쪽까지 벽면(세로 루버)을 지나는 계단·경로가 없음. 북쪽 끝(흥학관 남서 모서리 옆)에만 짧은 직선 계단 1개(outdoor_stairs obs/pitch_nw_corner_stairs, 양 끝 높이 미확보)',
                crossings_conf='관측 (사용자 제공 거리뷰 1: 북쪽에서 본 루버 벽이 끊김 없이 이어지고 그 아래는 도로 높이 보도와 오르는 차로뿐. 사용자 제공 항공 사진 7: 북서쪽 위에서 본 같은 벽에 계단 없음. 카카오맵 스카이뷰 2026-12-14: 벽 위 운동장 둘레 포장 띠와 벽 아래 띠 사이를 잇는 것은 북쪽 끝 계단뿐)',
                crossings_note='도로에서 운동장 높이로 가는 길은 흥학관 안(1층 -> 2층), 동아리관 안(B2 -> 2층), 대계단·호천관 쪽 광장으로 돌아감(추정). 정문 남쪽 차로(sv/1_driveway)는 동아리관 북서쪽 B1 높이(약 4)까지만 오름',
                note='structure/pitch_west_louver와 같은 것. 단차가 11.7 m까지 커서 옹벽보다 건물 벽에 가까움'),
           dict(id='wall/driveway_east', name='정문 남쪽 차로 동쪽 옹벽(위에 흰 난간벽)', located=True, kind='낮은 옹벽(단)',
                points=[dict(x=x, z=z, top_y=t, bottom_y=b) for x, z, t, b in ((-6.5, 42.5, 0.7, 0.4), (-8.8, 37.0, 1.5, 0.9), (-10.2, 32.5, 2.4, 0.4), (-10.2, 28.0, 2.9, 0.3), (-10.2, 23.5, 2.5, 0.4))],
                height_m=-1, height_note='옹벽 높이 = top_y - bottom_y: 북쪽 끝 약 0.3 m에서 남쪽 z 32 이남 약 2.0~2.6 m. 그 위 난간벽(약 1 m, 거리뷰 1)은 따로',
                y_conf='관측 (VWorld 원 격자 1.5 m 칸: 벽 서쪽 x -11.0 칸 = top_y, 동쪽 x -9.5~-8.0 칸 = bottom_y)', xz_conf='추정 (원 격자 두 칸 사이, ±1 m)',
                high_side='서쪽 = 오르는 차로(outdoor_stairs sv/1_driveway, 경사로)', low_side='동쪽 = 흥학관 쪽 낮은 보도·도로(Y 0.2~0.6, 거의 평탄)',
                material='밝은 베이지 석재(또는 도장 콘크리트), 위에 같은 재질 난간벽', material_conf='관측 (사용자 제공 거리뷰 1, streetview_features feature/gate_south_driveway_parapet)',
                judged='2026-12-14: 운동장 옹벽 앞 포장의 2~2.5 m 높이차는 계단·완만한 경사가 아니라 이 낮은 옹벽. 원 격자에서 x -11.0과 -9.5 사이 1.5 m 안에 1.5~2.6 m가 바뀌고(경사로라면 1:0.6보다 급함), 거리뷰 1에서 차로와 낮은 보도 사이 벽이 보이며, 항공 사진 7에서 차로가 양옆 벽 사이로 오름',
                point_rule='관측점 구분: x가 이 선보다 동쪽(x -9.5 이상)이면 단 아래(Y 0.2~0.6, 운동장 옹벽 앞 포장), 서쪽(x -11.0 이하)이면 단 위(차로 Y 1.3~2.9). '
                           'z 36~43은 차로가 막 오르기 시작하는 구간이라 동쪽 칸도 0.6~1.1. slope_edges 점 (-9.9, 29.1) low 0.3/high 2.9가 이 벽',
                source='VWorld 지형 원 격자(vw_grid.json), 사용자 제공 거리뷰 1(2026-02)·항공 사진 7', note='벽 북쪽 끝은 차단 펜스 근처에서 높이 0으로 사라짐'),
           dict(id='wall/gate_road_west', name='정문 남쪽 도로 서쪽 석축 사면', located=True, kind='낮은 옹벽(단)',
                points=[dict(x=x, z=z, top_y=t, bottom_y=b) for x, z, t, b in ((-10.2, 46.0, 1.8, 0.4), (-10.2, 50.5, 2.6, 0.3), (-10.2, 55.0, 3.1, 0.3), (-10.2, 59.5, 2.5, 0.3))],
                height_m=-1, height_note='top_y - bottom_y = 약 1.4~2.8 m',
                y_conf='관측 (VWorld 원 격자: 서쪽 x -11.0 칸 = top_y, 동쪽 x -9.5~-8.0 칸 = bottom_y)', xz_conf='추정 (±1 m)',
                high_side='서쪽 = 길가 주택 대지·보행 경사로(sv/1_side_ramp) 쪽', low_side='동쪽 = 도로(Y 0.2~0.4)',
                material='돌을 쌓은 사면(석축), 위에 관목', material_conf='관측 (사용자 제공 거리뷰 1 오른쪽)',
                point_rule='slope_edges 점 (-10.1, 54.4) low 0.2/high 3.1이 이 벽. x -9.5 이상은 단 아래(도로), x -11.0 이하는 단 위',
                source='VWorld 지형 원 격자(vw_grid.json), 사용자 제공 거리뷰 1', note='운동장 옹벽 앞 포장(흥학관 주차장 입구 앞 도로)의 서쪽 경계. 포장은 이 선 동쪽만'),
           dict(id='wall/seoil_east', name='서일관 동쪽 단차', located=True, **step_line([(21.5, -72.5), (21.5, -65.0), (26.5, -63.6), (27.3, -55.8), (29.9, -49.1), (31.9, -41.6), (36.9, -40.1)]), terrain_drop_conf=STEP_CONF, height_m=-1, height_conf='미확보',
                material='', material_conf='미확보 (항공사진에서 나무가 덮음)', xz_conf='추정 (급경사 점을 이은 선)', note='옹벽인지 사면인지 미확보. 건물 동쪽이 언덕을 깎은 자리'),
           dict(id='wall/jideok_south', name='지덕관 남쪽 광장 단차', located=True, **step_line([(-34.1, -82.2), (-27.5, -80.8), (-19.2, -81.8), (-18.9, -85.1)]), terrain_drop_conf=STEP_CONF, height_m=-1, height_conf='미확보',
                material='', material_conf='미확보', xz_conf='추정 (급경사 점을 이은 선)', note='항공사진의 곡선 계단·데크 자리(comparison.md). 계단과 옹벽의 구분은 미확보'),
           dict(id='wall/86gil_north', name='86길 북쪽 서쪽 단차', located=True, **step_line([(-81.5, -24.5), (-83.2, -32.2), (-84.7, -37.6), (-88.1, -40.9), (-90.9, -48.4)]), terrain_drop_conf=STEP_CONF, height_m=-1, height_conf='미확보',
                material='', material_conf='미확보', xz_conf='추정 (급경사 점을 이은 선)', note='캠퍼스 경계 밖(서쪽). 옹벽인지 사면인지 미확보')],
    structures=[
        dict(id='structure/hocheon_bridge', name='호천관 남쪽 연결 다리', mass_status='hold', located=True, x=44.5, z=74.0, x0=43.0, z0=82.0, x1=45.5, z1=66.0, width_m=5.0, top_y=-1, xz_conf='추정 (항공사진, ±2 m. B02 #279와는 다른 구조물)', width_conf='추정 (항공사진)', top_y_conf='미확보 (VWorld 3 m 이상 칸에 없음)', note='호천관 남동쪽에서 흥학관 쪽 데크로 이어지는 다리. 항공사진과 로드뷰에서 보임. 생성하지 않음'),
        dict(id='structure/pitch_west_louver', name='운동장 서쪽 세로 루버 벽 매스', mass_status='hold', located=False, top_y=-1, xz_conf='미확보 (흥학관 남쪽에서 동아리관 쪽으로 이어짐)', top_y_conf='미확보', note='로드뷰 A2·A3에서 보임. 크기 미확보, 생성하지 않음'),
        dict(id='structure/blue_canopy', name='운동장 북서쪽 파란 원형 차양', mass_status='hold', located=True, **from_sky(34.9, 79.1, 8, [(420, 568)])[0], top_y=-1, size_m=-1, xz_conf='추정 (항공사진, ±2 m)', top_y_conf='미확보', size_conf='미확보', note='항공사진에서 보이는 파란 원형 지붕 1개. 파라솔인지 고정 구조물인지 미확인. 생성하지 않음'),
        dict(id='structure/blue_roof', name='누리관 북쪽 하늘색 지붕 건물', mass_status='hold', located=True, x=-59.0, z=-13.0, top_y=-1, xz_conf='추정 (항공사진, ±2 m)', top_y_conf='미확보', note='공식 사진의 하늘색 금속 지붕 부속물과 같은 것으로 보임(추정). 생성하지 않음'),
        dict(id='structure/seoil_porch', name='서일관 북쪽 현관 포치', located=True, x=14.2, z=-35.9, top_y=round(57.7 - DATUM, 1), xz_conf='관측 계산 (VWorld의 낮은 매스 중심)', top_y_conf='관측 (VWorld 3D)', note='공식 사진의 중앙 포치와 같은 것으로 판단(추정)'),
        dict(id='structure/unknown_63', name='배양관·도서관 사이 낮은 구조물', located=True, x=-18.2, z=-102.2, top_y=round(63.0 - DATUM, 1), xz_conf='관측 (VWorld 3D)', top_y_conf='관측 (VWorld 3D)', note='지형보다 약 3.6 m 높음. 정체 미확인. 도서관 사진의 경사로 또는 덮개 구조일 수 있음'),
        dict(id='structure/jideok_ramp', name='지덕관 현관 앞 경사로 또는 계단', located=False, top_y=-1, xz_conf='미확보', top_y_conf='미확보', note='공식 사진: 흰 난간벽.')],
    gate=dict(code='B10_MainGate', x=1.6, z=80.5, y=ground(1.6, 80.5), xz_conf='확정 (학교 캠퍼스맵 마커)', y_conf=Y_CONF, facing='', facing_conf='미확보',
              parts=['노란 연석의 중앙 섬', '차단기 달린 기둥 2개', '오른쪽에 기둥형 기기 1개', '노란 점토색 포장', '흰 화살표 노면 표시'], parts_conf='관측 (공식 정문 사진, 로드뷰 2026-07). 각 부품의 좌표·치수는 미확보',
              info_window='B11 건물 1층 모서리의 "안내" 창구', info_window_conf='관측 (공식 정문 사진, 로드뷰)',
              part_points=[dict(name='노란 연석의 중앙 섬', **from_sky(34.9, 79.1, 8, [(325, 272)])[0], xz_conf='추정 (항공사진, ±2 m)', size_conf='미확보'),
                           dict(name='차단기 달린 기둥 2개', x=-1, z=-1, located=False, xz_conf='미확보 (항공사진에서 구분 안 됨)', size_conf='미확보')],
              part_points_source=SKY),
    fences=[dict(id='fence/90gil_north', name='90길 북쪽 캠퍼스 둘레 펜스', located=False, outline=[], height_m=-1, height_conf='미확보', count=1, xz_conf='미확보 (90길 동쪽 가장자리, 호천관 북서쪽 언덕을 따라 이어짐. 좌표로 재지 않음)',
                 material='초록 망 펜스, 아래는 콘크리트 블록 옹벽', material_conf='관측 (로드뷰 N1 (27.3, 156.9), 2026-12-09)', source='카카오 로드뷰 2026-07', note='언덕 위 숲과 길 사이'),
            dict(id='fence/futsal', name='풋살장 둘레 펜스', located=True, outline=from_sky(-33.9, -9.9, 8, [(368, 100), (590, 132), (562, 265), (343, 236)]), height_m=-1, height_conf='미확보', count=1,
                 xz_conf='추정 (항공사진의 초록 펜스 선, ±2 m)', material='초록 망 펜스', material_conf='관측 (로드뷰 D1, 항공사진)', source=SKY, note='캠퍼스 OSM 경계 밖(서쪽). 학교 시설 안내의 풋살장으로 보임(추정)')],
    fences_conf='캠퍼스 둘레 담장·펜스는 항공사진에서 선으로 구분되지 않음. 로드뷰로 본 구간만 위치 없이 기록(fence/90gil_north)',
    street_furniture=[dict(id='furniture/pole_86gil', kind='utility_pole', name='86길 남쪽 전신주', located=True, x=-85.7, z=-114.6, y=ground(-85.7, -114.6), count=1, size_conf='미확보',
                           xz_conf='추정 (로드뷰 G (−93.0, −125.8)에서 기둥 밑동 방향과 지면 교점, 카메라 높이 2.4 m 가정, ±2 m)', source='카카오 로드뷰 2026-07, 2026-12-09 화면 관찰', note='캠퍼스 경계 밖 길가. 변압기 달린 전신주. 아래 86길 선로와 연결되는지는 미확인')]
                     + [dict(id='furniture/pole_' + i, kind='utility_pole', name='86길 전신주', located=True, x=x, z=z, y=road_y(x, z), y_conf='추정 (가장 가까운 86길 노면 높이. 기둥 자리의 VWorld 지형은 펜스 뒤 낮은 마당 쪽이라 쓰지 않음)', count=1, height_m=-1, height_conf='미확보 (꼭대기가 화면 밖이거나 재지 않음)',
                             transformer=t, transformer_conf='관측 (로드뷰)' if t != '미확인' else '미확보', size_conf='미확보', xz_conf=c, source=POLE_SRC, note=n) for i, x, z, t, c, n in POLES],
    power_lines=[dict(id='power/86gil', poles=['furniture/pole_' + p[0] for p in POLES], spans_m=[round(math.dist(a[1:3], b[1:3]), 1) for a, b in zip(POLES, POLES[1:])],
                      conf='관측 (로드뷰에서 이웃 기둥 사이로 전선 다발이 이어짐). 기둥 위치는 위 항목의 추정값', source=POLE_SRC,
                      note='후문 기둥에서 갈림목 기둥으로 86길 동서 구간을 비스듬히 건넌 뒤, 북쪽 가지의 서쪽 가장자리를 따라 90길 갈림목까지 감. 갈림목 기둥에서 86길 서쪽으로도 전선이 이어지고(범위 밖), 90길 쪽 연결은 미확인. 간격 27~37 m'),
                 ],
    power_lines_conf='86길(동서 구간과 북쪽 가지)만 봄. 90길·정문 도로·용마산로 쪽 전신주와 전선은 미확보',
    neighbor_buildings=[dict(id='nb/hyanggun_hall', name='중랑구 향군회관', osm='OSM 건물 없음', located=True, footprint=HYANGGUN, y=ground(-87.0, -78.6),
                             floors_above=4, floors_conf='관측 (카카오 로드뷰 1212509755·1212509756, 사용자 제공 거리뷰 4: 1층 + 창 줄 3개, 옥상 난간·옥탑)', height_m=14.0,
                             height_conf='추정 (4개 층 × 약 3.3 m + 파라펫·난간 약 1 m, ±2 m. 재지 않음)', roof='평지붕, 옥탑 계단실 1개(항공 화면), 옥상 난간',
                             material='밝은 회색 석재풍 판 벽, 흰 창틀, 녹색 반사 유리', material_conf='관측 (로드뷰 화면 인상)',
                             xz_conf='추정 (도로 방향 길이 약 12.5 m·깊이 약 8 m는 카카오 항공 화면(±2 m). 북쪽 벽은 모델 86길 중심선에서 남쪽 약 6.5 m(차도 반폭 4.5 + 보도 2.0)에 맞춤. 항공 화면의 지붕은 기울어 보여 그대로 쓰지 않음)',
                             note='86길 남쪽, 차도에 붙은 보도 바로 뒤. 동쪽은 배양관 진입로, 서쪽은 면목어울공원. 세로 현수막은 임시물. 남쪽에 낮은 부속 건물이 붙어 보이나 넣지 않음')],
    street_furniture_conf='OSM(2026-12-02 자료)에 캠퍼스 안 가로등·벤치·표지판·볼라드·휴지통이 없음. 항공사진 해상도(약 8 px/m)에서도 구분되지 않음. 로드뷰는 공공도로에서만 볼 수 있어 캠퍼스 안쪽은 미확보. 캠퍼스 안의 가로등·벤치·휴지통·볼라드·안내판은 모두 미확보(간격 규칙으로 채울 대상)',
    parking=[dict(name='흥학관·운동장 지하 주차장', entrance='흥학관 서쪽에 차량 출구("OUT") 개구부', capacity=-1, located=False, conf='위치 관측(좌표 미확보). 보도된 수: 운동장 지하 109면, 흥학관 포함 172대'),
             dict(name='호천관 지하 주차장', entrance='1층 출입구(24.6, 105.0)를 바라볼 때 왼쪽 램프', capacity=-1, located=False, conf='관측 (로드뷰, 좌표 미확보)'),
             dict(name='지상 주차 구획', entrance='', capacity=-1, located=False, conf='미확보. 안내도 그림에 구획이 있으나 좌표로 옮기지 않음. 항공사진에서도 캠퍼스 안 주차선은 구분되지 않음(차는 경계 밖 90길·86길 길가에만 보임)', line_direction='', line_direction_conf='미확보')],
    trees=TREES, trees_conf='추정 (카카오 항공사진에서 따로 보이는 수관만. 캠퍼스 경계와 그 밖 20 m. 숲은 forest_areas). 운동장 서쪽 데크의 작은 어두운 물체 열은 나무인지 탁자인지 몰라 넣지 않음. 누리관 W벽에 붙은 초록 띠는 로드뷰 E1의 자전거 보관대 지붕으로 보여 넣지 않음',
    forest_areas=FORESTS,
    ground_cover=GROUND_COVER,
    raised_terraces=TERRACES,
    raised_terraces_rule='지형 격자에 없거나 경사로 번진 단. outline 안을 top_y 평면으로 올리고, retaining_edges 변에는 옹벽(low_side_y에서 top_y까지)을 세움. 건물 외곽선과 겹치는 곳은 건물 우선',
    ground_cover_rule='목록 순서대로 칠하고 뒤의 항목이 앞의 항목을 덮음. 건물·도로·보도(roads, paths)·계단은 그 위에 따로 그림. 어느 항목에도 들지 않은 캠퍼스 안 지면과 cover "미확인" 구역은 P1 기본값. cover 값: 포장, 잔디·관목, 맨흙, 숲, 미확인. ref가 있으면 그 항목(pitch 또는 forest_areas id)의 외곽선을 씀. 숲 구역 안이라도 건물 외곽선 안에는 나무를 두지 않음(forest/2·3·4 외곽선이 세종관·서일관·배양관·도서관 일부와 겹침)',
    ground_cover_conf='추정 (항공사진 판독, 2026-12-10). 캠퍼스 OSM 경계 안만. 개별 화단은 폭 3 m 이상 보이는 것만 넣음. 촬영 시기는 겨울로 보여 잔디와 맨흙의 구분이 약함',
    tree_notes=['배양관 현관 양옆에 소나무류와 침엽수 (공식 사진)', '호천관 출입구 앞 화단에 소나무 여러 그루와 자연석 (로드뷰)', '세종관 앞 잔디 가장자리에 작은 나무들 (공식 사진)', '캠퍼스 동쪽·남쪽은 숲 (위성사진)'])
assert all(r > 0 for r in [sum(a['x'] * b['z'] - b['x'] * a['z'] for a, b in zip(HYANGGUN, HYANGGUN[1:] + HYANGGUN[:1]))])
json.dump(env, open(f'{sys.argv[2]}/environment.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('roads', len(roads), 'paths', len(paths), 'in campus', sum(e['zone'] == 'campus' for e in roads + paths), 'edges', len(edges), 'of which under building', sum(bool(e['under_building']) for e in edges))
print('pitch y', env['pitch']['y'], env['pitch']['y_min'], env['pitch']['y_max'], 'gate y', env['gate']['y'])
for q in stairs:
    print(q['name'], 'rise', q['rise_m'], q['points'][0], q['points'][-1])
print('max drops', sorted(((e['drop_m'], e['x'], e['z'], e['under_building'], e['zone']) for e in edges), reverse=True)[:12])
