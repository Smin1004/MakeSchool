"""Validate blocks[] in campus_local.json. Reads repository files only; exit code 1 when a check fails.

usage (from repo root): python -I -X utf8 Reference/tools/check_blocks.py Reference/campus_local.json

Fails on: rooftop support < 95 % (hold blocks: shown only), rooftop more than 15 m above its support, missing/unknown supported_by, self-intersecting or clockwise footprint,
top_y not matching the formula, rooftop base not on the supporter's roof slab,
mass_status missing or hold without reason, outline more than 1.5 m or 5 % away from footprint_measured,
ground blocks overlapping each other, gaps inside footprint_corrected, ground-block union differing from footprint_corrected by more than 5 %.
Blocks with mass_status 'hold' are left out of the union and listed separately.
OSM and GIS areas are printed for comparison only (they are different sources, not targets).
"""
import sys, json, math
sys.stdout.reconfigure(encoding='utf-8')   # Windows consoles default to cp949, which cannot print some characters (e.g. the dash)

STEP = 0.25
# Blocks allowed to leave the 1.5 m limit (brain decision 2026-12-03, at most 2.5 m, straight walls seen on the aerial photo). Listed in the output.
EXCEPTIONS = {'B02_Hocheon#286', 'B02_Hocheon#290', 'B02_Hocheon#311'}
d = json.load(open(sys.argv[1], encoding='utf-8'))
fails = []


def ring(b):
    return [(p['x'], p['z']) for p in b]


def area(r):
    return sum(r[i - 1][0] * r[i][1] - r[i][0] * r[i - 1][1] for i in range(len(r))) / 2


