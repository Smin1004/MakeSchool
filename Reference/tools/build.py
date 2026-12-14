"""Build Reference/campus.geojson and Reference/campus_local.json from an OSM API dump.

usage (from repo root):
  python -I -X utf8 Reference/tools/build.py Reference/raw/osm_map_20261202.osm Reference/raw/official_markers.json Reference

campus_local.json is shaped for Unity's JsonUtility: no nested arrays, every point is {"x":..,"z":..}.
Values marked *_conf say where each number comes from: "확정" (official), "OSM", "관측", "추정" (estimate).
"""
import sys, json, math, xml.etree.ElementTree as ET

osm_path, markers_path, out_dir = sys.argv[1:4]
root = ET.parse(osm_path).getroot()
nodes, node_tags = {}, {}
for n in root.iter('node'):
    nodes[n.get('id')] = (float(n.get('lat')), float(n.get('lon')))
    tg = {x.get('k'): x.get('v') for x in n.findall('tag')}
    if tg:
        node_tags[n.get('id')] = tg
ways = {}
for w in root.iter('way'):
    ways[w.get('id')] = ([r.get('ref') for r in w.findall('nd')],
                         {x.get('k'): x.get('v') for x in w.findall('tag')},
                         w.get('version'), w.get('timestamp'))

# ---- local tangent-plane projection (WGS84) ----
BOUNDARY = '416825608'
b = [nodes[r] for r in ways[BOUNDARY][0]]
LAT0 = round((min(p[0] for p in b) + max(p[0] for p in b)) / 2, 7)
LON0 = round((min(p[1] for p in b) + max(p[1] for p in b)) / 2, 7)
A, F = 6378137.0, 1 / 298.257223563
E2 = F * (2 - F)
phi0 = math.radians(LAT0)
W = math.sqrt(1 - E2 * math.sin(phi0) ** 2)
M = A * (1 - E2) / W ** 3          # meridional radius of curvature
N = A / W                          # prime-vertical radius of curvature
KX = math.radians(1) * N * math.cos(phi0)   # metres per degree of longitude
KZ = math.radians(1) * M                    # metres per degree of latitude
ELEV_DATUM = 40.0                           # Y = H(asl) - 40.0  (README; changed from 48.0 by brain decision 2026-12-02)


def to_local(lat, lon):
    return (round((lon - LON0) * KX, 3), round((lat - LAT0) * KZ, 3))


def xz(p):
    return dict(x=p[0], z=p[1])


def ring_area(pts):
    s = 0.0
    for i in range(len(pts)):
        x1, z1 = pts[i]
        x2, z2 = pts[(i + 1) % len(pts)]
        s += x1 * z2 - x2 * z1
    return s / 2


def centroid(pts):
    a = ring_area(pts)
    cx = cz = 0.0
    for i in range(len(pts)):
        x1, z1 = pts[i]
        x2, z2 = pts[(i + 1) % len(pts)]
        c = x1 * z2 - x2 * z1
        cx += (x1 + x2) * c
        cz += (z1 + z2) * c
    return (round(cx / (6 * a), 2), round(cz / (6 * a), 2))


def obb(pts):
    """Minimum-area oriented bounding box. Returns length, width, azimuth of long side (deg from north, clockwise, 0-180)."""
    best = None
    for i in range(len(pts)):
        x1, z1 = pts[i]
        x2, z2 = pts[(i + 1) % len(pts)]
        ang = math.atan2(z2 - z1, x2 - x1)
        c, s = math.cos(-ang), math.sin(-ang)
        xs = [x * c - z * s for x, z in pts]
        zs = [x * s + z * c for x, z in pts]
        w, h = max(xs) - min(xs), max(zs) - min(zs)
        if best is None or w * h < best[0]:
            best = (w * h, w, h, ang)
    _, w, h, ang = best
    if h > w:
        w, h, ang = h, w, ang + math.pi / 2
    return dict(length=round(w, 1), width=round(h, 1), azimuth_deg=round((90 - math.degrees(ang)) % 180, 1))


def ent(x, z, source, conf, note, elev=None):
    e = dict(x=x, z=z, source=source, conf=conf, note=note)
    if elev is not None:
        e.update(ground_elev_m=elev, ground_y=round(elev - ELEV_DATUM, 1), ground_elev_source='VWorld DEM 2026-12-02 (관측)')
    return e


# ---- campus buildings (code = campus-map number, Docs/PLAN.md 2.2) ----
# floor heights, roofs, ground elevations and path-derived entrances are estimates; see buildings.md for reasoning.
SPECS = [
    dict(code='B01_Heunghak', map_no=1, name='흥학관', name_en='Heunghak Hall', osm='1416050558', official='흥학관',
         floor_height_m=4.2, roof_type='flat', roof_notes='태양광 패널 (위성사진 관측)',
         facade_notes='차콜(짙은 회색) 금속 격자 프레임 + 청록빛 유리 커튼월, 2층 후퇴(기둥 노출) + 3-4층 돌출 박스, 서측에 운동장 레벨로 오르는 대계단 (로드뷰 2026-07 관측, facades.md)',
         ground_elev=48.5, ground_range=[47, 51],
         entrances=[ent(8.673, 59.013, 'OSM node/13013239350 (entrance=yes)', 'OSM', '서측, 정문 쪽. 지면 레벨 = B2', 40.5),
                    ent(44.718, 62.919, 'OSM node/13013239477 (entrance=yes)', 'OSM', '동측, 계단 way/1416050581 옆. 지면 레벨 = 1F 부근', 47.6)]),
    dict(code='B02_Hocheon', map_no=2, name='호천관', name_en='Hocheon Hall', osm='1079180597', official='호천관',
         floor_height_m=3.5, roof_type='flat', roof_notes='옥상 설비 (위성사진 관측). 높이 상한 40 m (2013 서울시 도시계획위원회)',
         facade_notes='회색 유리 커튼월 + 회색 패널, 저층 포디움과 외부 계단 (공식 사진 관측)',
         ground_elev=48.0, ground_range=[47, 49],
         entrances=[ent(24.616, 105.029, 'OSM node/13013239351 (entrance=yes)', 'OSM', '북서측, 용마산로90길 쪽. 1F (로드뷰: 유리 출입구 + 캐노피, 왼쪽에 B1 주차장 램프)', 40.0)]),
    dict(code='B03_Sejong', map_no=3, name='세종관', name_en='Sejong Hall', osm='1079180598', official='세종관',
         floor_height_m=3.6, roof_type='flat', roof_notes='',
         facade_notes='흰색 외벽 + 파란 수직 띠, 연청색 창 (공식 사진 관측)',
         ground_elev=53.0, ground_range=[48, 58],
         entrances=[ent(58.682, 31.143, 'OSM node/13013239478 (entrance=yes)', 'OSM', '서측, 운동장 쪽. 1F', 51.4)]),
    dict(code='B04_Seoil', map_no=4, name='서일관', name_en='Seoil Hall', osm='1079180601', official='서일관',
         floor_height_m=3.6, roof_type='flat', roof_notes='옥상정원(위성사진 녹지) + 정면 중앙 삼각 박공 파라펫 (공식 사진 관측)',
         facade_notes='아이보리 석재풍 외벽, 파란 유리, 중앙 유리 계단실 (공식 사진 관측)',
         ground_elev=59.0, ground_range=[56, 63], entrances=[]),
    dict(code='B05_Jideok', map_no=5, name='지덕관', name_en='Jideok Hall', osm='1079180602', official='지덕관',
         floor_height_m=3.6, roof_type='flat', roof_notes='',
         facade_notes='흰색 패널 + 파란 포인트, 계단식 발코니, 정면 외부 계단 (공식 사진 관측)',
         ground_elev=58.0, ground_range=[55, 61],
         entrances=[ent(-27.027, -22.52, 'OSM footway way/1416050574 끝점', '추정', '북측. 지면이 1F보다 약 2.5 m 낮아 B1 레벨일 가능성', 51.5),
                    ent(-33.156, -79.202, 'OSM footway way/1416050570 끝점', '추정', '남측. 1F 부근', 54.7)]),
    dict(code='B06_Nuri', map_no=6, name='누리관', name_en='Nuri Hall', osm='1079180603', official='누리관',
         floor_height_m=3.6, roof_type='flat', roof_notes='저층 날개에 파란 지붕 (공식 사진 관측)',
         facade_notes='회색 노출콘크리트(시멘트) 외벽 (공식 사진 관측)',
         ground_elev=57.0, ground_range=[54, 60], entrances=[]),
    dict(code='B07_Library', map_no=7, name='도서관', name_en='Library', osm='1079180600', official='도서관',
         floor_height_m=3.6, roof_type='flat', roof_notes='원통형 계단 타워가 지붕 위로 돌출 (공식 사진 관측)',
         facade_notes='흰색 타워 + 청록빛 유리 원통형 계단 타워 (공식 사진 관측)',
         ground_elev=64.0, ground_range=[60, 68], entrances=[]),
    dict(code='B08_Baeyang', map_no=8, name='배양관', name_en='Baeyang Hall', osm='1079180599', official='배양관',
         floor_height_m=3.6, roof_type='flat', roof_notes='입면 상단 박공 장식 여러 개, 7층 하늘공원 (공식 사진 관측 + 층별 안내)',
         facade_notes='아이보리 고전풍 외벽, 박공, 입구 열주, 청록 창 (공식 사진 관측)',
         ground_elev=62.0, ground_range=[58, 66],
         entrances=[ent(-39.542, -102.465, 'OSM footway way/1416050571 끝점', '추정', '북측 보행 출입. 1F', 59.3),
                    ent(-62.533, -77.847, 'OSM 도로 way/239719824(용마산로86길) 끝점', '추정', '북서측 차량 진입. 지면 50.2 = B3 레벨', 50.2)]),
    dict(code='B09_Club', map_no=9, name='동아리관', name_en='Club Building (학생회관)', osm='1416050566', official='학생회관',
         floor_height_m=4.5, roof_type='flat', roof_notes='',
         facade_notes='짙은 갈색(브론즈) 금속 수직 루버 + 유리, 1층 청록 유리 (공식 사진 관측)',
         ground_elev=50.0, ground_range=[47, 54],
         entrances=[ent(-11.597, 21.987, 'OSM footway way/1416050578 끝점', '추정', '북측. 지면 42.2 = B2와 B1 사이 레벨(경사로)', 42.2)]),
    dict(code='B10_MainGate', map_no=10, name='정문', name_en='Main Gate', osm=None, official='정문',
         floor_height_m=0, roof_type='none', roof_notes='독립 경비동 유무 미확인. VWorld 3D 모형에는 게이트 자리에 3 m 이상 구조물이 없으나 작은 부스는 모형·1.5 m 격자에 안 잡힐 수 있음',
         facade_notes='차량 차단기 2개(입·출) + 보행 구간. 남측에 부설어린이집 건물(B11)이 붙어 있고 그 1층에 "안내" 표지가 있음 (로드뷰 2026-07 관측)',
         ground_elev=48.0, ground_range=[47, 49], entrances=[], floors_above_est=0),
    dict(code='B11_Kindergarten', map_no=None, name='부설어린이집', name_en='Seoil University Kindergarten', osm=None, official=None,
         floor_height_m=3.3, roof_type='flat', roof_notes='',
         facade_notes='아이보리 석재 + 청색 유리 커튼월 + 학교 엠블럼, 1층 어린이집 출입구와 녹색 사인 (로드뷰 2026-07 관측)',
         ground_elev=39.5, ground_range=[38.7, 40.0], entrances=[], floors_above_est=4,
         marker=(37.5866911 + 75.3 / 110988.6703, 127.0976238 - 14.3 / 88323.1143)),
]
UNIDENTIFIED = {}
MERGED_PARTS = {'1079180604': 'B06_Nuri'}  # OSM way merged into a coded building (brain decision 2026-12-02)
parts = {}
NEIGHBOR_SCHOOL = {'1079180606', '1079180607', '1079180609', '1079180610', '1079180611', '1079180612'}
OSM_TO_SPEC = {s['osm']: s for s in SPECS if s['osm']}
OFFICIAL = json.load(open(markers_path, encoding='utf-8'))  # seoil.ac.kr markers + floor counts
PARAPET = 1.2
PARAPET_CONF = '추정 (1.2 m 가정). 2026-12-04 규칙: VWorld 지붕고는 벽 윗끝(파라펫 윗면)이고, 지붕 슬래브 = top_y - parapet_m (로드뷰 대조, comparison.md 5-1)'
BASEMENT_FLOOR_HEIGHT = 3.6
BASEMENT_H = {'B01_Heunghak': (4.1, '관측 계산 (B2 = 도로 40.3, 1F 48.5)'), 'B05_Jideok': (3.2, '추정 (B1 바닥 = 1F 54.7 - 3.2 = 51.5 = 북측 아래 보도 지면 51.5. 2026-12-15. B1 층고 자체는 미확보)'),
              'B08_Baeyang': (3.0, '관측 계산 (B3 노출 50.2, 1F 59.3)'), 'B09_Club': (3.9, '관측 계산 (B2 = 도로 40.3, 1F 48.0)')}
