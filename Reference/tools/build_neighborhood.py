"""Surrounding city blocks (OSM building outlines within ~800 m of the campus) for the near/mid background.

usage: python -I -X utf8 build_neighborhood.py <campus_local.json> <environment.json> <cache_dir> <out_dir>

Data (all public, no account / login / terms click):
  - OSM buildings and named residential complexes from the public Overpass API (overpass-api.de). OSM = ODbL 1.0.
  - Ground height at each building from OpenTopoData's public API, dataset srtm30m (NASA SRTM GL1, public domain).
Responses are cached in <cache_dir>; re-runs do not call the APIs again.

Height rule (per building, first that applies):
  1. OSM height tag                                  -> 관측 (OSM height)
  2. OSM building:levels x 3 m (+ roof:levels x 3 m)   -> 관측 (OSM levels) / 높이는 추정
  3. default by kind                                  -> 추정 (DEFAULTS below)
Campus buildings (campus_local buildings / parts / unidentified) and anything overlapping a campus block are left out.
"""
import sys, os, json, math, time, hashlib, urllib.request, urllib.parse

src, env_src, cache, out_dir = sys.argv[1:5]
os.makedirs(cache, exist_ok=True)
d = json.load(open(src, encoding='utf-8'))
env = json.load(open(env_src, encoding='utf-8'))
lat0, lon0 = d['meta']['origin']['lat'], d['meta']['origin']['lon']
KX, KZ = d['meta']['KX_m_per_deg_lon'], d['meta']['KZ_m_per_deg_lat']
DATUM = d['meta']['elevation_datum_m']
RADIUS = 800          # keep buildings whose centroid is within this distance of the origin
FETCH_R = 900         # fetch a little wider so outlines that cross the circle are complete
FLOOR_H = 3.0
SIMPLIFY_M = 0.5      # Douglas-Peucker tolerance
MIN_AREA = 8.0        # m2: drop sheds / kiosks smaller than this
HILL_ELEV = 110       # m above sea: cells this high with no OSM tag are taken as 용마산 forest, not missing villas

UA = {'User-Agent': 'campus-reference-builder/1.0 (non-commercial student project; python urllib)', 'Accept': '*/*'}


def fetch_overpass(q, tag):
    fn = os.path.join(cache, f'overpass_{tag}_' + hashlib.sha1(q.encode()).hexdigest()[:12] + '.json')
    if os.path.exists(fn):
        return json.load(open(fn, encoding='utf-8'))
    for attempt in range(10):          # public server is often at capacity: exponential backoff, main server first
        for url in ('https://overpass-api.de/api/interpreter', 'https://overpass.private.coffee/api/interpreter'):
            try:
                req = urllib.request.Request(url, data=urllib.parse.urlencode({'data': q}).encode(), headers=UA)
                r = json.load(urllib.request.urlopen(req, timeout=300))
                json.dump(r, open(fn, 'w', encoding='utf-8'), ensure_ascii=False)
                return r
            except Exception as e:
                print('overpass retry', url, attempt, e, flush=True)
        time.sleep(min(30 * 2 ** attempt, 600))
    raise SystemExit('Overpass failed')


def srtm(points):
    res = []
    for i in range(0, len(points), 100):
        locs = '|'.join(f'{la:.6f},{lo:.6f}' for la, lo in points[i:i + 100])
        fn = os.path.join(cache, 'srtm30m_' + hashlib.sha1(locs.encode()).hexdigest()[:16] + '.json')
        if os.path.exists(fn):
            r = json.load(open(fn))
        else:
            req = urllib.request.Request(f'https://api.opentopodata.org/v1/srtm30m?interpolation=bilinear&locations={locs}', headers=UA)
            for attempt in range(6):
                try:
                    r = json.load(urllib.request.urlopen(req, timeout=60))
                    if r.get('status') == 'OK':
                        break
                except Exception as e:
                    print('srtm retry', attempt, e, flush=True)
                time.sleep(3 * (attempt + 1))
            else:
                raise SystemExit('OpenTopoData failed')
            json.dump(r, open(fn, 'w'))
            time.sleep(1.1)
        res += [x['elevation'] for x in r['results']]
    return res


def to_local(la, lo):
    return ((lo - lon0) * KX, (la - lat0) * KZ)


def area(r):
    return sum(r[i - 1][0] * r[i][1] - r[i][0] * r[i - 1][1] for i in range(len(r))) / 2