def raster(r):
    """Set of STEP-sized cells whose centre lies inside ring r (scanline)."""
    out = set()
    zs = [z for _, z in r]
    for j in range(int(min(zs) // STEP), int(max(zs) // STEP) + 1):
        z = (j + 0.5) * STEP
        xs = sorted((x2 - x1) * (z - z1) / (z2 - z1) + x1 for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]) if (z1 > z) != (z2 > z))
        for a, b in zip(xs[::2], xs[1::2]):
            i = int(a // STEP)
            while (i + 0.5) * STEP < b:
                if (i + 0.5) * STEP >= a:
                    out.add((i, j))
                i += 1
    return out


def dense(r, step=0.25):
    out = []
    for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
        n = max(1, math.ceil(math.hypot(x2 - x1, z2 - z1) / step))
        out += [(x1 + (x2 - x1) * t / n, z1 + (z2 - z1) * t / n) for t in range(n)]
    return out


def far(pts, r, cyl=None):
    """Largest distance from the points to ring r; with a cylinder block, points on it or nearer to it do not count."""
    worst = 0
    for x, z in pts:
        d = 99
        if cyl:
            h = math.hypot(x - cyl[0], z - cyl[1]) - cyl[2]
            if h <= 0.3:
                continue
            d = h
        for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
            dx, dz = x2 - x1, z2 - z1
            t = max(0, min(1, ((x - x1) * dx + (z - z1) * dz) / ((dx * dx + dz * dz) or 1)))
            d = min(d, math.hypot(x - x1 - t * dx, z - z1 - t * dz))
        worst = max(worst, d)
    return worst


def crosses(r):
    def o(a, b, c):
        return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    e = list(zip(r, r[1:] + r[:1]))
    for i in range(len(e)):
        for j in range(i + 2, len(e)):
            if i == 0 and j == len(e) - 1:
                continue
            (a, b), (c, f) = e[i], e[j]
            if o(a, b, c) * o(a, b, f) < -1e-9 and o(c, f, a) * o(c, f, b) < -1e-9:
                return True
    return False


def circle(c, r):
    return [(c['x'] + r * math.cos(t * math.pi / 36), c['z'] + r * math.sin(t * math.pi / 36)) for t in range(72)]


def slab_of(k):
    """Roof level other things stand on: eave of a gable, otherwise top without parapet."""
    return k['roof']['eave_y'] if k.get('roof') else k['top_y'] - k['parapet_m']


A = STEP * STEP
used = []
print('| 옥탑 블록 | supported_by | 면적 ㎡ | 지지 면적 (지정 블록) | 지지 면적 (지상 블록 전체) |\n|---|---|---|---|---|')
summary = []
shape = []
lap = []
allground = {}
holds = []
for b in d['buildings']:
    bl = b.get('blocks', [])
    if not bl:
        continue
    ids = {k['block_id']: k for k in bl}
    ras = {}
    for k in bl:
        n = k['block_id']
        if k['shape'] == 'prism':
            r = ring(k['footprint'])
            if crosses(r):
                fails.append(f'{n}: self-intersecting footprint')
            if area(r) <= 0:
                fails.append(f'{n}: footprint not counter-clockwise')
            ras[n] = raster(r)
        elif k.get('supported_by'):                 # round tower or ring on a roof (a ring counts as its full disc)
            ras[n] = raster(circle(k['center'], k['radius_m'] if k['shape'] == 'cylinder' else k['outer_radius_m']))
            if k['shape'] == 'ring' and not (k['inner_radius_m'] == -1 or 0 < k['inner_radius_m'] < k['outer_radius_m']):
                fails.append(f'{n}: ring radii inconsistent')
        elif k['shape'] == 'ring':
            fails.append(f'{n}: ring without supported_by')
        calc = k['ground_floor_y'] + k['floors_above'] * k['floor_height_m'] + k['parapet_m']
        if k.get('mass_status') not in ('include', 'hold') or (k['mass_status'] == 'hold') != bool(k.get('hold_reason')):
            fails.append(f'{n}: mass_status/hold_reason inconsistent')
        g = k.get('roof')
        if g:                                       # gable: no parapet, slab = eave_y, top_y = ridge_y
            in_fp = all(far([(g[e]['x'], g[e]['z'])], ring(k['footprint'])) < 0.3 for e in ('ridge_from', 'ridge_to'))
            if g['type'] != 'gable' or k['parapet_m'] != 0 or abs(calc - g['eave_y']) > 0.07 or k['top_y'] != g['ridge_y'] or g['ridge_y'] <= g['eave_y'] or not in_fp:
                fails.append(f'{n}: gable roof values inconsistent')
        for e in k.get('earth_bermed', []):          # same edge style as recess_bands
            fp = k['footprint']
            if not 0 <= e['edge'] < len(fp) or abs(fp[e['edge']]['x'] - e['x0']) + abs(fp[e['edge']]['z'] - e['z0']) > 0.02 or e['ground_above_floor_max_m'] <= 0:
                fails.append(f'{n}: earth_bermed does not fit the outline')
        for q in k.get('recess_bands', []):
            fp = k['footprint']
            if not (q['y0'] < q['y1'] <= k['top_y']) or any(not 0 <= e['edge'] < len(fp) or abs(fp[e['edge']]['x'] - e['x0']) + abs(fp[e['edge']]['z'] - e['z0']) > 0.02 for e in q['edges']):
                fails.append(f'{n}: recess_bands do not fit the outline')
        if not g and abs(calc - k['top_y']) > 0.07:
            fails.append(f'{n}: top_y {k["top_y"]} but formula gives {calc:.2f}')
    cyl = next(((k['center']['x'], k['center']['z'], k['radius_m']) for k in bl if k['shape'] == 'cylinder' and not k.get('supported_by')), None)
    disc = set()
    if cyl:
        disc = raster([(cyl[0] + cyl[2] * math.cos(t * math.pi / 36), cyl[1] + cyl[2] * math.sin(t * math.pi / 36)) for t in range(72)])
    for k in bl:
        if k['shape'] != 'prism':
            continue
        n, r, m = k['block_id'], ring(k['footprint']), ring(k['footprint_measured'])
        use = cyl if not k['supported_by'] and k['mass_status'] == 'include' else None
        dist = max(far(dense(r), m, use), far(dense(m), r, use))
        da = len(ras[n] | disc) / len(raster(m) | disc) - 1 if use else area(r) / area(m) - 1
        short = sum(math.dist(p, q) < 1.6 for p, q in zip(r, r[1:] + r[:1]))
        shape.append((n, k['kind'], k['mass_status'], k['footprint_status'], len(m), len(r), short, dist, da))
        lim = 1.52
        if k.get('outline_exception_m'):
            used.append((n, dist, k['outline_exception_m'], k.get('outline_exception_basis', '')))
            if n not in EXCEPTIONS or not k.get('outline_exception_basis') or k['outline_exception_m'] > 2.5:
                fails.append(f'{n}: outline exception not allowed')
            else:
                lim = k['outline_exception_m'] + 0.02
        if dist > lim or abs(da) > 0.051:
            fails.append(f'{n}: outline differs from footprint_measured by {dist:.2f} m / {da:+.1%}')
    built = lambda k: k['mass_status'] == 'include' or k.get('kind') == 'portico'   # a portico is held back as a solid mass but still built (columns + roof)
    g_ids = [k['block_id'] for k in bl if k['shape'] == 'prism' and not k.get('supported_by') and built(k)]
    for i, x in enumerate(g_ids):
        for y in g_ids[i + 1:]:
            c = len(ras[x] & ras[y]) * A
            if c > 0.5:
                fails.append(f'{x} and {y} overlap by {c:.1f} m2')
    over = sum(len(ras[x]) for x in g_ids) - len(set().union(*(ras[x] for x in g_ids)))
    on_roof = [k for k in bl if k.get('supported_by')]
    for k in bl:
        if k['kind'] in ('rooftop', 'stair_core') and k['shape'] == 'prism' and not k.get('supported_by'):
            fails.append(f'{k["block_id"]}: rooftop without supported_by')
    ground = set().union(*(ras[k['block_id']] for k in bl if k['shape'] == 'prism' and not k.get('supported_by') and built(k)))
    for k in bl:
        if k.get('mass_status') == 'hold':
            r = ras[k['block_id']]
            holds.append((k['block_id'], k['kind'], len(r) * A, len(r - ground) * A, k['top_y'], k['hold_reason']))
    for k in on_roof:
        n, s = k['block_id'], k['supported_by']
        if s not in ids or ids[s].get('supported_by') or ids[s].get('mass_status') == 'hold':
            fails.append(f'{n}: supported_by {s} is not a ground block')
            continue
        own = len(ras[n] & ras[s]) / len(ras[n])
        tot = len(ras[n] & ground) / len(ras[n])
        print(f'| {n} | {s} | {len(ras[n]) * A:.0f} | {own:.0%} | {tot:.0%} |')
        if own < 0.95 and k['mass_status'] != 'hold':   # hold blocks are not extruded: shown only
            fails.append(f'{n}: only {own:.0%} of the rooftop lies on {s}')
        if k['top_y'] - ids[s]['top_y'] > 15 or k['top_y'] <= ids[s]['top_y']:
            fails.append(f'{n}: stands {k["top_y"] - ids[s]["top_y"]:.1f} m above {s} (implausible support)')
        if abs(k['ground_floor_y'] - slab_of(ids[s])) > 0.05:
            fails.append(f'{n}: ground_floor_y is not the roof slab of {s}')
    fc = raster(ring(b['footprint_corrected'])) if b.get('footprint_corrected') else set()
    diff = (len(ground) - len(fc)) / max(1, len(fc))
    lap.append((b['code'], len(g_ids), over * A, len(fc - ground) * A, len(ground - fc) * A, len(disc & ground) * A))
    if max(len(fc - ground), len(ground - fc)) * A > 1.0:
        fails.append(f'{b["code"]}: gap/overhang against footprint_corrected {len(fc - ground) * A:.1f} / {len(ground - fc) * A:.1f} m2')
    allground[b['code']] = ground
    osm = raster(ring(b['footprint'])) if b.get('osm_id') else set()
    for q in b.get('osm_parts', []):
        if q.get('footprint'):
            osm |= raster(ring(q['footprint']))
    gis = b.get('gis_building_info', {}).get('building_area_m2')
    summary.append((b['code'], len(ground) * A, len(fc) * A, diff, len(fc - ground) * A, len(ground - fc) * A, len(osm) * A, len(osm - ground) * A, len(ground - osm) * A, gis))
    if abs(diff) > 0.05:
        fails.append(f'{b["code"]}: ground union differs from footprint_corrected by {diff:.1%}')
print('\n| 건물 | 지상 블록 합집합 ㎡ | footprint_corrected ㎡ | 차이 | 보정 외곽선 안 빈틈 ㎡ | 외곽선 밖 블록 ㎡ | OSM ㎡ | OSM에만 ㎡ | 블록에만 ㎡ | GIS 건축면적 ㎡ |\n|---|---|---|---|---|---|---|---|---|---|')
for c, gr, f, df, gap, over, o, oo, go, gi in summary:
    print(f'| {c} | {gr:.0f} | {f:.0f} | {df:+.1%} | {gap:.0f} | {over:.0f} | {o:.0f} | {oo:.0f} | {go:.0f} | {gi or "–"} |')
print('\n| 블록 | kind | 상태 | 외곽선 상태 | 꼭짓점 측정 → 정리 | 1.6 m 미만 변 | 측정 외곽선과 최대 거리 m | 면적 변화 |\n|---|---|---|---|---|---|---|---|')
for n, kd, ms, fs, a, o, sh, di, da in shape:
    print(f'| {n} | {kd} | {ms} | {fs} | {a} → {o} | {sh} | {di:.2f} | {da:+.1%} |')
print('\n| 건물 | 지상 블록 수 | 블록끼리 겹침 ㎡ | 보정 외곽선 안 틈 ㎡ | 외곽선 밖 ㎡ | 원통과 겹침 ㎡ (의도) |\n|---|---|---|---|---|---|')
for c, n, o, gp, ov, cy in lap:
    print(f'| {c} | {n} | {o:.2f} | {gp:.2f} | {ov:.2f} | {cy:.0f} |')
cs = list(allground)
for i, x in enumerate(cs):
    for y in cs[i + 1:]:
        c = len(allground[x] & allground[y]) * A
        if c > 0.5:
            fails.append(f'{x} and {y} (different buildings) overlap by {c:.1f} m2')
print('\n| 보류(hold) 블록 | 종류 | 면적 ㎡ | 지상 include 블록 밖 ㎡ | top_y | 이유 |\n|---|---|---|---|---|---|')
for n, kd, a, o, t, why in holds:
    print(f'| {n} | {kd} | {a:.0f} | {o:.0f} | {t} | {why} |')
print('\n| 1.5 m 예외 블록 | 실제 거리 m | 적어 둔 거리 m | 근거 |\n|---|---|---|---|')
for n, a, e, why in used:
    print(f'| {n} | {a:.2f} | {e} | {why} |')
print()
print('FAIL' if fails else 'PASS', len(fails))
for f in fails:
    print(' -', f)
sys.exit(1 if fails else 0)