import os
_vwp = os.path.join(out_dir, 'vworld_measurements.json')
_vwd = json.load(open(_vwp, encoding='utf-8')) if os.path.exists(_vwp) else {}
VW = _vwd.get('buildings', {})
GIS = (_vwd.get('gis_building_info') or {}).get('buildings', {})
_GIS_SRC = (_vwd.get('gis_building_info') or {}).get('source', '')

BBOX = (37.5844, 37.5892, 127.0950, 127.1000)


def in_bbox(p):
    return BBOX[0] <= p[0] <= BBOX[1] and BBOX[2] <= p[1] <= BBOX[3]


def num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


GROUND_FIX = {'B07_Library': (56.4, '추정 (원통 단 수와 공식 층수, VWorld 지형. 화면으로는 안 보임. comparison.md 27, 브레인 승인 2026-12-04)'),
              'B05_Jideok': (54.7, '추정 (2026-12-15 다시 판정, ±0.3 m): 1) S문(#75 변 3)이 남쪽 광장과 같은 높이 - 문 앞 0.5~3 m 지형 14.7~14.8, 계단·경사로 없음(VWorld 지형, 스카이뷰). '
                                   '2) 공식 사진 N면: 1층 유리문이 흰 난간벽 경사로 위에 있고, 경사로 높이는 층 띠 간격(1개 층 약 3.1~3.3 m)과 비교해 약 2.0 m(±0.5) -> 벽 앞 지면 12.4 + 2.0 = 14.4(±0.5)로 14.7과 맞음. '
                                   '3) 이전 값 54.0의 근거 "북측 지면 50.8 = B1 노출"은 같은 사진과 맞지 않음(N면에 B1 창이 보이지 않고 북문이 1층). '
                                   '4) 주 블록 층고 (35.7 - 14.7) / 7 = 3.0 m. 거리뷰·스카이뷰로는 창 띠 높이를 잴 수 없었음(지덕관이 멀거나 화면 밖)')}
BLOCK_KINDS = ('main', 'wing', 'pavilion', 'portico', 'rooftop', 'stair_core')

BLOCK_NOTE = {'B01_Heunghak#214': '로드뷰 세 시점에서 지붕선이 다른 건물보다 슬래브 대비 1~2 m 낮게 읽힘(comparison.md 5-1). 값은 바꾸지 않음',
              'B06_Nuri#102': '받침 기준(95%)을 맞추려고 가장자리를 잘라냄(면적 -4.7%). 잘린 변은 측정값이 아님',
              'B11_Kindergarten#227': '항공사진에서 ㄱ자 건물로 확인. 정문 쪽 모서리는 둥근 유리 벽이고 최상층은 안쪽으로 물러남(로드뷰). 반지름과 물린 거리는 미확보라 모델에 넣지 않음',
              'B05_Jideok#90': 'OSM 남동쪽 날개 자리는 건물이 아니라 포장 광장과 곡선 계단(항공사진)',
              'B06_Nuri#141': '로드뷰에서 실제 매스로 확인(낮은 유리 벽). 층수는 유리 격자라 미확보, 지금 값은 추정',
              'B02_Hocheon#279': '보류 블록이라 칸 경계 그대로이며 B02 #283과 약 2.5 m2 겹침(생성하지 않으므로 그대로 둠). include로 바꾸면 겹침부터 정리할 것'}
FP_CONF = {'straight_aerial': '관측 기반 정리 (항공사진에서 곧은 벽 확인, 위치는 측정 칸에 맞춤)',
           'straightened': '관측 기반 정리 (건물 주축에 맞춘 직선 벽)',
           'straightened_except_spots': '관측 기반 정리 (대부분 건물 주축에 맞춘 직선 벽. 일부 벽은 주축이 아닌 방향이거나 측정 칸 경계)',
           'measured_simplified': '관측 기반 정리 (주축에 맞추지 않고 측정선을 단순화. 주축에 맞추면 면적이 5%를 넘게 바뀜)',
           'measured': '관측 (칸 경계 그대로. 정리하면 면적이 5%를 넘게 바뀌거나 hold 블록)'}


SHAPES_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'vworld', 'outline_shapes.json')
SHAPES = json.load(open(SHAPES_PATH, encoding='utf-8'))


