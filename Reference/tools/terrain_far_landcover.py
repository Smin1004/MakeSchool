"""Land cover classes for the far-terrain grid (terrain_far.json, 300 m step, +-15 km).

usage: python -I -X utf8 terrain_far_landcover.py <campus_local.json> <cache_dir> <Reference dir>
Run after terrain_far.py (it rewrites terrain_far.json and adds the 'landcover' block).

Source: OpenStreetMap polygons from the public Overpass API (ODbL 1.0), 4 tiles (a tile that times out is split in 4), cached in <cache_dir>:
  water  : natural=water, waterway=riverbank, landuse=reservoir|basin
  forest : natural=wood|scrub, landuse=forest
  farm   : landuse=farmland|orchard|meadow|greenhouse_horticulture|allotments
  park   : leisure=park|golf_course|garden|recreation_ground, landuse=cemetery|grass|recreation_ground|village_green
  urban  : landuse=residential|commercial|retail|industrial|construction|railway|education|institutional|military, amenity=school|university|hospital
Each cell is sampled at 3 x 3 points (100 m apart). A point takes the first class (W > F > A > P > U) whose
polygon contains it. A point no polygon covers gets a rule class (추정): forest if elev >= 120 m or local slope >= 15 %,
else urban (서울 동북부 평지는 거의 모두 시가지). The cell class is the majority of its 9 points.
"""
import sys, os, json, math, time, hashlib, urllib.request, urllib.parse
from collections import Counter

src, cache, ref = sys.argv[1:4]
os.makedirs(cache, exist_ok=True)
d = json.load(open(src, encoding='utf-8'))
lat0, lon0 = d['meta']['origin']['lat'], d['meta']['origin']['lon']
KX, KZ = d['meta']['KX_m_per_deg_lon'], d['meta']['KZ_m_per_deg_lat']
far_fn = os.path.join(ref, 'terrain_far.json')
far = json.load(open(far_fn, encoding='utf-8'))
G = far['grid']
X0, Z0, ST, NX, NZ = G['x0'], G['z0'], G['step_m'], G['nx'], G['nz']
ELEV = G['elev_m']
UA = {'User-Agent': 'campus-reference-builder/1.0 (non-commercial student project; python urllib)', 'Accept': '*/*'}
RULE_ELEV, RULE_SLOPE = 120, 0.15
ORDER = 'WFAPU'
NAMES = dict(W='물', F='숲', A='농지', P='공원·녹지', U='시가지')


def fetch(q, tag, tries=10):
    fn = os.path.join(cache, f'overpass_{tag}_' + hashlib.sha1(q.encode()).hexdigest()[:12] + '.json')
    if os.path.exists(fn):
        return json.load(open(fn, encoding='utf-8'))
    for attempt in range(tries):
        for url in ('https://overpass-api.de/api/interpreter', 'https://overpass.private.coffee/api/interpreter'):
            try:
                req = urllib.request.Request(url, data=urllib.parse.urlencode({'data': q}).encode(), headers=UA)
                r = json.load(urllib.request.urlopen(req, timeout=400))
                json.dump(r, open(fn, 'w', encoding='utf-8'), ensure_ascii=False)
                return r
            except Exception as e:
                print('overpass retry', tag, url, attempt, e, flush=True)
        time.sleep(min(30 * 2 ** attempt, 600))
    return None


def fetch_tile(xa, xb, za, zb, tag, depth=0, rel=False):
    # a tile that keeps timing out (dense OSM area) is split into 4 smaller tiles.
    # ways: 'out tags geom' (way geometry). relations: separate query with 'out body geom' so members carry geometry.
    b = f'{lat0 + za / KZ:.5f},{lon0 + xa / KX:.5f},{lat0 + zb / KZ:.5f},{lon0 + xb / KX:.5f}'
    if rel:
        q = f'[out:json][timeout:300][maxsize:536870912];({SEL.replace("nwr[", "rel[").format(b=b)});out body geom;'
    else:
        q = f'[out:json][timeout:300][maxsize:536870912];({SEL.format(b=b)});out tags geom;'
    r = fetch(q, tag, tries=3 if depth < 2 else 10)
    if r is not None:
        return r['elements']
    if depth >= 2:
        raise SystemExit('Overpass failed')
    xm, zm = (xa + xb) / 2, (za + zb) / 2
    els = []
    for k, (a0, a1, b0, b1) in enumerate(((xa, xm, za, zm), (xm, xb, za, zm), (xa, xm, zm, zb), (xm, xb, zm, zb))):
        els += fetch_tile(a0, a1, b0, b1, f'{tag}_{k}', depth + 1, rel)
    return els


