"""Build Reference/campus.geojson and Reference/campus_local.json from an OSM API dump.

usage: python -I -X utf8 build.py <map.osm> <official_markers.json> <out_dir>
"""
import sys, json, math, xml.etree.ElementTree as ET

osm_path, markers_path, out_dir = sys.argv[1:4]
root = ET.parse(osm_path).getroot()
nodes = {}
node_tags = {}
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
A = 6378137.0
F = 1 / 298.257223563
E2 = F * (2 - F)
phi0 = math.radians(LAT0)
W = math.sqrt(1 - E2 * math.sin(phi0) ** 2)
M = A * (1 - E2) / W ** 3          # meridional radius of curvature
N = A / W                          # prime-vertical radius of curvature
KX = math.radians(1) * N * math.cos(phi0)   # metres per degree of longitude
KZ = math.radians(1) * M                    # metres per degree of latitude


def to_local(lat, lon):
    return (round((lon - LON0) * KX, 3), round((lat - LAT0) * KZ, 3))


def ring_area(pts):  # signed, pts in local xz, not closed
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
    """Minimum-area oriented bounding box (rotating edges). Returns length, width, azimuth of long side (deg from north, clockwise)."""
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
    az = (90 - math.degrees(ang)) % 180
    return round(w, 1), round(h, 1), round(az, 1)


# ---- classification ----
# campus buildings: OSM way id -> metadata. Identification notes live in buildings.md.
CAMPUS_BUILDINGS = {
    '1416050558': dict(key='heunghak', name='흥학관', name_en='Heunghak-gwan', map_no=1),
    '1079180597': dict(key='hocheon', name='호천관', name_en='Hocheon-gwan', map_no=2),
    '1079180598': dict(key='sejong', name='세종관', name_en='Sejong-gwan', map_no=3),
    '1079180601': dict(key='seoil', name='서일관', name_en='Seoil-gwan', map_no=4),
    '1079180602': dict(key='jideok', name='지덕관', name_en='Jideok-gwan', map_no=5),
    '1079180603': dict(key='nuri', name='누리관', name_en='Nuri-gwan', map_no=6),
    '1079180600': dict(key='library', name='도서관', name_en='Library', map_no=7),
    '1079180599': dict(key='baeyang', name='배양관', name_en='Baeyang-gwan', map_no=8),
    '1416050566': dict(key='student_union', name='학생회관(동아리관)', name_en='Student Union (club building)', map_no=9),
    '1079180604': dict(key='unknown_604', name='미확인 (누리관-지덕관 사이)', name_en='Unidentified annex', map_no=None),
}
NEIGHBOR_SCHOOL = {'1079180606', '1079180607', '1079180609', '1079180610', '1079180611', '1079180612'}
FLOORS = json.load(open(markers_path, encoding='utf-8'))  # official site data keyed by name

BBOX = (37.5844, 37.5892, 127.0950, 127.1000)


def in_bbox(p):
    return BBOX[0] <= p[0] <= BBOX[1] and BBOX[2] <= p[1] <= BBOX[3]


features, local = [], dict(buildings=[], context_buildings=[], areas=[], lines=[], points=[])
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
    elif wid in CAMPUS_BUILDINGS:
        role = 'campus_building'
    elif wid in NEIGHBOR_SCHOOL:
        role = 'neighbor_school'
    elif 'building' in tags:
        role = 'context_building'
    elif tags.get('leisure') == 'pitch' and tags.get('name') == '대운동장':
        role = 'campus_feature'
    else:
        # inside-campus lines/areas: majority of nodes inside the boundary bbox
        bl = [nodes[r] for r in ways[BOUNDARY][0]]
        inside = sum(1 for p in pts if min(q[0] for q in bl) <= p[0] <= max(q[0] for q in bl)
                     and min(q[1] for q in bl) <= p[1] <= max(q[1] for q in bl))
        role = 'campus_feature' if inside == len(pts) and 'highway' in tags and tags.get('highway') in ('service', 'steps', 'footway') else 'context'
    props = dict(osm_id=f'way/{wid}', osm_version=int(ver), osm_timestamp=ts, role=role, **tags)
    if wid in CAMPUS_BUILDINGS:
        props.update({k: v for k, v in CAMPUS_BUILDINGS[wid].items()})
    coords = [[p[1], p[0]] for p in pts]
    geom = dict(type='Polygon', coordinates=[coords]) if is_area else dict(type='LineString', coordinates=coords)
    features.append(dict(type='Feature', id=f'way/{wid}', properties=props, geometry=geom))

    lp = [to_local(*p) for p in pts]
    if is_area:
        ring = lp[:-1]
        if ring_area(ring) < 0:
            ring = ring[::-1]  # normalise to CCW seen from above (+Y)
        entry = dict(osm_id=f'way/{wid}', role=role, tags=tags,
                     area_m2=round(ring_area(ring), 1), centroid_xz=list(centroid(ring)),
                     footprint_xz=[list(p) for p in ring])
        if 'building' in tags:
            L, Wd, az = obb(ring)
            entry.update(obb_length_m=L, obb_width_m=Wd, long_axis_azimuth_deg=az)
        if role == 'campus_building':
            meta = CAMPUS_BUILDINGS[wid]
            entry = dict(key=meta['key'], name=meta['name'], name_en=meta['name_en'], map_no=meta['map_no'], **entry)
            fl = FLOORS.get(meta['name'].split('(')[0])
            if fl:
                entry.update(floors_above=fl['floors_above'], floors_below=fl['floors_below'],
                             floors_source=fl['source'], official_marker_latlon=fl['marker'],
                             official_marker_xz=list(to_local(*fl['marker'])))
            local['buildings'].append(entry)
        elif role in ('context_building', 'neighbor_school'):
            local['context_buildings'].append(entry)
        else:
            local['areas'].append(entry)
    else:
        local['lines'].append(dict(osm_id=f'way/{wid}', role=role, tags=tags, points_xz=[list(p) for p in lp]))