def extra_shapes(code, out):
    """Shapes added after the road view / aerial comparison (comparison.md items 14, 15, 16, 18). Unknown sizes stay -1."""
    at = {k['block_id']: k for k in out}
    if code == 'B08_Baeyang':
        k = at['B08_Baeyang#3']
        k.update(shape='cylinder', center=dict(x=-23.9, z=-127.6), center_conf='관측 (VWorld 85.4 m 칸 21개의 중심, 항공사진의 둥근 탑과 같은 자리)', radius_m=3.9, radius_m_conf='관측 계산 (칸 면적 47 m2를 원으로 환산)',
                 footprint=[], footprint_conf='원통이라 외곽선 없음', footprint_status='curve', area_m2=round(math.pi * 3.9 ** 2, 1), cone_height_m=-1, cone_height_conf='미확보 (항공사진에 뿔형 유리 지붕이 보이나 높이를 재지 못함)')
        k['note'] += '. 위에 뿔형 유리 지붕이 있는 둥근 탑(항공사진)'
    if code == 'B01_Heunghak':
        k, r = at['B01_Heunghak#214'], at['B01_Heunghak#214']['footprint']
        edges = []
        for i in (3, 0):                            # N and W walls, the only ones seen
            p, q = r[i], r[(i + 1) % len(r)]
            edges.append(dict(edge=i, x0=p['x'], z0=p['z'], x1=q['x'], z1=q['z']))
        src = '카카오 로드뷰 2026-07 (comparison.md A2, A3)'
        k['recess_bands'] = [dict(y0=a, y1=b, edges=edges, inset_m=-1, conf=c, source=src) for a, b, c in
                             ((0.0, 3.7, '모양은 관측(기둥이 드러난 유리 층), Y 경계는 추정(±1 m), 물린 깊이 미확보'), (11.3, 13.8, '모양은 관측(기둥만 보이는 열린 층), Y 경계는 추정(±1 m), 물린 깊이 미확보'))]
        k['recess_bands'][1].update(y0=round(k['ground_floor_y'] + k['floor_height_m'], 2), y1=round(k['ground_floor_y'] + 2 * k['floor_height_m'], 2),
                                    conf='모양은 관측(기둥만 보이는 열린 층), Y는 추정: 2층 바닥~3층 바닥(층고 모델 값, 판정 근거 floor_basis), 물린 깊이 미확보',
                                    floor='2F', floor_basis='2026-12-14 정정: 이전 값 11.3~13.8은 로드뷰에서 눈으로 잡은 경계(±1 m)였음. 테라스 바닥 = 2층 바닥으로 판정. 근거: (1) 사용자 제공 항공 사진 7에서 테라스 아래·열린 층·위 매스의 화면 높이 비(170:40:185 px)를 원근 보정하면 테라스 바닥 약 Y 12 (±1.5). (2) 사진 7에서 테라스 W 끝이 운동장 높이(VWorld Y 12.0)의 루버 매스 지붕과 이어짐. (3) 학교 층별 안내에서 1층에 주차장이 있어 1층(8.5~12.65)은 운동장 아래 주차층, 2층(12.65)이 운동장 면과 같은 높이이고 2층에 카페ING가 있음. 사진 7의 위 매스 창 줄은 해상도가 낮아 2개인지 3개인지 세지 못함. 층고 4.15 m(VWorld 지붕고 기준 균등 분할)는 틀리지 않았다고 봄',
                                    clear_height_note='사진 7에서 열린 높이는 약 2.6~3 m로 보여, 위쪽 약 1~1.5 m는 위 매스 밑의 짙은 띠(보·슬래브)일 수 있음. 천장 높이는 미확보')
        k['recess_bands'][1].update(   # 2026-12-11: user description + user aerial photo 7 (outside the repo)
            use='옥외 휴게 테라스', use_conf='관측: 사용자 설명 (2026-12-11, 브레인 전달)',
            open_edges='N, W', open_edges_conf='N: 관측 (사용자 제공 항공 사진 7, 보이는 구간 전체에 기둥만 있는 열린 층), W: 관측 (로드뷰 A2·A3), S·E: 미확인 (보이는 사진 없음)',
            connects='N변 x 42~46.5 지점에 호천관 4층 연결 브리지가 닿음(streetview_features.json feature/glass_bridge). W 끝은 운동장 높이(Y 12.0)의 낮은 루버 매스 지붕과 이어져 보임(사진 7, 추정)',
            source=src + ', 사용자 설명(2026-12-11), 사용자 제공 항공 사진 7')
    if code == 'B06_Nuri':                         # 2026-12-14: user street views 3 and 4 (outside the repo)
        k, r = at['B06_Nuri#77'], at['B06_Nuri#77']['footprint']
        sv = '사용자 제공 거리뷰 3(2026-03 촬영), 4(2026-06 촬영). 촬영점·방위는 compare_views.json SV3·SV4'
        ed = lambda ii: [dict(edge=i, x0=r[i]['x'], z0=r[i]['z'], x1=r[(i + 1) % len(r)]['x'], z1=r[(i + 1) % len(r)]['z']) for i in ii]
        k['recess_bands'] = [dict(y0=k['ground_floor_y'], y1=16.1, edges=ed((9,)), inset_m=2.5,
                                  inset_conf='추정 (거리뷰 4: 흰 원기둥 앞면에서 유리 벽까지가 기둥 지름 1.2 m의 약 2배, ±1 m)',
                                  conf='모양은 관측(흰 원기둥 뒤로 물린 2개 층 높이 녹색 유리 벽), y0 = 1층 바닥(유리 출입구가 86길 보도와 거의 같은 높이), Y 위끝은 추정(±1 m)', source=sv,
                                  use='W면 기둥 회랑(아래 pilotis.glass_edges)', inner_wall='짙은 녹색 유리 커튼월', inner_wall_conf='관측 (거리뷰 4)'),
                             dict(y0=10.9, y1=16.1, edges=ed((10, 11)), inset_m=6.5,
                                  inset_conf='추정 (통로 폭 = 동쪽 기둥 중심에서 안쪽 벽까지. 거리뷰 3에서 기둥 e1 지름 1.2 m를 자로 삼아 약 6~7 m, ±1.5 m). 남쪽 변 10은 통로가 끝까지 뚫려 있어 물린 깊이가 아니라 통로 입구',
                                  conf='모양은 관측(기둥만 있는 열린 통로), y0 = 통로 바닥의 가장 낮은 값(북쪽 끝 10.9, 바닥면은 pilotis.floor_y_south/north), Y 위끝은 추정(±1 m)', source=sv,
                                  use='필로티 통로(아래 pilotis 참조)', inner_wall='짙은 회색 판(석재인지 금속인지 화면으로 구분 못 함) + 유리문, 일부 세로 루버(셔터)', inner_wall_conf='관측 (거리뷰 3 왼쪽 면. 녹색 유리 커튼월은 W면 쪽이고 통로 안쪽 벽은 아님)')]
        k['pilotis'] = dict(
            status='관측 (거리뷰 3: 86길 끝에서 누리관 탑 아래로 들어가는 기둥 통로, 거리뷰 4: 남쪽 끝 W면의 흰 원기둥과 그 뒤 짙은 녹색 유리)',
            floor_y=11.1, floor_y_south=11.3, floor_y_north=10.9,
            floor_conf='추정 (±0.4 m). 남쪽 입구 = 86길 끝 지면 10.1 + 계단 약 8단(outdoor_stairs sv/4_nuri_side_stairs 위 끝 11.3). 북쪽 끝 = OSM 보도 way/1416050568 끝점 VWorld 지형 10.9. 열린 동쪽 변 바깥 지형 10.8~11.0',
            floor_shape='평평에 가까운 완만한 경사(남 11.3 -> 북 10.9, 약 35 m에 0.4 m, 약 1 %). 통로 안에 계단·단 없음',
            floor_shape_conf='관측 (거리뷰 3: 붉은 벽돌 바닥이 입구에서 북쪽 밝은 출구까지 단 없이 이어지고 끝에서 걷는 사람도 같은 면에 있음). 경사 값은 지형으로 추정',
            floor_vs_1f='1층 바닥 9.5와 같지 않음: 통로 바닥이 약 1.4~1.8 m 높음. 9.5는 W면(86길 쪽) 유리 출입구 높이이고, 통로는 동쪽 지형 높이. 실내와 통로 사이 연결(안쪽 계단 등)은 미확인. 거리뷰 3 왼쪽의 비스듬한 벽이 아래로 내려가는 계단 옆벽일 수 있으나 판단 못 함',
            floor_steps='남쪽 입구: 86길 끝(10.1)에서 약 8단 올라옴(거리뷰 4에서 탑 아래 은색 기둥 앞 계단, 거리뷰 3 발밑 오른쪽 계단). 통로 동쪽: 약 14단 계단이 통로 바닥에서 북동쪽 위 단(화단·나무)으로 오름(outdoor_stairs sv/3_pilotis_stairs). 이 계단은 통로 밖이라 통로 바닥을 나누지 않음',
            floor_note='2026-12-14 정정: 이전 floor_y는 1층 바닥 9.5를 그대로 쓴 값이었음',
            soffit_y=16.1,
            soffit_conf='추정 (2개 층, 층고 3.3 m. 거리뷰 4의 흰 기둥 윗끝을 시선으로 계산하면 약 Y 15.8, 거리뷰 3은 약 Y 14~16. ±1 m)',
            open_edges=[dict(edge=11, kind='기둥만 (통로 동쪽, 바깥 계단·광장 쪽으로 열림)'), dict(edge=10, kind='통로 남쪽 입구 (위는 "누리관" 탑)')],
            glass_edges=[dict(edge=9, kind='흰 원기둥 뒤로 물린 2개 층 높이 짙은 녹색 유리 벽, 유리 출입구')],
            open_edges_conf='추정 (어느 변인지는 사진 방위와 OSM 보도 way/1416050568로 판단. 이 구역은 모델 외곽선과 항공 화면이 약 5~9 m 어긋남)',
            passage=dict(osm_id='way/1416050568', note='통로가 #77 긴 막대 부분을 남쪽 끝에서 북쪽 끝까지 지나감(거리뷰 3에서 끝의 밝은 출구가 보임). 통로 서쪽은 짙은 회색 판 벽 + 유리문(실내), 경계선 위치는 아래 width_m로 추정. OSM 보도는 모델 동쪽 변에서 7.6~8.3 m 안쪽을 지나 통로 폭의 가운데(약 3.3 m)와 맞지 않음: 모델 외곽선이 항공 화면과 5~9 m 어긋난 탓으로 봄',
                         width_m=6.5, width_conf='추정 (거리뷰 3: 기둥 e1(지름 1.2 m, 거리 약 7.6 m)과 같은 깊이의 안쪽 벽까지 약 6~7 m, ±1.5 m)',
                         clear_height_m=4.8, clear_height_conf='추정 (soffit_y 16.1 - 바닥 11.3. 거리뷰 3에서 기둥 e1의 보이는 높이만 약 4.2 m, ±1 m)',
                         ceiling='밝은 회색 타공 천장판 + 매입 원형 등', ceiling_conf='관측 (거리뷰 3)', paving='붉은 벽돌', paving_conf='관측 (거리뷰 3)'),
            columns=[dict(id='e1', x=-58.6, z=-68.1, diameter_m=1.2, finish='은회색 금속 마감 원기둥', where='통로 남쪽 입구 동쪽',
                          xz_conf='추정 (거리뷰 3 방위와 밑동 내려본 각도, 통로 방향을 OSM 보도에 맞춤, ±4 m)', diameter_conf='추정 (화면 폭과 거리, ±0.4 m)'),
                     dict(id='e2', x=-49.5, z=-52.7, diameter_m=1.2, finish='은회색 금속 마감 원기둥', where='통로 안쪽 동쪽 열',
                          xz_conf='추정 (거리뷰 3, 거리 약 27 m, ±6 m)', diameter_conf='추정 (e1과 같다고 봄)'),
                     dict(id='w1', x=-65.0, z=-67.2, diameter_m=1.2, finish='흰 원기둥', where='남쪽 끝 W면(변 9) 유리 출입구 앞',
                          xz_conf='추정 (거리뷰 4 방위와 W변의 교점, ±4 m)', diameter_conf='추정 (거리뷰 4 화면 폭과 거리, 1.1~1.3 m)')],
            columns_note='e1과 e2 사이(약 18 m)의 기둥 수와 간격은 미확보. 거리뷰 4의 가까운 흰 원기둥(약 (−75.8, −61.6))은 #94 S변(변 7) 앞이라 #77이 아님. 기둥은 위 블록을 받치며, 필로티 높이 동안 속이 찬 벽으로 만들지 말 것',
            split='블록 분할(필로티 블록 + supported_by 위 블록)은 하지 않음: check_blocks 기준에서 위 블록(top_y 33.8)이 받침 블록(16.1)보다 15 m를 넘게 높고(17.7 m), 옥탑 #102가 지상 블록이 아닌 블록에 얹히게 됨. 기준은 바꾸지 않고 recess_bands + pilotis로 기록',
            source=sv)
    if code == 'B04_Seoil':
        m = at['B04_Seoil#79']
        slab = round(m['top_y'] - m['parapet_m'], 1)
        base = dict(m, parapet_m=0.0, floors_above=1, floors_below=0, floors_above_conf='추정 (옥상 구조물)', floors_below_conf='해당 없음', kind='rooftop', supported_by=m['block_id'], supported_by_conf='관측 계산 (지붕 위에 있음)',
                    ground_floor_y=slab, ground_floor_y_conf='관측 (supported_by 블록의 지붕 슬래브)', parapet_conf='해당 없음', mass_status='include', hold_reason='', kind_conf='관측 (항공사진 또는 공식 사진, VWorld 격자)')
        out.append(dict(base, block_id='B04_Seoil#ring', shape='ring', center=dict(x=11.0, z=-62.2), center_conf='관측 (VWorld 76.5 m 칸 21개에 원 맞춤)', outer_radius_m=6.8, inner_radius_m=-1,
                        outer_radius_conf='관측 계산 (VWorld 칸은 중심에서 3.7~6.5 m, 항공사진 약 7 m. ±0.8 m)', inner_radius_conf='미확보', footprint=[], footprint_measured=[], footprint_conf='고리라 외곽선 없음', footprint_measured_conf='', footprint_status='curve',
                        top_y=36.5, top_y_conf='관측 (VWorld 76.5 m)', top_max_y=36.5, floor_height_m=round(36.5 - slab, 2), floor_height_conf='관측 계산 (고리 높이)', area_m2=round(math.pi * 6.8 ** 2, 1), note='지붕 위 고리 모양 벽. 안쪽은 지붕면(73.9 m). 용도 미확인'))
        a, b = m['footprint'][0], m['footprint'][1]
        L = math.hypot(b['x'] - a['x'], b['z'] - a['z'])
        ux, uz = (b['x'] - a['x']) / L, (b['z'] - a['z']) / L
        nx, nz = -uz, ux                            # inwards (counter-clockwise ring)
        c = (14.6 - a['x']) * ux + (-38.9 - a['z']) * uz
        pt = lambda s, d: dict(x=round(a['x'] + ux * s + nx * d, 2), z=round(a['z'] + uz * s + nz * d, 2))
        w, dp = 4.75, 1.65
        fp = [pt(c - w, 0.05), pt(c + w, 0.05), pt(c + w, dp), pt(c - w, dp)]
        fm = [dict(x=x, z=z) for x, z in ((9.25, -40.25), (19.75, -40.25), (19.75, -38.75), (9.25, -38.75))]
        out.append(dict(base, block_id='B04_Seoil#pediment', shape='prism', footprint=fp, footprint_measured=fm, footprint_conf='관측 기반 정리 (VWorld 한 줄 7칸을 N벽에 맞춤. 깊이는 1칸이라 ±0.8 m)', footprint_measured_conf='관측 (VWorld 1.5 m 격자의 칸 경계)', footprint_status='straight_aerial',
                        roof=dict(type='gable', eave_y=34.7, ridge_y=38.3, ridge_from=pt(c, 0.05), ridge_to=pt(c, dp), conf='관측 (VWorld 칸 74.7~78.3 m, 공식 사진의 삼각 박공)'),
                        top_y=38.3, top_y_conf='관측 (VWorld 격자 최고점)', top_max_y=38.3, floor_height_m=round(34.7 - slab, 2), floor_height_conf='관측 계산 (처마 - 지붕 슬래브)', area_m2=round(2 * w * (dp - 0.05), 1), center=pt(c, dp / 2), note='N벽 가운데 삼각 박공'))
        pf = SHAPES['B04_porch']
        out.append(dict(base, block_id='B04_Seoil#porch', shape='prism', kind='wing', supported_by='', supported_by_conf='', footprint=pf, footprint_measured=pf, footprint_conf='관측 (VWorld 칸 경계)', footprint_measured_conf='관측 (VWorld 1.5 m 격자의 칸 경계)', footprint_status='measured',
                        ground_floor_y=m['ground_floor_y'], ground_floor_y_conf='추정 (건물 1층 바닥과 같다고 봄)', parapet_m=0.0, parapet_conf='추정 (포치 지붕면까지만 봄)', top_y=17.7, top_y_conf='관측 (VWorld 57.7 m)', top_max_y=18.5, floor_height_m=round(17.7 - m['ground_floor_y'], 2),
                        floor_height_conf='관측 계산 (포치 지붕 - 1층 바닥)', mass_status='hold', hold_reason='기둥으로 받친 열린 포치(공식 사진). 속이 찬 매스로 압출하면 현관이 막힘. 기둥과 지붕으로 따로 모델링할 대상', area_m2=round(abs(ring_area([(q['x'], q['z']) for q in pf])), 1),
                        center=dict(x=14.2, z=-35.9), note='N 현관 포치'))