def centroid(r):
    a = area(r)
    if abs(a) < 1e-9:
        return (sum(p[0] for p in r) / len(r), sum(p[1] for p in r) / len(r))
    cx = sum((r[i - 1][0] + r[i][0]) * (r[i - 1][0] * r[i][1] - r[i][0] * r[i - 1][1]) for i in range(len(r))) / (6 * a)
    cz = sum((r[i - 1][1] + r[i][1]) * (r[i - 1][0] * r[i][1] - r[i][0] * r[i - 1][1]) for i in range(len(r))) / (6 * a)
    return (cx, cz)


def dp(pts, tol):
    if len(pts) < 3:
        return pts
    (ax, az), (bx, bz) = pts[0], pts[-1]
    L = math.hypot(bx - ax, bz - az)
    best, bi = -1, 0
    for i in range(1, len(pts) - 1):
        px, pz = pts[i]
        dd = abs((bx - ax) * (az - pz) - (ax - px) * (bz - az)) / L if L > 1e-9 else math.hypot(px - ax, pz - az)
        if dd > best:
            best, bi = dd, i
    if best <= tol:
        return [pts[0], pts[-1]]
    return dp(pts[:bi + 1], tol)[:-1] + dp(pts[bi:], tol)


def simplify(ring):
    # split the closed ring at its two farthest points so DP keeps the shape
    n = len(ring)
    i0 = 0
    i1 = max(range(n), key=lambda i: (ring[i][0] - ring[0][0]) ** 2 + (ring[i][1] - ring[0][1]) ** 2)
    a = dp(ring[i0:i1 + 1], SIMPLIFY_M)
    b = dp(ring[i1:] + [ring[0]], SIMPLIFY_M)
    out = a[:-1] + b[:-1]
    return out if len(out) >= 3 and abs(area(out)) > 0.5 * abs(area(ring)) else ring


def inside(x, z, ring):
    c = False
    for i in range(len(ring)):
        (ax, az), (bx, bz) = ring[i], ring[i - 1]
        if (az > z) != (bz > z) and x < (bx - ax) * (z - az) / (bz - az) + ax:
            c = not c
    return c


