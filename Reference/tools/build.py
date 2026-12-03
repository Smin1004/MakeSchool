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
PARAPET_CONF = '추정 (1.2 m 가정. 근거 메모: 지붕 가장자리 셀이 지붕면보다 +1.3~2.9 m로 측정된 건물들이 있음. 호천관 둘레 골조 +4.4 m는 제외)'
BASEMENT_FLOOR_HEIGHT = 3.6
BASEMENT_H = {'B01_Heunghak': (4.1, '관측 계산 (B2 = 도로 40.3, 1F 48.5)'), 'B05_Jideok': (3.2, '관측 계산 (B1 노출 50.8, 1F 54.0)'),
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


BLOCK_KINDS = ('main', 'wing', 'pavilion', 'rooftop', 'stair_core')

BLOCK_NOTE = {'B06_Nuri#102': '받침 기준(95%)을 맞추려고 가장자리를 잘라냄(면적 -4.7%). 잘린 변은 측정값이 아님',
              'B02_Hocheon#279': '보류 블록이라 칸 경계 그대로이며 B02 #283과 약 2.5 m2 겹침(생성하지 않으므로 그대로 둠). include로 바꾸면 겹침부터 정리할 것'}
FP_CONF = {'straightened': '관측 기반 정리 (건물 주축에 맞춘 직선 벽)',
           'straightened_except_spots': '관측 기반 정리 (대부분 건물 주축에 맞춘 직선 벽. 일부 벽은 주축이 아닌 방향이거나 측정 칸 경계)',
           'measured_simplified': '관측 기반 정리 (주축에 맞추지 않고 측정선을 단순화. 주축에 맞추면 면적이 5%를 넘게 바뀜)',
           'measured': '관측 (칸 경계 그대로. 정리하면 면적이 5%를 넘게 바뀌거나 hold 블록)'}


def gen_blocks(code, v, e):
    """Convert VWorld roof blocks into generator blocks (field names agreed with the P1 generator)."""
    g0 = v['ground_floor_elev_m']
    fb, bfh = e['floors_below'], e['basement_floor_height_m']
    src = v.get('blocks', [])
    if not src:
        return []
    top = {b['block_id']: b['roof_elev_m'] for b in src}
    out = []
    for b in src:
        kind = b['role']
        if code == 'B03_Sejong' and kind == 'rooftop':
            kind = 'stair_core'
        if code == 'B08_Baeyang' and b['roof_elev_m'] >= 89 and b['area_m2'] >= 150:
            kind = 'pavilion'  # roof_elev is the median of a gabled roof, so floor_height_m comes out large
        roof = b['roof_elev_m']
        if kind in ('rooftop', 'stair_core'):
            mr = top[b['supported_by']]
            gy, floors, fbl, parapet = round(mr - ELEV_DATUM, 1), 1, 0, 0.0
            fh = round(roof - mr, 2)
            gy_conf = '관측 (supported_by 블록의 지붕 슬래브. top_y - parapet_m과 같음)'
            fh_conf = '관측 계산 (블록 지붕고 - supported_by 블록 지붕고)'
        else:
            gy, floors, fbl, parapet = round(g0 - ELEV_DATUM, 1), b['floors_from_1f_est'], fb, PARAPET
            fh = round((roof - g0) / floors, 3)
            gy_conf = '관측 (건물 1층 바닥과 같음)'
            fh_conf = '관측 계산 ((블록 지붕 슬래브 - 1층 바닥) / 층수)'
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
            parapet_m=parapet, parapet_conf=PARAPET_CONF if parapet else '추정 (옥탑은 지붕면까지만 봄)',
            top_y=round(roof - ELEV_DATUM + parapet, 1), top_y_conf='관측 지붕 슬래브 + 추정 파라펫' if parapet else '관측 (VWorld 3D 블록 지붕고 중앙값)',
            mass_status=b['mass_status'], hold_reason=b['hold_reason'],
            top_max_y=round(b['roof_max_elev_m'] - ELEV_DATUM, 1),
            lowest_ground_y=round(b['base_elev_m'] - ELEV_DATUM, 1), lowest_ground_y_conf='관측 (블록 아래 VWorld 지형 하위 10%)',
            area_m2=b['area_m2'], center=b['center'], note='. '.join(t for t in (b['note'], BLOCK_NOTE.get(b['block_id'])) if t)))
    if code == 'B07_Library':
        out.append(dict(
            block_id='B07_Library#cylinder', kind='stair_core', supported_by='', supported_by_conf='', kind_conf='관측 (공식 사진: 청록 유리 원통형 계단 타워)', shape='cylinder',
            center=dict(x=0.24, z=-84.42), radius_m=5.43, footprint=[], footprint_status='curve', footprint_measured=[], footprint_measured_conf='',
            footprint_conf='관측 (OSM 외곽선 곡선부 10점에 원 맞춤)',
            ground_floor_y=round(g0 - ELEV_DATUM, 1), ground_floor_y_conf='관측 (건물 1층 바닥과 같음)',
            floors_above=12, floors_above_conf='관측 (공식 사진: 층마다 유리 띠, 본동과 같은 높이)', floors_below=0, floors_below_conf='확정',
            floor_height_m=round((101.4 - g0) / 12, 3), floor_height_conf='관측 계산 ((101.4 - 1층 바닥) / 12)', mass_status='include', hold_reason='',
            basement_floor_height_m=bfh, basement_floor_height_conf='추정', parapet_m=PARAPET, parapet_conf=PARAPET_CONF,
            top_y=round(101.4 - ELEV_DATUM + PARAPET, 1), top_y_conf='관측 지붕 슬래브(원 내부 VWorld DSM 중앙값 101.4 m) + 추정 파라펫',
            top_max_y=round(101.4 - ELEV_DATUM, 1), lowest_ground_y=round(56.4 - ELEV_DATUM, 1), lowest_ground_y_conf='관측',
            area_m2=round(3.14159 * 5.43 ** 2, 1), center_conf='관측', radius_m_conf='관측 (OSM 원 맞춤, ±0.5 m)',
            note='지면에서 올라오는 원통. 블록 #53(113.7 m)은 원통을 가로지르는 폭 약 3 m, 길이 약 22 m의 띠 모양 구조물로, 정체는 미확인'))
    return out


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
    if v:
        prev = dict(floor_height_m=e['floor_height_m'], height_above_ground_floor_m=e['height_above_ground_floor_m'],
                    ground_floor_elev_m=e['ground_floor_elev_m'], note='P0 1차 추정값 (2026-12-02 1차 커밋)')
        g0 = v['ground_floor_elev_m']
        e.update(ground_floor_elev_m=g0, ground_floor_elev_min_m=v['ground_floor_range'][0], ground_floor_elev_max_m=v['ground_floor_range'][1],
                 ground_floor_y=round(g0 - ELEV_DATUM, 1), ground_floor_elev_conf='관측 (VWorld DEM/3D, vworld_measurements.json)',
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
            e.update(floor_height_m=round((v['roof_main_m'] - g0) / n, 2), floor_height_conf='관측 계산 ((주 지붕 슬래브 - 1층 바닥) / 지상 층수)')
        if v.get('footprint_vworld'):
            e.update(footprint_corrected=v['footprint_vworld'], footprint_corrected_area_m2=v['footprint_vworld_area_m2'],
                     footprint_corrected_basis='VWorld 3D 모형에서 DSM-DTM>=3 m인 칸을 모은 뒤 건물 주축에 맞춰 직선으로 정리 (관측 기반 정리). 원본 OSM 외곽선은 footprint에 보존',
                     footprint_corrected_measured=v['footprint_vworld_measured'], outline_axes_deg=v['outline_axes_deg'],
                     outline_axes_source=v['outline_axes_source'], outline_chord_axis_deg=v['outline_chord_axis_deg'],
                     blocks_note='blocks[]: P1 생성기 규격. kind = main/wing/pavilion/rooftop/stair_core, shape = prism/cylinder. 관측 지붕고 = 지붕 슬래브. floor_height_m = (슬래브 Y - ground_floor_y) / floors_above, top_y = 슬래브 Y + parapet_m = ground_floor_y + floors_above x floor_height_m + parapet_m. mass_status가 hold인 블록은 압출하지 않음(hold_reason 참조). 원통은 center + radius_m, footprint 생략. supported_by = 옥탑을 받치는 지상 블록의 block_id(지상 블록은 빈 문자열). 지상 블록 footprint는 옥탑 아래까지 포함하고, 이웃 지상 블록과 같은 경계를 쓴다(틈·겹침 없음). footprint_measured = 정리 전 칸 경계.')
    e['blocks'] = gen_blocks(s['code'], v, e)
    g = GIS.get(s['code'])
    if g:
        e['gis_building_info'] = g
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
    campus_boundary_area_m2=bnd['area_m2'],
)
json.dump(dict(type='FeatureCollection', features=features), open(f'{out_dir}/campus.geojson', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
json.dump(dict(meta=meta, **local), open(f'{out_dir}/campus_local.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('origin', LAT0, LON0, 'features', len(features))
for e in local['buildings']:
    print(e['code'], e['area_m2'], e['centroid'], e['obb'], e['floors_above'], e['floors_below'], e['floor_height_m'],
          e['height_above_ground_floor_m'], e['ground_floor_y'], len(e['entrances']))