def gen_blocks(code, v, e):
    """Convert VWorld roof blocks into generator blocks (field names agreed with the P1 generator)."""
    g0 = v['ground_floor_elev_m']
    fb, bfh = e['floors_below'], e['basement_floor_height_m']
    src = v.get('blocks', [])
    if not src:
        return []
    top = {b['block_id']: b['roof_elev_m'] for b in src}
    src_by_id = {b['block_id']: b for b in src}
    out = []
    for b in src:
        kind = b['role']
        if code == 'B03_Sejong' and kind == 'rooftop':
            kind = 'stair_core'
        if b.get('pavilion'):
            kind = 'pavilion'
        roof = b['roof_elev_m']
        gable = b.get('roof')                       # gabled block: roof_elev_m is the eave, no parapet, top_y is the ridge
        if kind in ('rooftop', 'stair_core'):
            mr = top[b['supported_by']]
            sup_slab = mr - (0.0 if src_by_id[b['supported_by']].get('roof') else PARAPET)   # the supporter's measured roof is its wall top
            gy, floors, fbl, parapet = round(sup_slab - ELEV_DATUM, 1), 1, 0, 0.0
            fh = round(roof - sup_slab, 2)
            gy_conf = '관측 (supported_by 블록의 지붕 슬래브. top_y - parapet_m과 같음)'
            fh_conf = '관측 계산 (옥탑 윗끝 - supported_by 블록의 지붕 슬래브)'
        else:
            gy, floors, fbl, parapet = round(g0 - ELEV_DATUM, 1), b['floors_from_1f_est'], fb, PARAPET
            fh = round((roof - PARAPET - g0) / floors, 3)
            gy_conf = '관측 (건물 1층 바닥과 같음)'
            fh_conf = '관측 계산 ((관측 지붕고 - 파라펫 - 1층 바닥) / 층수)'
            if gable:
                parapet, fh_conf = 0.0, '관측 계산 ((처마 - 1층 바닥) / 층수)'
                fh = round((roof - g0) / floors, 3)       # roof_elev_m of a gable is the eave: no parapet to take off
        out.append(dict(
            block_id=b['block_id'], kind=kind, shape='prism', supported_by=b['supported_by'],
            kind_conf='추정 (매스는 VWorld 관측, 이 건물 소속이라는 판단은 추정)' if b.get('added_2026_12_03') else '관측 (VWorld 지붕고·면적으로 분류)',
            supported_by_conf='관측 계산 (의미 있게 맞닿은 더 낮은 지상 블록 중 가장 높은 것)' if b['supported_by'] else '',
            footprint=b['footprint'], footprint_conf=FP_CONF[b['footprint_status']], footprint_status=b['footprint_status'],
            footprint_measured=b['footprint_measured'], footprint_measured_conf='관측 (VWorld 1.5 m 격자의 칸 경계)',
            ground_floor_y=gy, ground_floor_y_conf=gy_conf,
            floors_above=floors, floors_above_conf=('관측 계산 (높이/층고, 공식 층수로 상한)' if kind not in ('rooftop', 'stair_core') else '추정 (옥탑 1개 층)'),
            floors_below=fbl, floors_below_conf=('확정 (건물 지하층수, seoil.ac.kr)' if kind == 'main' else '추정 (건물 지하층수 적용)' if fbl else '추정'),
            floor_height_m=fh, floor_height_conf=fh_conf,
            basement_floor_height_m=bfh, basement_floor_height_conf=e.get('basement_floor_height_conf', '추정 (기본 3.6)'),
            parapet_m=parapet, parapet_conf=PARAPET_CONF if parapet else '해당 없음 (박공 지붕)' if gable else '추정 (옥탑은 지붕면까지만 봄)',
            top_y=round((gable['ridge_elev_m'] if gable else roof) - ELEV_DATUM, 1), top_y_conf='관측 (용마루, VWorld 격자)' if gable else '관측 (VWorld 블록 지붕고 중앙값 = 벽 윗끝)' if parapet else '관측 (VWorld 3D 블록 지붕고 중앙값)',
            mass_status=b['mass_status'], hold_reason=b['hold_reason'],
            top_max_y=round(b['roof_max_elev_m'] - ELEV_DATUM, 1),
            lowest_ground_y=round(b['base_elev_m'] - ELEV_DATUM, 1), lowest_ground_y_conf='관측 (블록 아래 VWorld 지형 하위 10%)',
            area_m2=b['area_m2'], center=b['center'], note='. '.join(t for t in (b['note'], BLOCK_NOTE.get(b['block_id'])) if t)))
        if gable:
            out[-1]['roof'] = dict(type='gable', eave_y=round(gable['eave_elev_m'] - ELEV_DATUM, 1), ridge_y=round(gable['ridge_elev_m'] - ELEV_DATUM, 1), ridge_from=gable['ridge_from'], ridge_to=gable['ridge_to'],
                                   conf='관측 (VWorld 격자에 두 경사면을 맞춤, 잔차 0.05 m. 항공사진의 박공과 일치)')
        ex = SHAPES.get(code, {}).get('exceptions', {}).get(b['block_id'].split('#')[1])
        if ex:
            out[-1].update(outline_exception_m=ex, outline_exception_basis=SHAPES[code]['basis'])
    extra_shapes(code, out)
    for k in out:                                   # walls with terrain above the first floor (wall_ground.py)
        if SHAPES.get('earth_bermed', {}).get(k['block_id']):
            k['earth_bermed'] = SHAPES['earth_bermed'][k['block_id']]
    for k in out:                                   # brain decision 2026-12-04 (comparison.md 26): open colonnade, not a solid mass
        if k['block_id'] == 'B08_Baeyang#33':
            k.update(kind='portico', kind_conf='추정 (공식 사진의 2개 층 높이 열주 포르티코와 위치·높이가 같음)', mass_status='hold',
                     hold_reason='열주 포르티코(공식 사진). 속이 찬 매스로 압출하면 주 출입구를 막음. 기둥 개수·간격은 미확보라 생성기의 임시 기본값으로 기둥과 지붕판을 만들 대상')
    if code == 'B07_Library':
        out.append(dict(
            block_id='B07_Library#cylinder', kind='stair_core', supported_by='', supported_by_conf='', kind_conf='관측 (공식 사진: 청록 유리 원통형 계단 타워)', shape='cylinder',
            center=dict(x=0.24, z=-84.42), radius_m=5.43, footprint=[], footprint_status='curve', footprint_measured=[], footprint_measured_conf='',
            footprint_conf='관측 (OSM 외곽선 곡선부 10점에 원 맞춤)',
            ground_floor_y=round(g0 - ELEV_DATUM, 1), ground_floor_y_conf='관측 (건물 1층 바닥과 같음)',
            floors_above=12, floors_above_conf='관측 (공식 사진: 층마다 유리 띠, 본동과 같은 높이)', floors_below=0, floors_below_conf='확정',
            floor_height_m=round((101.4 - PARAPET - g0) / 12, 3), floor_height_conf='관측 계산 ((101.4 - 파라펫 - 1층 바닥) / 12)', mass_status='include', hold_reason='',
            basement_floor_height_m=bfh, basement_floor_height_conf='추정', parapet_m=PARAPET, parapet_conf=PARAPET_CONF,
            top_y=round(101.4 - ELEV_DATUM, 1), top_y_conf='관측 (원 내부 VWorld DSM 중앙값 101.4 m = 벽 윗끝)',
            top_max_y=round(101.4 - ELEV_DATUM, 1), lowest_ground_y=round(56.4 - ELEV_DATUM, 1), lowest_ground_y_conf='관측',
            area_m2=round(3.14159 * 5.43 ** 2, 1), center_conf='관측', radius_m_conf='관측 (OSM 원 맞춤, ±0.5 m)',
            note='지면에서 올라오는 원통. 블록 #53(113.7 m)은 원통을 가로지르는 폭 약 3 m, 길이 약 22 m의 띠 모양 구조물로, 정체는 미확인'))
    return out