def seg_cross(p, q, r, s):
    def o(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    return o(p, q, r) * o(p, q, s) < 0 and o(r, s, p) * o(r, s, q) < 0


def overlaps(r1, r2):
    if any(inside(x, z, r2) for x, z in r1) or any(inside(x, z, r1) for x, z in r2):
        return True
    return any(seg_cross(r1[i - 1], r1[i], r2[j - 1], r2[j]) for i in range(len(r1)) for j in range(len(r2)))


def bbox(r):
    xs, zs = [p[0] for p in r], [p[1] for p in r]
    return min(xs), min(zs), max(xs), max(zs)


def num(v):
    if v is None:
        return None
    v = str(v).replace(',', '.').replace('m', '').strip().split(';')[0]
    try:
        return float(v)
    except ValueError:
        return None


# ---- fetch -------------------------------------------------------------------------------------
Q = f'''[out:json][timeout:240];
(way["building"](around:{FETCH_R},{lat0},{lon0});
 relation["building"](around:{FETCH_R},{lat0},{lon0});
 way["landuse"="residential"]["name"](around:{FETCH_R + 300},{lat0},{lon0});
 relation["landuse"="residential"]["name"](around:{FETCH_R + 300},{lat0},{lon0}););
out body geom;'''
raw = fetch_overpass(Q, 'neighborhood')
els = raw['elements']
print('elements', len(els))

# ---- campus exclusion --------------------------------------------------------------------------
campus_ids = set()
campus_rings = []
for b in d['buildings']:
    if b.get('osm_id'):
        campus_ids.add(b['osm_id'])
    for k in b.get('blocks', []):
        fp = k.get('footprint') or []
        if len(fp) >= 3:
            campus_rings.append([(p['x'], p['z']) for p in fp])
    for p in b.get('parts', []) or []:
        campus_ids.add(p.get('osm_id', ''))
for u in d.get('unidentified_buildings', []):
    campus_ids.add(u['osm_id'])
    campus_rings.append([(p['x'], p['z']) for p in u['footprint']])
for nb in env.get('neighbor_buildings', []):
    campus_rings.append([(p['x'], p['z']) for p in nb['footprint']])   # hand-placed neighbours (e.g. 향군회관) win
old_surround = {s['osm_id'] for s in d.get('surrounding_buildings', [])}
campus_boxes = [bbox(r) for r in campus_rings]


def ring_of_way(el):
    g = el.get('geometry') or []
    pts = [to_local(p['lat'], p['lon']) for p in g if p]
    if len(pts) > 1 and pts[0] == pts[-1]:
        pts = pts[:-1]
    return pts


def outer_rings(el):
    if el['type'] == 'way':
        r = ring_of_way(el)
        return [r] if len(r) >= 3 else []
    # relation: stitch outer member ways into rings (inner courtyards are ignored; noted in meta)
    segs = [[to_local(p['lat'], p['lon']) for p in m.get('geometry') or [] if p]
            for m in el.get('members', []) if m.get('type') == 'way' and m.get('role', 'outer') in ('outer', '')]
    segs = [s for s in segs if len(s) >= 2]
    rings = []
    while segs:
        cur = segs.pop(0)
        changed = True
        while cur[0] != cur[-1] and changed:
            changed = False
            for i, s in enumerate(segs):
                if s[0] == cur[-1]:
                    cur += s[1:]
                elif s[-1] == cur[-1]:
                    cur += s[::-1][1:]
                elif s[-1] == cur[0]:
                    cur = s[:-1] + cur
                elif s[0] == cur[0]:
                    cur = s[::-1][:-1] + cur
                else:
                    continue
                segs.pop(i)
                changed = True
                break
        if cur[0] == cur[-1]:
            cur = cur[:-1]
        if len(cur) >= 3:
            rings.append(cur)
    return rings


# named residential complexes (아파트 단지)
complexes = []
for el in els:
    t = el.get('tags', {})
    if t.get('landuse') == 'residential' and t.get('name'):
        for r in outer_rings(el):
            complexes.append((t['name'], f"{el['type']}/{el['id']}", r, bbox(r)))
print('named residential areas', len(complexes))


def complex_of(x, z):
    for name, oid, r, (x0, z0, x1, z1) in complexes:
        if x0 <= x <= x1 and z0 <= z <= z1 and inside(x, z, r):
            return name, oid
    return '', ''


APT_WORDS = ('아파트', '자이', '래미안', '푸르지오', '힐스테이트', 'e편한세상', '이편한세상', '아이파크', '롯데캐슬', '더샵', '센트레빌', '파크', '타워', '하이츠', '빌리지', '스카이')

# kind -> (levels, conf note)
DEFAULTS = {
    'villa': (5, '추정 (다세대·다가구 빌라: 주거 4개 층 + 1층 필로티 주차가 면목동 골목의 흔한 형태. 범위 4~5층)'),
    'apartment_complex': (15, '추정 (이름 있는 아파트 단지 안 동: 15층 안팎. 실제 10~25층일 수 있음)'),
    'commercial': (3, '추정 (상가·근린생활시설 3층)'),
    'school': (4, '추정 (학교 교사동 4층)'),
    'religious': (3, '추정 (교회·성당 3층 높이)'),
    'public': (4, '추정 (관공서·공공시설 4층)'),
    'office': (6, '추정 (업무시설 6층)'),
    'hospital': (6, '추정 (병원 6층)'),
    'industrial': (2, '추정 (공장·창고 2층 높이)'),
    'small': (1, '추정 (차고·창고·부속 건물 1층)'),
    'house': (3, '추정 (OSM house = 단독·다가구 주택. 면목동은 3층 다가구가 흔함. 범위 2~4층)'),
}
KIND_OF_TAG = {
    'apartments': 'villa', 'residential': 'villa', 'yes': 'villa', 'dormitory': 'villa', 'terrace': 'villa',
    'house': 'house', 'detached': 'house', 'semidetached_house': 'house', 'bungalow': 'house',
    'commercial': 'commercial', 'retail': 'commercial', 'supermarket': 'commercial', 'kiosk': 'small', 'hotel': 'commercial',
    'school': 'school', 'university': 'school', 'college': 'school', 'kindergarten': 'commercial',
    'church': 'religious', 'chapel': 'religious', 'cathedral': 'religious', 'temple': 'religious', 'religious': 'religious',
    'public': 'public', 'civic': 'public', 'government': 'public', 'fire_station': 'public', 'police': 'public', 'community_centre': 'public',
    'office': 'office', 'hospital': 'hospital',
    'industrial': 'industrial', 'warehouse': 'industrial', 'factory': 'industrial', 'manufacture': 'industrial',
    'garage': 'small', 'garages': 'small', 'shed': 'small', 'hut': 'small', 'roof': 'small', 'carport': 'small', 'service': 'small',
    'parking': 'commercial', 'transportation': 'public', 'train_station': 'public', 'sports_centre': 'public', 'sports_hall': 'public',
}

items, skipped = [], dict(campus_id=0, campus_overlap=0, outside_radius=0, tiny=0, not_closed=0, part=0)
for el in els:
    t = el.get('tags', {})
    if 'building' not in t:
        continue
    oid = f"{el['type']}/{el['id']}"
    if oid in campus_ids:
        skipped['campus_id'] += 1
        continue
    if t.get('building') in ('no',) or 'building:part' in t and t.get('building') == 'part':
        skipped['part'] += 1
        continue
    rings = outer_rings(el)
    if not rings:
        skipped['not_closed'] += 1
        continue
    for ri, ring in enumerate(rings):
        a = area(ring)
        if a < 0:
            ring = ring[::-1]
        a = abs(a)
        cx, cz = centroid(ring)
        if math.hypot(cx, cz) > RADIUS:
            skipped['outside_radius'] += 1
            continue
        if a < MIN_AREA:
            skipped['tiny'] += 1
            continue
        bx0, bz0, bx1, bz1 = bbox(ring)
        if any(not (bx1 < x0 or x1 < bx0 or bz1 < z0 or z1 < bz0) and overlaps(ring, r)
               for r, (x0, z0, x1, z1) in zip(campus_rings, campus_boxes)):
            skipped['campus_overlap'] += 1
            continue
        simp = simplify(ring)
        if area(simp) < 0:
            simp = simp[::-1]
        btag = t.get('building', 'yes')
        h_tag, lv_tag, rlv = num(t.get('height')), num(t.get('building:levels')), num(t.get('roof:levels')) or 0
        cname, coid = complex_of(cx, cz)
        name = t.get('name', '')
        if h_tag:
            h, lv, src_h = h_tag, (lv_tag or round(h_tag / FLOOR_H)), '관측 (OSM height 태그)'
            kind = KIND_OF_TAG.get(btag, 'villa')
        elif lv_tag:
            lv = lv_tag
            h, src_h = round((lv_tag + rlv) * FLOOR_H, 1), f'추정 (OSM building:levels {lv_tag:g}{" + roof:levels " + format(rlv, "g") if rlv else ""} x {FLOOR_H:g} m)'
            kind = KIND_OF_TAG.get(btag, 'villa')
        else:
            kind = KIND_OF_TAG.get(btag, 'villa')
            if btag == 'apartments' and (cname and any(w in cname for w in APT_WORDS) or any(w in name for w in APT_WORDS) or name.endswith('동') and name[:-1].isdigit() and cname):
                kind = 'apartment_complex'
            if kind == 'villa' and a > 1500 and not cname:
                kind = 'commercial'   # big footprint with no tag: market hall / mixed-use, not a villa
            lv, src_h = DEFAULTS[kind]
            h = lv * FLOOR_H
        items.append(dict(
            osm_id=oid + (f'#{ri}' if len(rings) > 1 else ''), name=name, building=btag, kind=kind,
            complex_name=cname, complex_osm_id=coid,
            levels=lv, height_m=round(h, 1), height_conf=src_h,
            footprint=[dict(x=round(x, 1), z=round(z, 1)) for x, z in simp],
            area_m2=round(a, 1), centroid=dict(x=round(cx, 1), z=round(cz, 1)), distance_m=round(math.hypot(cx, cz)),
            in_campus_local_surrounding=oid in old_surround,
            _ll=(lat0 + cz / KZ, lon0 + cx / KX)))

# ground height (SRTM at centroid). SRTM 30 m includes some roof height in dense blocks, so the value is rough.
ele = srtm([it.pop('_ll') for it in items])
for it, e in zip(items, ele):
    it['ground_y'] = None if e is None else round(e - DATUM, 1)
items.sort(key=lambda it: it['distance_m'])

by_kind = {}
for it in items:
    k = it['kind'] + (' (OSM 높이·층수)' if it['height_conf'].startswith('관측') or 'building:levels' in it['height_conf'] else ' (기본값)')
    by_kind[k] = by_kind.get(k, 0) + 1
src_count = dict(osm_height=sum(it['height_conf'].startswith('관측') for it in items),
                 osm_levels=sum('building:levels' in it['height_conf'] for it in items))
src_count['default'] = len(items) - src_count['osm_height'] - src_count['osm_levels']

# ---- coverage cells: where OSM has buildings and where it has none -------------------------------
QL = f'''[out:json][timeout:240];
(nwr["landuse"](around:{FETCH_R + 100},{lat0},{lon0});nwr["natural"~"^(wood|scrub|water)$"](around:{FETCH_R + 100},{lat0},{lon0});
 nwr["leisure"~"^(park|garden|pitch|playground|golf_course|recreation_ground)$"](around:{FETCH_R + 100},{lat0},{lon0});
 nwr["amenity"~"^(school|university|parking)$"](around:{FETCH_R + 100},{lat0},{lon0});
 way["highway"~"^(primary|secondary|tertiary|trunk)$"](around:{FETCH_R + 100},{lat0},{lon0}););
out tags geom;'''
lu = fetch_overpass(QL, 'landuse')['elements']


def lu_class(t):
    if t.get('natural') == 'water' or t.get('landuse') in ('reservoir', 'basin'):
        return 'W'
    if t.get('natural') in ('wood', 'scrub') or t.get('landuse') == 'forest':
        return 'F'
    if t.get('leisure') in ('park', 'garden', 'golf_course', 'recreation_ground', 'pitch', 'playground') or t.get('landuse') in ('grass', 'cemetery', 'recreation_ground'):
        return 'P'
    if t.get('amenity') in ('school', 'university') or t.get('landuse') in ('education',):
        return 'S'
    if t.get('landuse') in ('residential', 'commercial', 'retail', 'industrial', 'construction'):
        return 'U'
    return ''


lu_polys = []
for el in lu:
    c = lu_class(el.get('tags', {}))
    if not c or el['type'] == 'node':
        continue
    for r in outer_rings(el):
        lu_polys.append((c, r, bbox(r)))
roads = [[to_local(p['lat'], p['lon']) for p in el.get('geometry') or [] if p] for el in lu
         if el['type'] == 'way' and el.get('tags', {}).get('highway') in ('primary', 'secondary', 'tertiary', 'trunk')]
LU_ORDER = 'WFPSU'
bld = [([(p['x'], p['z']) for p in it['footprint']], bbox([(p['x'], p['z']) for p in it['footprint']])) for it in items]
boundary = next(([(p['x'], p['z']) for p in a_['footprint']] for a_ in d['areas'] if a_['role'] == 'campus_boundary'), [])
CELL = 100
cells = []
for cz in range(-RADIUS + CELL // 2, RADIUS, CELL):
    for cx in range(-RADIUS + CELL // 2, RADIUS, CELL):
        if math.hypot(cx, cz) > RADIUS:
            continue
        hit, n = 0, 0
        cand = [r for r, (x0, z0, x1, z1) in bld if x1 >= cx - 50 and x0 <= cx + 50 and z1 >= cz - 50 and z0 <= cz + 50]
        for sx in range(-40, 41, 20):
            for sz in range(-40, 41, 20):
                n += 1
                hit += any(inside(cx + sx, cz + sz, r) for r in cand)
        cl = ''
        for c, r, (x0, z0, x1, z1) in lu_polys:
            if x0 <= cx <= x1 and z0 <= cz <= z1 and inside(cx, cz, r) and (not cl or LU_ORDER.index(c) < LU_ORDER.index(cl)):
                cl = c
        campus = bool(boundary) and inside(cx, cz, boundary)
        frac = round(hit / n, 2)
        sparse = not campus and cl in ('', 'U') and frac < 0.12
        cells.append(dict(x=cx, z=cz, osm_built_frac=frac, osm_landuse=cl, campus=campus, osm_sparse=sparse))
cell_ele = srtm([(lat0 + c['z'] / KZ, lon0 + c['x'] / KX) for c in cells])
for c, e in zip(cells, cell_ele):
    c['ground_y'] = None if e is None else round(e - DATUM, 1)
    if c['osm_sparse'] and e is not None and e >= HILL_ELEV:
        c['osm_sparse'] = False
        c['hill_rule'] = f'SRTM {e:.0f} m >= {HILL_ELEV} m: 산자락 숲으로 봄(추정)'
n_sparse = sum(c['osm_sparse'] for c in cells)
print('cells', len(cells), 'sparse', n_sparse)

out = dict(
    meta=dict(
        purpose='캠퍼스 밖 근경·중경 시가지(반경 약 800 m) 건물 덩어리. 캠퍼스 건물·이웃 손배치 건물(environment.json neighbor_buildings)과 겹치는 것은 뺌',
        source='OpenStreetMap 건물 외곽선(building=*)과 이름 있는 주거지역(landuse=residential + name), 공개 Overpass API(overpass-api.de)로 받음',
        license='OpenStreetMap 자료 ODbL 1.0 (© OpenStreetMap contributors). 지면 높이 SRTM GL1 = 퍼블릭 도메인',
        retrieved='2026-12-14', osm_timestamp=raw.get('osm3s', {}).get('timestamp_osm_base', ''),
        radius_m=RADIUS, radius_note=f'원점(캠퍼스 경계 bbox 중심)에서 건물 중심까지 {RADIUS} m 이하. 외곽선은 {FETCH_R} m 안에서 받아 원 경계에 걸린 건물도 온전함',
        coords='로컬 미터 (campus_local.json과 같은 원점·축). footprint는 반시계(위에서 볼 때 +Y), 닫는 점 반복 없음',
        simplify=f'Douglas-Peucker {SIMPLIFY_M} m로 꼭짓점을 줄임(모양 면적의 50% 미만이 되면 원래 외곽선 유지). {MIN_AREA:g} m2 미만은 버림. 멀티폴리곤 건물은 바깥 고리만 씀(안뜰 구멍 없음)',
        height_rule='1) OSM height -> 2) building:levels(+roof:levels) x 3 m -> 3) kind별 기본 층수 x 3 m(추정). 지붕은 모두 평지붕으로 봄(경사지붕 태그 거의 없음)',
        defaults={k: dict(levels=v[0], height_m=v[0] * FLOOR_H, conf=v[1]) for k, v in DEFAULTS.items()},
        kind_rule='building 태그로 kind를 정함. apartments 중 아파트 단지 이름(landuse=residential name에 아파트·브랜드명)이 있는 곳 안의 동 = apartment_complex, 아니면 villa(면목동 골목 빌라가 apartments로 많이 태그됨). 태그 없는 yes도 villa. 1500 m2 넘는 이름 없는 yes는 commercial',
        ground_y='SRTM GL1 30 m(OpenTopoData, bilinear)을 건물 중심에서 읽은 값 - 40.0. 주변 지붕 높이가 일부 섞여 몇 m 높게 나올 수 있음(추정, ±5 m). 캠퍼스 근처는 vw_grid 기반 지형이 우선',
        merge_note='P1에서 하나의 메시로 묶을 때: 각 footprint를 ground_y에서 height_m까지 세운 단순 각기둥. kind별 재질 한 벌이면 충분',
        old_list_note='in_campus_local_surrounding = campus_local.json surrounding_buildings(38개)에도 있는 건물. 이 파일이 그 목록을 포함하고 더 넓음',
        count=len(items), height_source_count=src_count, kind_count=by_kind, skipped=skipped,
        complexes=sorted({c[0] for c in complexes}),
        coverage_warning=f'OSM에 그려진 건물이 실제보다 훨씬 적음: 반경 {RADIUS} m 안 {len(items)}개. 면목동 골목 빌라 상당수가 OSM에 없음. '
                         f'coverage_cells에서 osm_sparse = true인 칸({n_sparse}/{len(cells)})은 OSM 건물이 칸 면적의 12% 미만이고 숲·공원·물·학교가 아닌 곳 = 실제로는 빌라가 빽빽할 가능성이 큰 곳(추정)',
        coverage_cells_rule=f'100 m 칸(중심 x, z). osm_built_frac = 칸 안 5 x 5점(20 m 간격) 중 OSM 건물 안에 든 비율. osm_landuse = 칸 중심의 OSM 토지이용(W 물, F 숲, P 공원·운동장, S 학교, U 시가지, 빈칸 = 태그 없음). campus = 캠퍼스 경계(way/416825608) 안. ground_y = SRTM - 40. 태그 없는 칸이라도 SRTM {HILL_ELEV} m 이상이면 산자락 숲으로 보고 osm_sparse에서 뺌(hill_rule, 추정)'),
    buildings=items,
    coverage_cells=cells,
    major_roads=[dict(points=[dict(x=round(x, 1), z=round(z, 1)) for x, z in r]) for r in roads if len(r) >= 2])
json.dump(out, open(os.path.join(out_dir, 'neighborhood.json'), 'w', encoding='utf-8', newline='\n'), ensure_ascii=False, separators=(',', ':'))
print('buildings', len(items), src_count, by_kind, skipped)