def classify_tags(t):
    if t.get('natural') == 'water' or t.get('waterway') == 'riverbank' or t.get('landuse') in ('reservoir', 'basin'):
        return 'W'
    if t.get('natural') in ('wood', 'scrub') or t.get('landuse') == 'forest':
        return 'F'
    if t.get('landuse') in ('farmland', 'orchard', 'meadow', 'greenhouse_horticulture', 'allotments'):
        return 'A'
    if t.get('leisure') in ('park', 'golf_course', 'garden', 'recreation_ground') or t.get('landuse') in ('cemetery', 'grass', 'recreation_ground', 'village_green'):
        return 'P'
    if t.get('landuse') in ('residential', 'commercial', 'retail', 'industrial', 'construction', 'railway', 'education', 'institutional', 'military') \
            or t.get('amenity') in ('school', 'university', 'hospital'):
        return 'U'
    return ''


SEL = ('nwr["natural"~"^(water|wood|scrub)$"]({b});nwr["waterway"="riverbank"]({b});'
       'nwr["landuse"~"^(reservoir|basin|forest|farmland|orchard|meadow|greenhouse_horticulture|allotments|cemetery|grass|recreation_ground|village_green|'
       'residential|commercial|retail|industrial|construction|railway|education|institutional|military)$"]({b});'
       'nwr["leisure"~"^(park|golf_course|garden|recreation_ground)$"]({b});nwr["amenity"~"^(school|university|hospital)$"]({b});')

R = -X0 + 400
polys = []      # (cls, osm_id, edges list, bbox)
for ti, (tx, tz) in enumerate([(-1, -1), (0, -1), (-1, 0), (0, 0)]):
    xa, xb, za, zb = tx * R, (tx + 1) * R, tz * R, (tz + 1) * R
    tile_els = [el for el in fetch_tile(xa, xb, za, zb, f'lc{ti}') if el['type'] == 'way'] + fetch_tile(xa, xb, za, zb, f'lcr{ti}', rel=True)
    print('tile', ti, len(tile_els), flush=True)
    for el in tile_els:
        c = classify_tags(el.get('tags', {}))
        if not c or el['type'] == 'node':
            continue
        oid = f"{el['type']}/{el['id']}"
        rings = []
        if el['type'] == 'way':
            g = el.get('geometry') or []
            if len(g) >= 4 and g[0] == g[-1]:
                rings.append(g)
        else:
            # even-odd over all member rings handles inner holes; open member ways are chained by endpoint
            segs = [m['geometry'] for m in el.get('members', []) if m.get('type') == 'way' and m.get('geometry')]
            while segs:
                cur = segs.pop(0)
                grown = True
                while cur[0] != cur[-1] and grown:
                    grown = False
                    for i, s in enumerate(segs):
                        if s[0] == cur[-1]:
                            cur = cur + s[1:]
                        elif s[-1] == cur[-1]:
                            cur = cur + s[::-1][1:]
                        elif s[-1] == cur[0]:
                            cur = s[:-1] + cur
                        elif s[0] == cur[0]:
                            cur = s[::-1][:-1] + cur
                        else:
                            continue
                        segs.pop(i)
                        grown = True
                        break
                if cur[0] == cur[-1] and len(cur) >= 4:
                    rings.append(cur)
        edges = []
        for g in rings:
            pts = [((p['lon'] - lon0) * KX, (p['lat'] - lat0) * KZ) for p in g if p]
            edges += [(pts[i - 1], pts[i]) for i in range(1, len(pts))]
        if edges:
            xs = [e[0][0] for e in edges]
            zs = [e[0][1] for e in edges]
            polys.append((c, oid, edges, (min(xs), min(zs), max(xs), max(zs))))

# de-duplicate polygons that appear in two tiles
seen, uniq = set(), []
for p in polys:
    if p[1] not in seen:
        seen.add(p[1])
        uniq.append(p)
polys = uniq
print('polygons', Counter(p[0] for p in polys), flush=True)

# spatial index: 300 m buckets -> polygons; per polygon, 50 m z-bands -> edges
BK, BAND = 300, 50
bucket = {}
banded = []
for pi, (c, oid, edges, (x0, z0, x1, z1)) in enumerate(polys):
    for bi in range(int(math.floor(x0 / BK)), int(math.floor(x1 / BK)) + 1):
        for bj in range(int(math.floor(z0 / BK)), int(math.floor(z1 / BK)) + 1):
            bucket.setdefault((bi, bj), []).append(pi)
    bands = {}
    for e in edges:
        za, zb = sorted((e[0][1], e[1][1]))
        for k in range(int(math.floor(za / BAND)), int(math.floor(zb / BAND)) + 1):
            bands.setdefault(k, []).append(e)
    banded.append(bands)


def pip(pi, x, z):
    x0, z0, x1, z1 = polys[pi][3]
    if not (x0 <= x <= x1 and z0 <= z <= z1):
        return False
    inside = False
    for (ax, az), (bx, bz) in banded[pi].get(int(math.floor(z / BAND)), ()):
        if (az > z) != (bz > z) and x < (bx - ax) * (z - az) / (bz - az) + ax:
            inside = not inside
    return inside