# ---- official values (building register etc.), Reference/official_overrides.json ----
OVR_FIELDS = {'floors_above': '지상 층수', 'floors_below': '지하 층수', 'height_m': '높이(1층 바닥에서 주 지붕 끝까지)', 'building_area_m2': '건축면적', 'gross_floor_area_m2': '연면적'}
OVR_LIMIT = dict(floor_height=(2.6, 5.0), height_m=2.0, area=0.10)   # beyond these the value is not applied without "force": true
_ovp = os.path.join(out_dir, 'official_overrides.json')
OVR = json.load(open(_ovp, encoding='utf-8')) if os.path.exists(_ovp) else dict(overrides=[])
ovr_log = []


def apply_official(e):
    """Apply official values to building e. Observed values are kept in observed_values; big differences are warnings, not silent changes."""
    for o in [o for o in OVR['overrides'] if o['code'] == e['code']]:
        f, val, force = o['field'], o['value'], o.get('force', False)
        tag = f"{e['code']} {f}={val}"
        if f not in OVR_FIELDS or o.get('block_id') or not o.get('source') or not o.get('checked'):
            ovr_log.append(dict(item=tag, result='거부', why='field가 목록에 없거나 block_id를 썼거나 source/checked가 비어 있음'))
            continue
        conf = f"확정 ({o['source']}, 확인 {o['checked']})"
        blocks = e.get('blocks', [])
        main = next((k for k in blocks if k['kind'] == 'main' and k['shape'] == 'prism'), None)
        keep = e.get('observed_values', {})
        if f in ('building_area_m2', 'gross_floor_area_m2'):
            have = e.get('footprint_corrected_area_m2') if f == 'building_area_m2' else None
            e.setdefault('official', {})[f] = dict(value=val, conf=conf)
            if have and abs(val / have - 1) > OVR_LIMIT['area']:
                ovr_log.append(dict(item=tag, result='기록, 경고', why=f'관측 외곽선 면적 {have} m2와 {abs(val / have - 1):.0%} 차이. 외곽선은 바꾸지 않음'))
            else:
                ovr_log.append(dict(item=tag, result='기록', why='면적은 비교용으로만 기록(외곽선을 바꾸지 않음)'))
            continue
        if main is None:
            ovr_log.append(dict(item=tag, result='거부', why='main 블록이 없음'))
            continue
        slab = main['top_y'] - main['parapet_m']
        if f == 'floors_below':
            keep.setdefault('floors_below', e['floors_below'])
            e['floors_below'], e['floors_conf'] = val, conf
            for k in blocks:
                if not k['supported_by'] and k['shape'] in ('prism', 'cylinder') and k['floors_below']:
                    keep.setdefault(f"{k['block_id']}.floors_below", k['floors_below'])
                    k['floors_below'], k['floors_below_conf'] = val, conf if k is main else '추정 (건물 지하 층수 적용, 공식 값)'
            e['observed_values'] = keep
            ovr_log.append(dict(item=tag, result='적용', why='지하 층수. 높이는 바뀌지 않음'))
            continue
        if f == 'floors_above':
            fh = round((slab - main['ground_floor_y']) / val, 3)
            if not OVR_LIMIT['floor_height'][0] <= fh <= OVR_LIMIT['floor_height'][1] and not force:
                ovr_log.append(dict(item=tag, result='보류(경고)', why=f'관측 슬래브로 나누면 층고 {fh} m. 범위 밖이라 적용하지 않음("force": true로 강제)'))
                continue
            keep.setdefault('floors_above', e['floors_above'])
            keep.setdefault(f"{main['block_id']}.floors_above", main['floors_above'])
            keep.setdefault(f"{main['block_id']}.floor_height_m", main['floor_height_m'])
            e['floors_above'], e['floors_conf'] = val, conf
            main.update(floors_above=val, floors_above_conf=conf, floor_height_m=fh, floor_height_conf='관측 계산 ((관측 슬래브 - 1층 바닥) / 공식 층수)')
            e['observed_values'] = keep
            ovr_log.append(dict(item=tag, result='적용', why=f'main 블록 층고 {keep[main["block_id"] + ".floor_height_m"]} -> {fh} m. 지붕 높이와 옥탑은 그대로'))
            continue
        if f == 'height_m':
            new_top = round(main['ground_floor_y'] + val, 2)
            d = new_top - main['top_y']
            if abs(d) > OVR_LIMIT['height_m'] and not force:
                ovr_log.append(dict(item=tag, result='보류(경고)', why=f'관측 top_y {main["top_y"]}와 {d:+.1f} m 차이. 적용하지 않음("force": true로 강제)'))
                continue
            keep.setdefault(f"{main['block_id']}.top_y", main['top_y'])
            keep.setdefault(f"{main['block_id']}.floor_height_m", main['floor_height_m'])
            keep.setdefault('height_above_ground_floor_m', e.get('height_above_ground_floor_m'))
            new_slab = new_top - main['parapet_m']
            main.update(top_y=round(new_top, 1), top_y_conf=conf, floor_height_m=round((new_slab - main['ground_floor_y']) / main['floors_above'], 3), floor_height_conf='관측 계산 ((공식 높이 - 파라펫) / 층수)')
            e['height_above_ground_floor_m'], e['height_conf'] = round(new_slab - main['ground_floor_y'], 1), conf
            moved = []
            for k in blocks:                        # rooftops on the main block move with its slab and keep their own height
                if k['supported_by'] == main['block_id']:
                    keep.setdefault(f"{k['block_id']}.ground_floor_y", k['ground_floor_y'])
                    keep.setdefault(f"{k['block_id']}.top_y", k['top_y'])
                    k['ground_floor_y'] = round(k['ground_floor_y'] + d, 1)
                    k['top_y'] = round(k['top_y'] + d, 1)
                    if k.get('roof'):
                        keep.setdefault(f"{k['block_id']}.roof", dict(k['roof']))
                        k['roof'] = dict(k['roof'], eave_y=round(k['roof']['eave_y'] + d, 1), ridge_y=k['top_y'])
                    moved.append(k['block_id'])
            e['observed_values'] = keep
            ovr_log.append(dict(item=tag, result='적용', why=f'main top_y {d:+.1f} m. 함께 옮긴 옥탑: {", ".join(moved) or "없음"}'))



# ---- door on the wall for entrance points that lie off the walls (brain request 2026-12-08, comparison.md 7) ----
# (code, entrance x, z) -> how to find the door: 'ray' = carry the last OSM line direction on to the first wall it meets,
# 'wall' = a point at fraction t along one wall edge, 'circle' = the point lies on a cylinder block
DOORS = {
    ('B01_Heunghak', 45.65, 67.85): dict(how='ray', a=(45.9, 70.25), b=(45.38, 65.11), floor='1F', basis='OSM 계단 way/1416050581이 N벽을 지나는 점(OSM 출입구 노드는 보정 외곽선 안쪽)', conf='추정 (±2 m)'),
    ('B05_Jideok', -27.027, -22.52): dict(how='wall', block='B05_Jideok#90', edge=8, t=0.64, floor='1F',
                                         basis='항공사진(2026-12-08): N벽을 따라 약 22 m 길이의 회색 띠(난간 있는 경사로·캐노피로 보임), 공식 사진 N면: 3개 구간 폭 캐노피 아래 유리문. 문은 띠의 가운데로 놓음. 벽 앞 지면은 Y 12.3~12.5라 벽 바로 앞에서는 오르는 높이가 약 1.5~1.7 m',
                                         conf='추정 (벽을 따라 ±4 m)'),
    ('B07_Library', 0.24, -79.0): dict(how='circle', block='B07_Library#cylinder', floor='1F', basis='점이 원통 벽 위에 있음(공식 사진: 원통 아래 유리 출입구)', conf='추정 (±2 m)'),
    ('B08_Baeyang', -39.542, -102.465): dict(how='ray', a=(-38.97, -101.01), b=(-39.54, -102.47), floor='1F', skip=('B08_Baeyang#33',),
                                            basis='OSM 보도 way/1416050571 끝 방향을 이어 포르티코(#33)를 지나 파빌리온 N벽에 닿는 점', conf='추정 (±2 m)'),
    ('B08_Baeyang', -62.533, -77.847): dict(how='wall', block='B08_Baeyang#26', edge=6, t=0.03, floor='B3',
                                            basis='사용자 제공 거리뷰 4(2026-06): 86길 끝 정면(방위 약 105~112도)에 서북서를 향한 파란 틀 유리문이 길과 같은 높이로 보임(위 석재 건물에 "배양관" 글자). '
                                                  '서북서를 향한 변은 #26 W변(변 6)이고 문은 그 북쪽 끝(NW 모서리에서 약 1 m). 문 앞 지형 10.3 = B3 바닥 10.3 (2026-12-14)',
                                            conf='추정 (변은 사진 방향으로 판정, 위치는 모서리 쪽 ±4 m. 이 구역 모델 외곽선은 실제와 5~9 m 어긋날 수 있음)'),
    ('B05_Jideok', -33.156, -79.202): dict(how='wall', block='B05_Jideok#75', edge=3, t=0.15, floor='1F',
                                          basis='OSM 보도 way/1416050570 끝점(남쪽에서 서쪽 통로를 따라 와서 끝남)에서 가장 가까운 S벽(#75 변 3, SW 모서리에서 약 2 m). VWorld DSM에서도 실제 S면이 z 약 -75로 보도 끝 바로 북쪽. 문 앞 지형 14.7~14.8 = 1층 14.7 (2026-12-14 문, 2026-12-15 1층 다시 판정)',
                                          conf='추정 (S벽인 것은 보도 끝 위치로 판단, 벽 위 위치 ±4 m. 사진 없음)',),
    ('B09_Club', -19.35, 17.12): dict(how='wall', block='B09_Club#162', edge=3, t=0.177, floor='B1',
                                      basis='층 높이 맞춤 추론(2026-12-14): 북측 보도·차로(sv/1_driveway)가 북벽 앞 2.2에서 서쪽으로 계속 올라 W벽 옆 z 약 16.7에서 B1 바닥 4.1과 같아짐(W벽 1 m 밖 VWorld 지형 4.1). '
                                            '북벽 앞 지면(1.3~3.2)은 B2(0.2)보다 1.1 m 이상, B1(4.1)보다 0.9 m 이상 달라 북벽 위 문으로는 맞지 않음',
                                      conf='추정 (사진 근거 없음, 높이로만 고른 자리. W벽 위 위치 ±5 m. 문이 실제로 없을 수도 있음)'),
}