for nid, tg in node_tags.items():
    p = nodes[nid]
    if not in_bbox(p):
        continue
    if not any(k in tg for k in ('entrance', 'amenity', 'highway', 'barrier', 'natural', 'man_made')):
        continue
    features.append(dict(type='Feature', id=f'node/{nid}', properties=dict(osm_id=f'node/{nid}', role='point', **tg),
                         geometry=dict(type='Point', coordinates=[p[1], p[0]])))
    local['points'].append(dict(osm_id=f'node/{nid}', tags=tg, xz=list(to_local(*p))))

# official campus-map markers (seoil.ac.kr) as points
for name, fl in FLOORS.items():
    lat, lon = fl['marker']
    features.append(dict(type='Feature', id=f'seoil-marker/{name}',
                         properties=dict(role='official_marker', name=name, source='https://www.seoil.ac.kr/campusMap/seoil/4/view.do'),
                         geometry=dict(type='Point', coordinates=[lon, lat])))
    local['points'].append(dict(osm_id=None, source='seoil.ac.kr campus map marker', tags=dict(name=name), xz=list(to_local(lat, lon))))

local['buildings'].sort(key=lambda e: (e['map_no'] is None, e['map_no'] or 0))
bnd = next(a for a in local['areas'] if a['role'] == 'campus_boundary')
meta = dict(
    origin=dict(lat=LAT0, lon=LON0, definition='center of the bounding box of OSM way 416825608 (campus boundary)'),
    units='metre', axes=dict(x='east', z='north', y='up (not set here; terrain.md)'),
    projection='local tangent plane on WGS84: x=(lon-lon0)*KX, z=(lat-lat0)*KZ with KX=N*cos(lat0)*pi/180, KZ=M*pi/180 (N,M = prime-vertical / meridional radii at lat0). Error < 1 cm within 300 m of the origin.',
    KX_m_per_deg_lon=round(KX, 4), KZ_m_per_deg_lat=round(KZ, 4),
    winding='footprints are open rings (no repeated last vertex), counter-clockwise seen from above (+Y)',
    source='OpenStreetMap API 0.6 map call, (c) OpenStreetMap contributors, ODbL 1.0',
    unity_note='Unity: new Vector3(x, groundY, z). Unity is left-handed with +Z forward; with +X=east and +Z=north the map is not mirrored when viewed from above.',
    campus_boundary_area_m2=bnd['area_m2'],
)
out = dict(meta=meta, **local)
json.dump(dict(type='FeatureCollection', features=features), open(f'{out_dir}/campus.geojson', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
json.dump(out, open(f'{out_dir}/campus_local.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print('origin', LAT0, LON0, 'KX', KX, 'KZ', KZ, 'features', len(features))
for e in local['buildings']:
    print(e['map_no'], e['name'], e['area_m2'], e['centroid_xz'], e.get('obb_length_m'), e.get('obb_width_m'), e.get('long_axis_azimuth_deg'), e.get('floors_above'), e.get('floors_below'), e.get('official_marker_xz'))
print('boundary area', bnd['area_m2'])
for e in local['areas']:
    print('AREA', e['osm_id'], e['tags'].get('name'), e['area_m2'], e['centroid_xz'])