def osm_class(x, z):
    best = ''
    for pi in bucket.get((int(math.floor(x / BK)), int(math.floor(z / BK))), ()):
        c = polys[pi][0]
        if (not best or ORDER.index(c) < ORDER.index(best)) and pip(pi, x, z):
            best = c
            if c == 'W':
                break
    return best


def elev(i, j):
    i, j = min(max(i, 0), NX - 1), min(max(j, 0), NZ - 1)
    return ELEV[j][i]


def rule_class(i, j):
    e = elev(i, j)
    if e is None:
        return 'U'
    nb = [elev(i + di, j + dj) for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1))]
    slope = max(abs(e - v) for v in nb if v is not None) / ST if any(v is not None for v in nb) else 0
    return 'F' if e >= RULE_ELEV or slope >= RULE_SLOPE else 'U'


cls_rows, src_rows, mix_rows = [], [], []
total, from_osm = Counter(), 0
for j in range(NZ):
    cr, sr, mr = [], [], []
    for i in range(NX):
        cx, cz = X0 + i * ST, Z0 + j * ST
        votes, n_osm = Counter(), 0
        rc = None
        for dx in (-100, 0, 100):
            for dz in (-100, 0, 100):
                c = osm_class(cx + dx, cz + dz)
                if c:
                    n_osm += 1
                else:
                    rc = rc or rule_class(i, j)
                    c = rc
                votes[c] += 1
        c = max(ORDER, key=lambda k: (votes[k], -ORDER.index(k)))
        cr.append(c)
        sr.append('o' if n_osm >= 5 else ('m' if n_osm else 'r'))
        mr.append(str(min(9, votes['U'])))
        total[c] += 1
        from_osm += n_osm >= 5
    cls_rows.append(''.join(cr))
    src_rows.append(''.join(sr))
    mix_rows.append(''.join(mr))
    if j % 20 == 0:
        print('row', j, flush=True)

ring = Counter()
for j in range(NZ):
    for i in range(NX):
        if 2000 <= math.hypot(X0 + i * ST, Z0 + j * ST) <= 15000:
            ring[cls_rows[j][i]] += 1
far['landcover'] = dict(
    source='OpenStreetMap 토지이용·자연 폴리곤(공개 Overpass API, overpass-api.de). OSM 자료 ODbL 1.0 (© OpenStreetMap contributors)',
    retrieved='2026-12-14',
    legend={k: NAMES[k] for k in ORDER},
    layout='class_rows[j][i] = 한 글자(W/F/A/P/U). j = z 오름차순(남 -> 북), i = x 오름차순(서 -> 동). grid.elev_m과 같은 칸',
    class_rows=cls_rows,
    source_rows=src_rows,
    source_legend=dict(o='관측 (OSM 폴리곤이 칸의 9점 중 5점 이상을 덮음)', m='섞임 (OSM 1~4점 + 규칙)', r='추정 (OSM 폴리곤 없음, 고도·경사 규칙만)'),
    urban_votes_rows=mix_rows,
    urban_votes_note='칸 안 9점 중 시가지(U) 점 수(0~9). 숲·시가지 경계 칸을 섞어 칠할 때 씀',
    sampling='칸마다 3 x 3점(100 m 간격). 점의 분류 우선순위 W > F > A > P > U. 칸 분류 = 9점 다수결(동수면 같은 우선순위)',
    tag_rule=dict(W='natural=water, waterway=riverbank, landuse=reservoir|basin', F='natural=wood|scrub, landuse=forest',
                  A='landuse=farmland|orchard|meadow|greenhouse_horticulture|allotments',
                  P='leisure=park|golf_course|garden|recreation_ground, landuse=cemetery|grass|recreation_ground|village_green',
                  U='landuse=residential|commercial|retail|industrial|construction|railway|education|institutional|military, amenity=school|university|hospital'),
    rule=f'OSM 폴리곤이 없는 점(추정): 칸 고도 {RULE_ELEV} m 이상 또는 이웃 칸과의 경사 {int(RULE_SLOPE * 100)}% 이상이면 숲, 아니면 시가지. '
         '서울 동북부 평지는 거의 모두 시가지라 기본값을 시가지로 둠. 경기도 쪽 농지는 OSM 태그가 없으면 시가지로 잘못 나올 수 있음',
    conf='관측 (OSM, 칸 단위 다수결 ±1칸) / 추정 (규칙 칸)',
    counts={NAMES[k]: total[k] for k in ORDER}, cells_mostly_osm=from_osm,
    counts_2_15km={NAMES[k]: ring[k] for k in ORDER},
    note='원경 고리 색칠용. 300 m 칸이라 작은 공원·하천은 빠질 수 있음(중랑천 폭 약 100~150 m는 일부 칸만 물)')
far['meta']['landcover_note'] = 'landcover 블록은 terrain_far_landcover.py가 추가함(terrain_far.py를 다시 돌리면 이어서 다시 돌릴 것)'
json.dump(far, open(far_fn, 'w', encoding='utf-8', newline='\n'), ensure_ascii=False)
print('counts', dict(total), 'ring', dict(ring), 'osm cells', from_osm)