def floor_y(b, f):
    main = next(k for k in b['blocks'] if k['kind'] == 'main')
    g = main['ground_floor_y']
    if f.startswith('B'):
        return round(g - int(f[1:]) * b['basement_floor_height_m'], 2)
    return round(g + (int(f[:-1]) - 1) * main['floor_height_m'], 2)


def place_doors(e):
    for en in e.get('entrances', []):
        d = DOORS.get((e['code'], en['x'], en['z']))
        if not d:
            continue
        if d['how'] == 'none':
            en['door_note'] = d['note']
            continue
        walls = [(k['block_id'], i, p, q) for k in e['blocks'] if k['shape'] == 'prism' and not k['supported_by'] and k['block_id'] not in d.get('skip', ())
                 and (k['mass_status'] == 'include' or k.get('kind') == 'portico') for i, (p, q) in enumerate(zip(k['footprint'], k['footprint'][1:] + k['footprint'][:1]))]
        hit = None
        if d['how'] == 'ray':
            ux, uz = d['b'][0] - d['a'][0], d['b'][1] - d['a'][1]
            for bid, i, p, q in walls:
                ex, ez = q['x'] - p['x'], q['z'] - p['z']
                den = ux * ez - uz * ex
                if abs(den) < 1e-9:
                    continue
                t = ((p['x'] - d['a'][0]) * ez - (p['z'] - d['a'][1]) * ex) / den
                s = ((p['x'] - d['a'][0]) * uz - (p['z'] - d['a'][1]) * ux) / den
                if t > 0 and 0 <= s <= 1 and (hit is None or t < hit[0]):
                    hit = (t, bid, i, d['a'][0] + ux * t, d['a'][1] + uz * t)
        elif d['how'] == 'wall':
            bid, i, p, q = next(w for w in walls if w[0] == d['block'] and w[1] == d['edge'])
            hit = (0, bid, i, p['x'] + (q['x'] - p['x']) * d['t'], p['z'] + (q['z'] - p['z']) * d['t'])
        else:
            hit = (0, d['block'], -1, en['x'], en['z'])
        if hit is None:
            print('door: no wall met for', e['code'], en['x'], en['z'])
            continue
        _, bid, i, x, z = hit
        fy = d.get('door_y', floor_y(e, d['floor']))
        en.update(door_block_id=bid, door_edge=i, door_x=round(x, 2), door_z=round(z, 2), door_floor=d['floor'], door_floor_y=fy,
                  door_rise_m=round(fy - en['ground_y'], 2) if 'ground_y' in en else -1, door_basis=d['basis'], door_conf=d['conf'])
        if 'door_y' in d:
            en.update(door_floor_y_conf=d['door_y_conf'], door_floor_y_note=f"{d['floor']} 바닥 모델 값 {floor_y(e, d['floor'])}과 다름")


bl = [nodes[r] for r in ways[BOUNDARY][0]]
BLAT = (min(q[0] for q in bl), max(q[0] for q in bl))
BLON = (min(q[1] for q in bl), max(q[1] for q in bl))

features = []
footprints = {}
local = dict(buildings=[], unidentified_buildings=[], surrounding_buildings=[], areas=[], lines=[], points=[])
KEEP = ('building', 'highway', 'leisure', 'amenity', 'landuse', 'barrier', 'natural', 'man_made')
for wid, (refs, tags, ver, ts) in ways.items():
    if not any(k in tags for k in KEEP):
        continue
    pts = [nodes[r] for r in refs if r in nodes]
    if len(pts) != len(refs) or not any(in_bbox(p) for p in pts):
        continue
    closed = refs[0] == refs[-1] and len(refs) >= 4
    is_area = closed and 'highway' not in tags
    if wid == BOUNDARY:
        role = 'campus_boundary'
    elif wid in OSM_TO_SPEC:
        role = 'campus_building'
    elif wid in MERGED_PARTS:
        role = 'campus_building_part'
    elif wid in UNIDENTIFIED:
        role = 'unidentified_building'
    elif wid in NEIGHBOR_SCHOOL:
        role = 'neighbor_school'
    elif 'building' in tags:
        role = 'surrounding_building'
    elif tags.get('leisure') == 'pitch' and tags.get('name') == '대운동장':
        role = 'campus_feature'
    else:
        inside = all(BLAT[0] <= p[0] <= BLAT[1] and BLON[0] <= p[1] <= BLON[1] for p in pts)
        role = 'campus_feature' if inside and tags.get('highway') in ('service', 'steps', 'footway') else 'context'
    props = dict(osm_id=f'way/{wid}', osm_version=int(ver), osm_timestamp=ts, role=role, **tags)
    if wid in OSM_TO_SPEC:
        s = OSM_TO_SPEC[wid]
        props.update(code=s['code'], map_no=s['map_no'], name_ko=s['name'])
    if wid in MERGED_PARTS:
        props.update(code=MERGED_PARTS[wid], merged_into=MERGED_PARTS[wid])
    coords = [[p[1], p[0]] for p in pts]
    geom = dict(type='Polygon', coordinates=[coords]) if is_area else dict(type='LineString', coordinates=coords)
    features.append(dict(type='Feature', id=f'way/{wid}', properties=props, geometry=geom))

    lp = [to_local(*p) for p in pts]
    if not is_area:
        local['lines'].append(dict(osm_id=f'way/{wid}', role=role, kind=tags.get('highway', ''), name=tags.get('name', ''),
                                   points=[xz(p) for p in lp], tags=tags))
        continue
    ring = lp[:-1]
    if ring_area(ring) < 0:
        ring = ring[::-1]  # CCW seen from above (+Y)
    geo = dict(footprint=[xz(p) for p in ring], area_m2=round(ring_area(ring), 1), centroid=xz(centroid(ring)))
    if role == 'campus_building':
        footprints[wid] = (ring, geo)
    elif role == 'campus_building_part':
        parts.setdefault(MERGED_PARTS[wid], []).append(dict(osm_id=f'way/{wid}', **geo))
    elif role == 'unidentified_building':
        u = dict(osm_id=f'way/{wid}', **UNIDENTIFIED[wid], obb=obb(ring), **geo,
                 status='관측 기반 추정: B06_Nuri의 일부 (지붕 73.8 m = 누리관 7층부 73.7 m, 맞붙어 있음). P2에서 B06과 합쳐 모델링 권장', belongs_to='B06_Nuri')
        v = VW.get(UNIDENTIFIED[wid]['code'], {})
        if v:
            u.update(roof_main_elev_m=v['roof_main_m'], ground_elev_m=v['ground_floor_elev_m'],
                     height_m=round(v['roof_main_m'] - v['ground_floor_elev_m'], 1), height_conf='관측 (VWorld 3D)',
                     footprint_corrected=v.get('footprint_vworld', []), footprint_corrected_area_m2=v.get('footprint_vworld_area_m2', 0),
                     footprint_corrected_basis='VWorld 3D 메시에서 DSM-DTM>=3 m 셀 경계 추적 (vworld_measurements.json)')
        local['unidentified_buildings'].append(u)
    elif role in ('surrounding_building', 'neighbor_school'):
        local['surrounding_buildings'].append(dict(
            osm_id=f'way/{wid}', role=role, name=tags.get('name', ''), kind=tags.get('building', ''),
            levels=num(tags.get('building:levels')), height_m=num(tags.get('height')),
            height_source='OSM height tag' if tags.get('height') else '없음', obb=obb(ring), **geo, tags=tags))
    else:
        local['areas'].append(dict(osm_id=f'way/{wid}', role=role, name=tags.get('name', ''),
                                   kind=tags.get('leisure') or tags.get('landuse') or tags.get('amenity') or '', **geo, tags=tags))

for s in SPECS:
    off = OFFICIAL[s['official']] if s['official'] else dict(marker=s['marker'], floors_above=None, floors_below=None)
    fa = off['floors_above'] if off['floors_above'] is not None else s.get('floors_above_est')
    fb = off['floors_below'] if off['floors_below'] is not None else 0
    floors_conf = ('확정 (seoil.ac.kr 층별 안내)' if off['floors_above'] is not None else
                   '미확인 (게이트 자리에 3 m 이상 구조물 없음, 작은 부스 유무 미확인)' if s['code'] == 'B10_MainGate' else '추정 (높이 14.2 m / 층고 약 3.3 m, 층수 미확보)')
    e = dict(code=s['code'], map_no=s['map_no'], name=s['name'], name_en=s['name_en'],
             osm_id=f"way/{s['osm']}" if s['osm'] else '',
             outline_status='OSM' if s['osm'] else ('VWorld 3D (OSM 외곽선 없음)' if s['code'] == 'B11_Kindergarten' else '미확보 (OSM 외곽선 없음, 위치는 공식 마커)'))
    if s['osm']:
        ring, geo = footprints[s['osm']]
        e.update(geo, obb=obb(ring))
        if parts.get(s['code']):
            e.update(osm_parts=[dict(osm_id=e['osm_id'], role='primary')] + [dict(osm_id=q['osm_id'], role='merged', area_m2=q['area_m2'], footprint=q['footprint']) for q in parts[s['code']]],
                     merged_note='OSM way 1079180604(구 U01)를 이 건물의 7층 주동으로 통합(브레인 결정 2026-12-02). 근거: VWorld 지붕고 73.8 m = 누리관 7층부 73.7 m, 맞붙어 있음. GIS건물통합정보 건축면적 997.6 m2도 통합 규모와 부합')
    elif s['code'] == 'B11_Kindergarten' and VW.get('B11_Kindergarten', {}).get('footprint_vworld'):
        fpv = [(q['x'], q['z']) for q in VW['B11_Kindergarten']['footprint_vworld']]
        e.update(footprint=[xz(q) for q in fpv], area_m2=round(ring_area(fpv), 1), centroid=xz(centroid(fpv)), obb=obb(fpv),
                 footprint_source='VWorld 3D 보정 외곽선(vworld_measurements.json). OSM에 없음')
    else:
        e.update(footprint=[], area_m2=0, centroid=xz(to_local(*off['marker'])), obb=dict(length=0, width=0, azimuth_deg=0))
    above = round(fa * s['floor_height_m'] + PARAPET, 1)
    e.update(
        official_marker=xz(to_local(*off['marker'])),
        floors_above=fa, floors_below=fb, floors_conf=floors_conf,
        floor_height_m=s['floor_height_m'], basement_floor_height_m=BASEMENT_FLOOR_HEIGHT, parapet_m=PARAPET,
        floor_height_conf='추정 (buildings.md 2절)',
        height_above_ground_floor_m=above,
        height_conf='상한 확정(≤40 m), 값은 추정' if s['code'] == 'B02_Hocheon' else '추정 (층수 × 층고 + 파라펫)',
        roof_type=s['roof_type'], roof_notes=s['roof_notes'], facade_notes=s['facade_notes'],
        ground_floor_elev_m=s['ground_elev'], ground_floor_elev_min_m=s['ground_range'][0], ground_floor_elev_max_m=s['ground_range'][1],
        ground_floor_y=round(s['ground_elev'] - ELEV_DATUM, 1), ground_floor_elev_conf='추정 (terrain.md 2절)',
        entrances=s['entrances'])
    bh = BASEMENT_H.get(s['code'])
    if bh:
        e.update(basement_floor_height_m=bh[0], basement_floor_height_conf=bh[1])
    v = VW.get(s['code'])
    if v and s['code'] in GROUND_FIX:                 # first-floor level decided after the road-view comparison
        v = dict(v, ground_floor_elev_m=GROUND_FIX[s['code']][0])
    if v:
        prev = dict(floor_height_m=e['floor_height_m'], height_above_ground_floor_m=e['height_above_ground_floor_m'],
                    ground_floor_elev_m=e['ground_floor_elev_m'], note='P0 1차 추정값 (2026-12-02 1차 커밋)')
        g0 = v['ground_floor_elev_m']
        e.update(ground_floor_elev_m=g0, ground_floor_elev_min_m=v['ground_floor_range'][0], ground_floor_elev_max_m=v['ground_floor_range'][1],
                 ground_floor_y=round(g0 - ELEV_DATUM, 1), ground_floor_elev_conf=GROUND_FIX[s['code']][1] if s['code'] in GROUND_FIX else '관측 (VWorld DEM/3D, vworld_measurements.json)',
                 lowest_exposed_floor=v['lowest_exposed_floor'], lowest_exposed_elev_m=v['lowest_exposed_elev_m'],
                 lowest_exposed_y=round(v['lowest_exposed_elev_m'] - ELEV_DATUM, 1), prev_estimate=prev, vworld_basis=v['basis'])
        if v['roof_main_m'] is not None:
            e.update(roof_main_elev_m=v['roof_main_m'], roof_top_elev_m=v['roof_top_m'],
                     height_above_ground_floor_m=round(v['roof_main_m'] - g0, 1),
                     height_top_above_ground_floor_m=round(v['roof_top_m'] - g0, 1),
                     height_conf='관측 (VWorld 3D 주 지붕고 - 1층 바닥)' + (' / 서울시 40 m 상한과 일치' if s['code'] == 'B02_Hocheon' else ''))
        else:
            e.update(height_above_ground_floor_m=0, height_conf='관측 (3 m 이상 구조물 없음). 작은 부스 유무는 미확인')
        if v['floor_height_m']:
            n = 6 if s['code'] == 'B08_Baeyang' else e['floors_above']  # Baeyang: main roof is the 6-storey wing
            e.update(floor_height_m=round((v['roof_main_m'] - PARAPET - g0) / n, 2), floor_height_conf='관측 계산 ((주 지붕고 - 파라펫 - 1층 바닥) / 지상 층수)')
        if v.get('footprint_vworld'):
            e.update(footprint_corrected=v['footprint_vworld'], footprint_corrected_area_m2=v['footprint_vworld_area_m2'],
                     footprint_corrected_basis='VWorld 3D 모형에서 DSM-DTM>=3 m인 칸을 모은 뒤 건물 주축에 맞춰 직선으로 정리 (관측 기반 정리). 원본 OSM 외곽선은 footprint에 보존',
                     footprint_corrected_measured=v['footprint_vworld_measured'], outline_axes_deg=v['outline_axes_deg'],
                     outline_axes_source=v['outline_axes_source'], outline_chord_axis_deg=v['outline_chord_axis_deg'],
                     blocks_note='blocks[]: P1 생성기 규격. kind = main/wing/pavilion/rooftop/stair_core, shape = prism/cylinder. 관측 지붕고 = 벽 윗끝 = top_y (2026-12-04 규칙). 지붕 슬래브 = top_y - parapet_m, floor_height_m = (슬래브 Y - ground_floor_y) / floors_above, 즉 top_y = ground_floor_y + floors_above x floor_height_m + parapet_m. 박공은 top_y = ridge_y, 파라펫 0. mass_status가 hold인 블록은 압출하지 않음(hold_reason 참조). 원통은 center + radius_m, footprint 생략. supported_by = 옥탑을 받치는 지상 블록의 block_id(지상 블록은 빈 문자열). 지상 블록 footprint는 옥탑 아래까지 포함하고, 이웃 지상 블록과 같은 경계를 쓴다(틈·겹침 없음). footprint_measured = 정리 전 칸 경계.')
    # entrances added 2026-12-04 for the P1 walk test (comparison.md 6). Ground heights read from the stored VWorld terrain
    VWG = 'VWorld 지형 2026-12-02 (관측, vw_grid.json에서 읽음)'
    ADD = {
        'B04_Seoil': [dict(x=14.38, z=-38.69, source='공식 캠퍼스맵 사진 N면(중앙 돌출 포치, 기둥 + 유리문, 앞에 계단) + VWorld 포치 매스(57.7 m)', floor='1F', floor_conf='추정 (문 앞 포치 바닥 Y 14.2 = 1층 14.0)',
                           conf='추정 (문은 #79 N벽 가운데, 포치 안쪽으로 놓음. ±2 m)', note='주 출입구. 포치 앞 마당은 Y 13.0으로 약 1.2 m 계단', ground_elev_m=54.2, ground_y=14.2, ground_elev_source=VWG)],
        'B07_Library': [dict(x=0.24, z=-79.0, source='공식 캠퍼스맵 사진 N면(원통 아래 유리 출입구, 원통은 띠창 11단 + 출입구층)', floor='1F', floor_conf='추정 (원통 출입구층 = 1층, 1층 바닥 16.4로 정함. comparison.md 27)',
                            conf='추정 (원통 북쪽 끝으로 놓음. ±2 m)', note='주 출입구. 원통 계단 타워의 출입구층. 서쪽 광장(Y 19.2~19.7)은 2층(약 20.1)과 이어질 것으로 보이나 출입구 위치는 미확보', ground_elev_m=56.4, ground_y=16.4, ground_elev_source=VWG)],
        'B08_Baeyang': [dict(x=-42.5, z=-107.97, source='공식 캠퍼스맵 사진 N면(2개 층 높이 열주 포르티코 안 유리문) + VWorld: 벽 앞 27.6 m 매스(#33) = 포르티코', floor='1F', floor_conf='추정 (문 앞 지면 Y 19.4 = 1층 19.3)',
                            conf='추정 (문은 파빌리온 #4 N벽 가운데로 놓음. ±2 m)', note='주 출입구. 포르티코(#33) 밑을 지나 들어감', ground_elev_m=59.4, ground_y=19.4, ground_elev_source=VWG)],
        'B09_Club': [dict(x=-9.35, z=1.83, status='candidate', source='대학저널 2021(2층 주 출입구, 잔디마당 연결)', floor='2F', floor_conf='추정 (운동장 쪽 지면 Y 12.0 = 2층 바닥 11.9)',
                         conf='추정 (운동장을 향한 #162 E벽에 있다는 것만 앎. 위치는 벽 가운데로 놓음)', note='주 출입구(2층). 정확한 위치는 미확보라 후보. 지면 높이는 넣지 않음')],
        # 2026-12-11: user-provided Naver street-view captures (outside the repo). Positions are view rays crossed with model walls
        'B01_Heunghak': [dict(x=15.0, z=77.0, status='candidate', source='사용자 제공 거리뷰 2(2026-02 촬영)', floor='B2',
                              floor_conf='추정 (문 앞 지면 Y 0.4 = B2 0.2 부근, 도로와 같은 높이)',
                              conf='추정 (±3 m. 시선 방위 118~140도와 흥학관 W벽 연장선의 교점)', use='보행',
                              note='흰 석재 저층 매스("知行結合 初志一貫" 글자) 아래 서쪽을 향한 유리 출입구. 대계단 남쪽 바로 옆. '
                                   '이 매스는 모델 외곽선(북쪽 끝 z 70) 밖이라 모델에 없음(streetview_features.json feature/motto_mass)',
                              ground_elev_m=40.4, ground_y=0.4, ground_elev_source=VWG)],
        'B06_Nuri': [dict(x=-65.5, z=-66.0, status='candidate', source='사용자 제공 거리뷰 4(2026-06 촬영)', floor='미확인',
                          floor_conf='미확인 (문 앞 지면 Y 8.3, 1층 9.5와 1.2 m 차. 문 앞 단차는 사진에서 안 보임)',
                          conf='추정 (±5 m. 시선 방위 약 76~88도와 모델 W벽의 교점)', use='보행',
                          note='86길 쪽 흰 둥근 기둥 2개 뒤 유리 출입구(길과 같은 높이로 보임). 위는 유리 커튼월 매스',
                          ground_elev_m=48.3, ground_y=8.3, ground_elev_source=VWG),
                     dict(x=-60.5, z=-73.0, status='candidate', source='사용자 제공 거리뷰 3(2026-03 촬영)', floor='미확인',
                          floor_conf='미확인 (문 앞 지면 Y 10.1)', conf='추정 (±5 m. 어느 건물 문인지도 추정: 누리관 남쪽 끝 또는 배양관 북서 모서리)', use='보행',
                          note='86길 끝 필로티 통로 입구 오른쪽, 석재 기둥 + 파란 틀 유리 벽 아래 유리문. 출입 경로: 86길 끝 문틀 -> 필로티 통로(OSM 보도 way/1416050568) -> 오른쪽 계단(outdoor_stairs sv/3_pilotis_stairs)',
                          ground_elev_m=50.1, ground_y=10.1, ground_elev_source=VWG)],
    }
    UPD = {
        'B01_Heunghak': {1: dict(x=45.65, z=67.85, osm_x=44.718, osm_z=62.919, ground_y=7.1, ground_elev_m=47.1, ground_elev_source='VWorld 지형 (vw_grid.json, 2026-12-14 읽음, 관측)',
                                 access='OSM 계단 way/1416050581(북쪽 6.8에서 남쪽 문 쪽으로 오름)', access_conf='OSM',
                                 point_note='2026-12-14: OSM 출입구 노드(44.7, 62.9)가 모델 외곽선 안이라 문(N벽, 45.56, 66.85) 1 m 밖으로 옮김. 원래 점은 osm_x/osm_z'),
                         0: dict(use='차량 (지하주차장 출입)', use_source='사용자 제공 거리뷰 1(2026-02 촬영)',
                                 use_conf='관측 (사진에 "OUT / 지하주차장 / IN" 표지와 출구 차단기. 시선과 W벽 교점 약 (7.4, 59.5)로 OSM 점과 1.3 m 차)',
                                 note='서측, 정문 쪽. 지면 레벨 = B2. 거리뷰 1에서 이 자리는 지하주차장 차량 출입구로 보임(보행 문은 확인 못 함)')},
        'B05_Jideok': {0: dict(floor='1F', floor_conf='추정 (공식 사진: 문이 앞 지면보다 높고 흰 난간벽의 경사로 또는 계단이 있음. 벽 앞 지면 Y 12.3~12.5, 1층 14.7(2026-12-15 판정))',
                               note='북측. 문은 1층(14.7), 벽 앞 지면(Y 12.3~12.5)에서 경사로로 약 2.2~2.4 m 오름(공식 사진 판독 약 2.0 ±0.5, environment.json structure/jideok_ramp). OSM 보도 끝(11.5)부터는 약 3.2 m')},
        'B09_Club': {0: dict(x=-19.35, z=17.12, osm_x=-11.597, osm_z=21.987, ground_y=4.1, ground_elev_m=44.1, ground_elev_source='VWorld 지형 (vw_grid.json, 2026-12-14 읽음, 관측)',
                             floor='B1', floor_conf='추정 (층 높이 맞춤 추론. 아래 door_basis)',
                             access='경사 차로 겸 보도(outdoor_stairs sv/1_driveway, 기울기 약 0.1). 계단·다리 없음(거리뷰 1에서 차로와 그 동쪽 난간벽만 보임)', access_conf='추정 (거리뷰 1, VWorld 지형)',
                             point_note='2026-12-14: 점을 OSM 보도 끝(-11.6, 22.0, 지면 2.2)에서 차로가 B1 높이에 닿는 W벽 1 m 밖으로 옮김. 원래 점은 osm_x/osm_z',
                             note='북서측. 북쪽 보도·차로를 따라 올라와 W벽 B1 문으로 들어가는 것으로 추정. 문 앞을 보여 주는 사진은 없음(comparison.md 5-3, 6)')},
        'B08_Baeyang': {1: dict(use='보행 (유리문)', use_source='사용자 제공 거리뷰 4(2026-06 촬영)', use_conf='관측 (86길 끝 정면에 파란 틀 유리문. 차량 출입구는 보이지 않음)',
                                floor='B3', floor_conf='추정 (문 앞 지형 10.3 = B3 바닥 10.3)', note='북서측, 86길 끝. 길 높이(B3)의 보행 유리문(2026-12-14: 이전 "차량 진입"을 고침)')},
    }
    for i, u in UPD.get(s['code'], {}).items():
        e['entrances'][i] = dict(e['entrances'][i], **u)
    e['entrances'] = e['entrances'] + ADD.get(s['code'], [])
    if s['code'] == 'B06_Nuri':
        e['entrance_note'] = ('공식 사진 N면에 "창 없는 코어 아래 유리 현관, 옆에 둥근 기둥의 필로티"가 있으나 어느 벽인지 근거가 없어 출입구를 비웠음. N면은 공공도로에서 보이지 않음. '
                              '2026-12-11 사용자 제공 거리뷰 3·4: 86길 끝(남서쪽)에 "누리관" 글자의 창 없는 짙은 회색 탑, 그 아래 둥근 기둥 필로티 통로, 길가 유리 출입구가 있어 '
                              '공식 사진과 같은 곳일 수 있음(추정). 후보 출입구 2개를 넣음(status=candidate)')
    if s['code'] == 'B02_Hocheon':                  # seen on the road view; no ground height, so it must not be used as a terrain control point
        e['entrances'] = e['entrances'] + [dict(x=28.0, z=117.0, status='candidate', source='카카오 로드뷰 2026-07 (comparison.md B1)', conf='추정 (±2 m, 화면 방향과 모델 벽의 교점)',
                                                note='W면 저층부 안쪽으로 들어간 유리 출입구. OSM 출입구 노드(24.6, 105.0)는 그대로 둠. 지면 높이 없음')]
    e['blocks'] = gen_blocks(s['code'], v, e)
    g = GIS.get(s['code'])
    if g:
        e['gis_building_info'] = g
    if e.get('blocks'):
        place_doors(e)
    apply_official(e)
    local['buildings'].append(e)

for nid, tg in node_tags.items():
    p = nodes[nid]
    if not in_bbox(p) or not any(k in tg for k in ('entrance', 'amenity', 'highway', 'barrier', 'natural', 'man_made')):
        continue
    features.append(dict(type='Feature', id=f'node/{nid}', properties=dict(osm_id=f'node/{nid}', role='point', **tg),
                         geometry=dict(type='Point', coordinates=[p[1], p[0]])))
    kind = 'entrance' if 'entrance' in tg else (tg.get('amenity') or tg.get('highway') or tg.get('barrier') or '')
    local['points'].append(dict(osm_id=f'node/{nid}', source='OSM', name=tg.get('name', ''), kind=kind,
                                **xz(to_local(*p)), tags=tg))

code_by_official = {s['official']: s['code'] for s in SPECS}
for name, off in OFFICIAL.items():
    lat, lon = off['marker']
    features.append(dict(type='Feature', id=f'seoil-marker/{name}',
                         properties=dict(role='official_marker', name=name, code=code_by_official.get(name, ''),
                                         source='https://www.seoil.ac.kr/campusMap/seoil/4/view.do'),
                         geometry=dict(type='Point', coordinates=[lon, lat])))
    local['points'].append(dict(osm_id='', source='seoil.ac.kr campus map marker', name=name, kind='official_marker',
                                code=code_by_official.get(name, ''), **xz(to_local(lat, lon))))

bnd = next(a for a in local['areas'] if a['role'] == 'campus_boundary')
meta = dict(
    origin=dict(lat=LAT0, lon=LON0, definition='center of the bounding box of OSM way 416825608 (campus boundary)'),
    units='metre', axes=dict(x='east', y='up', z='north'),
    elevation_datum_m=ELEV_DATUM,
    y_definition='Y = 해발고도(m) - 40.0. 2026-12-02 브레인 결정으로 48.0에서 변경(정문 해발 39.9 m -> Y -0.1). README 좌표계 절.',
    projection='local tangent plane on WGS84: x=(lon-lon0)*KX, z=(lat-lat0)*KZ, KX=N*cos(lat0)*pi/180, KZ=M*pi/180 (N, M = prime-vertical / meridional radii at lat0). Error < 1 cm within 300 m of the origin.',
    KX_m_per_deg_lon=round(KX, 4), KZ_m_per_deg_lat=round(KZ, 4),
    winding='footprints are open rings (no repeated last vertex), counter-clockwise seen from above (+Y)',
    json_shape='JsonUtility-friendly: points are {x,z} objects; tags objects are informational and can be ignored',
    source='OpenStreetMap API 0.6 map call (c) OpenStreetMap contributors, ODbL 1.0; floors/markers from seoil.ac.kr campus map',
    retrieved='2026-12-02',
    official_overrides='official_overrides.json의 값 ' + str(len(OVR['overrides'])) + '개. 적용 결과는 official_override_log',
    campus_boundary_area_m2=bnd['area_m2'],
)
json.dump(dict(type='FeatureCollection', features=features), open(f'{out_dir}/campus.geojson', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
meta['official_override_log'] = ovr_log
for x in ovr_log:
    print('official:', x['item'], x['result'], '-', x['why'])
json.dump(dict(meta=meta, **local), open(f'{out_dir}/campus_local.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('origin', LAT0, LON0, 'features', len(features))
for e in local['buildings']:
    print(e['code'], e['area_m2'], e['centroid'], e['obb'], e['floors_above'], e['floors_below'], e['floor_height_m'],
          e['height_above_ground_floor_m'], e['ground_floor_y'], len(e['entrances']))
