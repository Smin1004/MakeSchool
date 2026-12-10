"""Rebuild blocks so that rooftops have a mass under them and walls are straight. OFFLINE: reads an already collected grid.

usage: python -X utf8 rebuild_blocks.py <vw_grid.json (outside the repo)> block_selection.json ../../vworld_measurements.json   (needs numpy)

For each building:
  1. ground blocks (main/wing/pavilion) take over the cells of the rooftop standing on them -> supported_by
  2. unselected rim cells next to the building go to the nearest ground block, unless measured more than 3 m lower
  3. masses the first selection missed are added as wings (ADD_WING) - measured, ownership is a judgement
  4. every cell belongs to one ground block; outlines.py straightens the walls along the building axes with shared borders
footprint_measured keeps the cell outline. Where straightening would move a wall more than 1.5 m the spot keeps the measured cells;
where it would change the area by more than 5 % the block keeps its measured outline (footprint_status tells which).
"""
import sys, os, json, math, itertools
from collections import Counter, deque

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import outlines as OL
import polish as PL

grid_path, sel_path, out_path = sys.argv[1:4]
g = json.load(open(grid_path))
SEL = json.load(open(sel_path))
vw = json.load(open(out_path, encoding='utf-8'))
G = g['G']
ST = G['st']
NX = int((G['x1'] - G['x0']) // ST) + 1
NZ = int((G['z1'] - G['z0']) // ST) + 1
D = [None if v == 'n' else int(v) / 10 for v in g['dsm'].split(',')]
T = [int(v) / 10 for v in g['dtm'].split(',')]
M = [D[k] is not None and D[k] - T[k] >= 3 for k in range(NX * NZ)]
EPS = 1.1            # just above the stair-step error of a diagonal edge (1.5/sqrt2 = 1.06 m)
PARAPET = 1.2

# Masses next to a building that the first block selection missed (segment id -> building).
ADD_WING = {279: 'B02_Hocheon', 324: 'B02_Hocheon', 311: 'B02_Hocheon', 290: 'B02_Hocheon', 141: 'B06_Nuri'}
# Blocks kept in the data but not to be extruded (brain decision 2026-12-03).
HOLD = {
    'B02_Hocheon#279': '호천관 E면 남쪽 끝의 낮은 돌출물(항공사진). 용도 미확인. 남쪽 연결 다리는 다른 구조물(environment.json)',
    'B07_Library#53': '원통을 가로지르는 폭 약 3 m, 주 지붕보다 12.3 m 높은 띠. 공식 사진과 항공사진에 모두 보이지 않아 모형 오류일 수 있음(정체 미확인, 삭제하지 않고 보류)',
}
FRAME_REASON = '지붕 둘레를 따라 이어진 태양광 패널 골조(항공사진). 속이 찬 매스가 아님. 만들 때는 Y 44.7의 골조로 따로 모델링할 대상'
# Low structures (about 4 m above terrain) whose nature is unknown: not modelled, listed in buildings.md.
LEAVE = {37, 137}


def X(k): return G['x0'] + (k % NX) * ST
def Z(k): return G['z0'] + (k // NX) * ST


def nb(k):
    i, j = k % NX, k // NX
    for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        if 0 <= i + a < NX and 0 <= j + b < NZ:
            yield (j + b) * NX + i + a


def med(v):
    v = sorted(v)
    return v[len(v) // 2]


# same segmentation (and therefore the same ids) as grid_analyze.py
lab = [-1] * (NX * NZ)
seg = []
for k0 in range(NX * NZ):
    if not M[k0] or lab[k0] >= 0:
        continue
    st = [k0]
    lab[k0] = len(seg)
    c = []
    while st:
        k = st.pop()
        c.append(k)
        for n in nb(k):
            if M[n] and lab[n] < 0 and abs(D[n] - D[k]) < 1.2:
                lab[n] = len(seg)
                st.append(n)
    seg.append(c)

seg = dict(enumerate(seg))
# Hocheon #284 is two things of similar height: a compact rooftop room (84.4 / 85.1 m) and a 1-2 cell wide rim (exactly 84.7 m)
room = [k for k in seg[284] if D[k] != 84.7]
rim284 = {k for k in seg[284] if D[k] == 84.7}
frames = []
while rim284:
    st = [rim284.pop()]
    c = list(st)
    while st:
        for n in nb(st.pop()):
            if n in rim284:
                rim284.discard(n)
                st.append(n)
                c.append(n)
    frames.append(c)
frames.sort(key=len, reverse=True)
seg['284p'] = room
FRAME_IDS = []
for n, c in enumerate(frames):
    i = 284 if n == 0 else f'284{"bcdefgh"[n - 1]}'
    seg[i] = c
    FRAME_IDS.append(i)
for i in ['284p'] + FRAME_IDS:
    for k in seg[i]:
        lab[k] = i


def trace(cells):
    """Boundary loops of a cell set; at a diagonal pinch turn left, so each loop stays simple."""
    h = ST / 2
    nxt = {}
    for k in cells:
        i, j = k % NX, k // NX
        # corner indices, counter-clockwise, interior on the left
        for (a, b, di, dj) in (((i, j), (i + 1, j), 0, -1), ((i + 1, j), (i + 1, j + 1), 1, 0),
                               ((i + 1, j + 1), (i, j + 1), 0, 1), ((i, j + 1), (i, j), -1, 0)):
            ii, jj = i + di, j + dj
            if not (0 <= ii < NX and 0 <= jj < NZ and (jj * NX + ii) in cells):
                nxt.setdefault(a, []).append(b)
    loops = []
    while nxt:
        a = next(iter(nxt))
        loop = [a]
        b = nxt[a].pop()
        if not nxt[a]:
            del nxt[a]
        while b != loop[0]:
            d = (b[0] - a[0], b[1] - a[1])
            c = max(nxt[b], key=lambda q: d[0] * (q[1] - b[1]) - d[1] * (q[0] - b[0]))
            nxt[b].remove(c)
            if not nxt[b]:
                del nxt[b]
            loop.append(b)
            a, b = b, c
        loops.append([(G['x0'] + p[0] * ST - h, G['z0'] + p[1] * ST - h) for p in loop])
    return loops


def area(p):
    return sum(p[i - 1][0] * p[i][1] - p[i][0] * p[i - 1][1] for i in range(len(p))) / 2


def simplify(ring, eps):
    def rec(pts):
        (x1, z1), (x2, z2) = pts[0], pts[-1]
        L = math.hypot(x2 - x1, z2 - z1) or 1e-9
        best, bi = 0, None
        for i in range(1, len(pts) - 1):
            dd = abs((z2 - z1) * pts[i][0] - (x2 - x1) * pts[i][1] + x2 * z1 - z2 * x1) / L
            if dd > best:
                best, bi = dd, i
        return [pts[0], pts[-1]] if best <= eps else rec(pts[:bi + 1])[:-1] + rec(pts[bi:])
    far = max(range(len(ring)), key=lambda i: math.dist(ring[i], ring[0]))
    return rec(ring[:far + 1])[:-1] + rec(ring[far:] + ring[:1])[:-1]


def outline(cells):
    loops = sorted(trace(cells), key=lambda p: -area(p))
    outer = simplify(loops[0], EPS)
    other = sum(area(p) for p in loops[1:] if area(p) > 0)
    holes = -sum(area(p) for p in loops[1:] if area(p) < 0)
    return [dict(x=round(x, 2), z=round(z, 2)) for x, z in outer], round(abs(area(outer)), 1), round(other, 1), round(holes, 1)


def in_poly(x, z, r):
    c = False
    for i in range(len(r)):
        x1, z1, x2, z2 = r[i]['x'], r[i]['z'], r[i - 1]['x'], r[i - 1]['z']
        if (z1 > z) != (z2 > z) and x < (x2 - x1) * (z - z1) / (z2 - z1) + x1:
            c = not c
    return c


LOCAL = {b['code']: b for b in json.load(open(os.path.join(os.path.dirname(os.path.abspath(out_path)), 'campus_local.json'), encoding='utf-8'))['buildings']}
SET_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'outline_settings.json')   # chosen detail per building; delete to search again (minutes)
SETTINGS = json.load(open(SET_PATH, encoding='utf-8')) if os.path.exists(SET_PATH) else {}
SHAPES = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'outline_shapes.json'), encoding='utf-8'))   # fit_shapes.py, fit_pavilion.py
POLISH = {'B02_Hocheon': (286, 283, 290), 'B03_Sejong': (174,), 'B07_Library': (31,), 'B08_Baeyang': (15,), 'B09_Club': (162,),
          'B11_Kindergarten': (227,)}               # blocks whose short wall pieces are cleaned (brain request 2026-12-03)
CYLINDER = {'B07_Library': (0.24, -84.42, 5.43)}   # real curve, kept as a cylinder block

owned = {i for ids in SEL.values() for i in ids} | {'284p'} | set(FRAME_IDS)
OFFICIAL_FLOORS = {'B02_Hocheon': 11, 'B06_Nuri': 7}
for code, ids in SEL.items():
    b = vw['buildings'][code]
    key = [q['block_id'].split('#')[1] for q in b['blocks']]
    blocks = {int(i) if i.isdigit() else i: q for i, q in zip(key, b['blocks'])}
    if code == 'B08_Baeyang':                       # back to the state before the pavilion split, so that a second run gives the same result
        blocks = {i: q for i, q in blocks.items() if not str(i)[1:] in ('nw', 'w', 'e', 'se')}
        for i, q in SHAPES['B08_base'].items():
            blocks[int(i)] = dict(q, footprint=[])
    if code == 'B02_Hocheon':
        for i in ['284p'] + FRAME_IDS:
            c = seg[i]
            q = dict(blocks[284], block_id=f'{code}#{i}', role='rooftop', roof_elev_m=med([D[k] for k in c]), roof_max_elev_m=max(D[k] for k in c),
                     center=dict(x=round(sum(map(X, c)) / len(c), 1), z=round(sum(map(Z, c)) / len(c), 1)),
                     note='옛 #284에서 분리한 안쪽 옥탑 (84.4 m, 일부 85.1 m)' if i == '284p' else '옛 #284에서 분리한 지붕 둘레 골조 (모든 셀 84.7 m, 폭 1~2셀)')
            q['footprint'], q['area_m2'] = outline(c)[:2]
            blocks[i] = q
    for i, q in blocks.items():
        q['hold_reason'] = FRAME_REASON if i in FRAME_IDS and code == 'B02_Hocheon' else HOLD.get(q['block_id'], '')
        q['mass_status'] = 'hold' if q['hold_reason'] else 'include'
    g0, fh = b['ground_floor_elev_m'], b['floor_height_m']
    for i, c in ADD_WING.items():
        if c == code and i not in blocks:
            roof = round(med([D[k] for k in seg[i]]), 1)
            blocks[i] = dict(
                block_id=f'{code}#{i}', role='wing', roof_elev_m=roof, roof_max_elev_m=round(max(D[k] for k in seg[i]), 1),
                area_m2=round(len(seg[i]) * ST * ST), center=dict(x=round(sum(map(X, seg[i])) / len(seg[i]), 1), z=round(sum(map(Z, seg[i])) / len(seg[i]), 1)),
                base_elev_m=min(g0, round(sorted(T[k] for k in seg[i])[len(seg[i]) // 10], 1)),
                floors_from_1f_est=min(OFFICIAL_FLOORS[code], max(1, round((roof - g0 - PARAPET) / fh))),
                added_2026_12_03=True, note='1차 블록 선정에서 빠졌던 매스. 높이는 관측, 이 건물 소속이라는 판단과 용도는 추정')
    ground = {i: set(seg[i]) for i, q in blocks.items() if q['role'] != 'rooftop' and q['mass_status'] == 'include'}
    roof = {i: q['roof_elev_m'] for i, q in blocks.items()}
    home = {k: i for i, c in ground.items() for k in c}

    # 1. rooftops: supported by the highest lower ground block among those sharing a substantial edge with the rooftop
    for i, q in blocks.items():
        if q['role'] != 'rooftop':
            q['supported_by'] = ''
            if q['mass_status'] == 'hold':  # measured cells only, not merged with anything
                q['footprint'], q['area_m2'] = outline(set(seg[i]))[:2]
            continue
        reach = Counter()
        seen, todo = set(seg[i]), deque((k, 0) for k in seg[i])
        while todo:
            k, n = todo.popleft()
            for m in nb(k):
                if m in home:
                    if roof[home[m]] < roof[i]:
                        reach[home[m]] += 3 - n
                elif m not in seen and M[m] and n < 2:
                    seen.add(m)
                    todo.append((m, n + 1))
        # a rooftop stands on the highest lower roof it really touches, not on a low canopy beside it
        most = reach.most_common(1)[0][1]
        sup = max((c for c, n in reach.items() if n >= 0.2 * most), key=lambda c: roof[c])
        q['supported_by'] = f'{code}#{sup}'
        ground[sup] |= set(seg[i])
    # where two ground blocks share a cell the taller one counts
    home = {}
    for i in sorted(ground, key=lambda i: roof[i]):
        home.update({k: i for k in ground[i]})

    # 2. rim cells within two cells of the building
    todo, filled, skipped = deque((k, 0) for k in home), 0, set()
    while todo:
        k, n = todo.popleft()
        if n == 2:
            continue
        for m in nb(k):
            if m in home or not M[m] or lab[m] in owned or lab[m] in LEAVE or lab[m] in ADD_WING:
                continue
            if D[m] < roof[home[k]] - 3:
                skipped.add(m)
                continue
            home[m] = home[k]
            ground[home[k]].add(m)
            filled += 1
            todo.append((m, n + 1))
    skipped -= set(home)
    union = set(home)

    # 4. partition (every cell belongs to one ground block) -> straight walls with shared borders
    part = {i: {k for k, h in home.items() if h == i} for i in sorted(ground, key=lambda i: (-sum(h == i for h in home.values()), str(i)))}   # order must not depend on the last run
    tops = {i: set(seg[i]) for i, q in blocks.items() if q['role'] == 'rooftop' and q['mass_status'] == 'include'}
    osm = [[(p['x'], p['z']) for p in f] for f in [LOCAL[code]['footprint']] + [q['footprint'] for q in LOCAL[code].get('osm_parts', []) if q.get('footprint')]]
    axes_source = 'OSM 외곽선의 긴 변'
    if not LOCAL[code]['osm_id']:
        axes_source = '측정 외곽선의 약 12 m 현 방향 (OSM 외곽선 없음)'
    chord = OL.chord_axis(max(trace(set(home)), key=area))
    axis_sets = [OL.axes_from_rings(osm), OL.axes_from_rings(osm, 0.1, 5)] if LOCAL[code]['osm_id'] else [[(chord, 1.0)]]
    cyl = CYLINDER.get(code)

    fix = lambda r: [dict(x=round(x, 2), z=round(z, 2)) for x, z in r]
    carry = {}
    for i, c in tops.items():
        carry.setdefault(next(j for j in ground if f'{code}#{j}' == blocks[i]['supported_by']), []).append(c)

    def best(name, cells, **kw):
        """Try several amounts of detail; weigh limit violations against corners and short wall pieces (teeth)."""
        run = lambda ax, lam, tau, **k2: OL.regularize(cells, lambda k: (X(k), Z(k)), ST, simplify, trace, [tuple(q) for q in ax], lam=lam, tau=tau, refine=True, **kw, **k2)
        if name not in SETTINGS:
            found = []
            for ax, lam, tau in itertools.product(axis_sets, (1.5, 1.0, 0.6, 0.35), (4.0, 3.0, 2.0, 1.0, 0.5)):
                # judge the finished outline: corners and short wall pieces (teeth) after the fallback to measured cells
                cost = 0.0
                for r in run(ax, lam, tau, repair=True)[0].values():
                    ring = r['ring'] or []
                    cost += (50 if r['pieces'] != 1 or r['holes'] or not ring else 0) + 3 * r['loose']
                    if r['status'].startswith('measured'):      # giving up the building axes costs more for big blocks
                        cost += 3 + 25 * area(r['raw']) / sum(len(c) * ST * ST for c in cells.values())
                    cost += 0.25 * len(ring) + 0.75 * sum(math.dist(p, q) < 1.6 for p, q in zip(ring, ring[1:] + ring[:1])) + 1.0 * r['dist'] + 20 * abs(r['area'])
                found.append((round(cost, 3), len(found), ax, lam, tau))
            _, _, ax, lam, tau = min(found)
            SETTINGS[name] = dict(axes=ax, lam=lam, tau=tau)
        q = SETTINGS[name]
        return 0, run(q['axes'], q['lam'], q['tau'], repair=True), (q['lam'], q['tau']), 0

    bad, (res, lines, uni, tuned), setting, _ = best(code, part, dont_care=cyl, carry=carry)
    top_res = {i: best(f'{code}#{i}', {i: c}, fixed_lines=lines)[1][0][i] for i, c in tops.items()}
    for i, c in tops.items():
        if top_res[i]['status'] == 'measured':      # no neighbours to share with: take the cells exactly
            top_res[i]['ring'] = simplify(max(trace(c), key=area), 1e-6)
    must = {}
    for i, c in tops.items():                       # rooftops whose final outline still hangs over the straightened wall
        sup = next(j for j in ground if f'{code}#{j}' == blocks[i]['supported_by'])
        ring_s = fix(res[sup]['ring'])

        def on_support(r):
            xs, zs, q = [p[0] for p in r], [p[1] for p in r], fix(r)
            pts = [(x / 8 + 0.0625, z / 8 + 0.0625) for x in range(math.floor(min(xs) * 8), math.ceil(max(xs) * 8)) for z in range(math.floor(min(zs) * 8), math.ceil(max(zs) * 8))]
            pts = [p for p in pts if in_poly(*p, q)]
            return sum(in_poly(*p, ring_s) for p in pts) / len(pts)
        share = on_support(top_res[i]['ring'])
        if share < 0.9505:                          # cut the overhanging strip parallel to the wall below, if that stays inside the limits
            full, opts = len(c) * ST * ST, []
            rs = res[sup]['ring']
            for k in range(len(rs)):
                for step in range(40, -1, -1):
                    r = OL.clip_ring(top_res[i]['ring'], rs[k - 1], rs[k], step * 0.05)
                    if len(r) < 4 or abs(area(r) / full - 1) > 0.049:
                        break
                    if on_support(r) >= 0.9525:
                        if OL.hausdorff(r, simplify(max(trace(c), key=area), 1e-6)) <= OL.MAX_DIST:
                            opts.append((-area(r), k, step, r))
                        break
            if opts:
                _, k, step, r = min(opts)
                print(f'   rooftop {i}: {share:.1%} on {sup} -> cut parallel to the wall below, now {on_support(r):.1%}, area {area(r) / full - 1:+.1%}')
                top_res[i]['ring'], share = r, on_support(r)
        if share < 0.9505:
            print(f'   rooftop {i}: {share:.1%} on {sup} -> wall below it keeps the measured cells')
            must.setdefault(sup, []).append(c)
    if must:
        bad, (res, lines, uni, tuned), setting, _ = best(code, part, dont_care=cyl, must=must)
    if code in POLISH:                              # remove short wall pieces inside the same limits (polish.py)
        sup_of = {i: next(j for j in ground if f'{code}#{j}' == blocks[i]['supported_by']) for i in tops}
        new, uni, off = PL.polish({i: r['ring'] for i, r in res.items()}, {i: simplify(max(trace(c), key=area), 1e-6) for i, c in part.items()},
                                  tuned, [(sup_of[i], top_res[i]['ring']) for i in tops], cyl, POLISH[code])
        for i, r in res.items():
            if OL.hausdorff(r['ring'], new[i]) > 0.02:
                r['ring'] = new[i]
                r['status'] = 'straightened' if off[i] < 0.01 else 'straightened_except_spots' if off[i] < 0.5 else 'measured_simplified'
    if SHAPES.get(code, {}).get('ok'):              # walls seen to be straight on the aerial photo, placed on the measured cells
        for i, r in SHAPES[code]['blocks'].items():
            res[int(i)].update(ring=[(p['x'], p['z']) for p in r], status='straight_aerial')
        uni = OL.rings_of(list(PL.node({i: r['ring'] for i, r in res.items()}).values()))
    if code == 'B08_Baeyang':                       # the pavilion in seven parts (gable, four corner towers, two lower parts)
        PV = SHAPES['B08_pavilion']
        rect = {i: [(p['x'], p['z']) for p in r] for i, r in PV['rects'].items()}
        lab_of = lambda i: int(i) if i.isdigit() else i
        where = lambda k: next((lab_of(i) for i, r in rect.items() if in_poly(X(k), Z(k), fix(r))), None)
        lost = set(part.pop(4))
        for i in list(part):
            lost |= {k for k in part[i] if where(k) is not None}
            part[i] -= lost
        tiles = {lab_of(i): set() for i in rect}
        allk = set(home) | {k for k in range(NX * NZ) if D[k] is not None and where(k) is not None}
        for k in allk:
            if where(k) is not None:
                tiles[where(k)].add(k)
                lost.discard(k)
        while lost:                                 # cells of the old pavilion outside the seven parts go to the neighbour with the closest roof
            for k in sorted(lost):
                near = {i for i, c in part.items() for m in nb(k) if m in c}
                if near:
                    part[min(near, key=lambda i: abs(roof[i] - D[k]))].add(k)
                    lost.discard(k)
                    break
            else:
                print('   pavilion: cells left out', len(lost), [(X(k), Z(k), D[k]) for k in lost])
                break
        old = {i: r['ring'] for i, r in res.items()}
        lines_p = {}
        for r in list(rect.values()) + list(old.values()):
            for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
                a = math.atan2(z2 - z1, x2 - x1) % math.pi
                c = -math.sin(a) * x1 + math.cos(a) * z1
                # a wall that runs within 2 cm of a line already there uses that line (avoids hair-thin pieces)
                if not any(max(abs(-math.sin(b) * x + math.cos(b) * z - d) for x, z in ((x1, z1), (x2, z2))) < 0.02 for b, d in lines_p.values()):
                    lines_p[len(lines_p)] = (a, c)
        xs, zs = [p[0] for r in old.values() for p in r], [p[1] for r in old.values() for p in r]
        pcs = [p for _, p in OL.split([(min(xs) - 5, min(zs) - 5), (max(xs) + 5, min(zs) - 5), (max(xs) + 5, max(zs) + 5), (min(xs) - 5, max(zs) + 5)], list(lines_p.values()))]
        own = []
        for p in pcs:
            cx, cz = sum(q[0] for q in p) / len(p), sum(q[1] for q in p) / len(p)
            o = next((lab_of(i) for i, r in rect.items() if OL.in_ring(cx, cz, r)), None)
            if o is None:
                o = next((i for i, r in old.items() if OL.in_ring(cx, cz, r)), 0)
            own.append('free' if o == 4 and not OL.in_ring(cx, cz, rect['4']) else o)
        nbr = OL.neighbours(pcs)
        cellof = lambda p: int(round((sum(q[1] for q in p) / len(p) - G['z0']) / ST)) * NX + int(round((sum(q[0] for q in p) / len(p) - G['x0']) / ST))
        for n, o in enumerate(own):                 # strips of the old pavilion outline: owner of the cell they lie in
            if o == 'free':
                own[n] = next((i for i, c in part.items() if cellof(pcs[n]) in c), 0)
        own = OL.tidy(pcs, own)
        for i in list(tiles) + [i for i in res if i != 4]:
            r = OL.rings_of([p for p, o in zip(pcs, own) if o == i])
            if i in tiles:
                part[i] = tiles[i]
            st = 'straight_aerial' if i in tiles else res[i]['status']
            res[i] = dict(res.get(i, {}), ring=PL.corners(list(r[0])), status=st, dist=0, area=0, pieces=len(r), holes=0)
        uni = OL.rings_of([p for p, o in zip(pcs, own) if o])
        for i in tiles:
            e = PV['roof_elev_m'][str(i)]
            q = {a: b for a, b in blocks[4].items() if a != 'roof'} if i != 4 else blocks[4]
            c = tiles[i]
            q.update(block_id=f'{code}#{i}', role='wing', supported_by='', roof_elev_m=e, roof_max_elev_m=round(max(D[k] for k in c), 1), pavilion=True, mass_status='include', hold_reason='',
                     center=dict(x=round(sum(map(X, c)) / len(c), 1), z=round(sum(map(Z, c)) / len(c), 1)), base_elev_m=round(sorted(T[k] for k in c)[len(c) // 10], 1), floors_from_1f_est=7,
                     note={'4': '중앙 파빌리온의 박공 부분', '4w': '파빌리온 모서리 탑 사이의 낮은 부분(서)', '4e': '파빌리온 모서리 탑 사이의 낮은 부분(동)'}.get(str(i), '파빌리온 모서리 탑') + '. 높이는 관측, 7층은 공식 층수(중앙부)를 나눠 쓴 추정')
            if i == 4:
                q['roof'] = dict(type='gable', eave_elev_m=PV['eave_elev_m'], ridge_elev_m=PV['ridge_elev_m'], ridge_from=PV['ridge_from'], ridge_to=PV['ridge_to'])
                q['roof_elev_m'] = PV['eave_elev_m']
            blocks[i] = q
            ground[i] = tiles[i]
            roof[i] = q['roof_elev_m']
            tops.pop(i, None)
    print(f'{code}: axes {tuned} chord {chord}, {len(lines)} lines, setting {setting}, over limit {bad}')
    for i, r in res.items():
        print(f'   {i} {blocks[i]["role"]} dist {r["dist"]} area {r["area"]:+.1%} pieces {r["pieces"]} holes {r["holes"]} {r["status"]} vertices {len(r["ring"] or [])} cells m2 {len(part[i]) * ST * ST}')
    raw = lambda c: simplify(max(trace(c), key=area), 1e-6)

    def put(i, r, c):
        blocks[i].update(footprint=fix(r['ring']), footprint_measured=fix(raw(c)), footprint_status=r['status'], area_m2=round(area(r['ring']), 1))

    for i, r in res.items():
        put(i, r, part[i])
    for i, c in tops.items():
        put(i, top_res[i], c)
    for i, q in blocks.items():
        if q['mass_status'] == 'hold':
            m = fix(raw(set(seg[i])))
            q.update(footprint=m, footprint_measured=m, footprint_status='measured', area_m2=round(len(seg[i]) * ST * ST, 1))
    b.update(footprint_vworld=fix(uni[0]), footprint_vworld_area_m2=round(area(uni[0]), 1), footprint_vworld_measured=fix(raw(set(home))),
             footprint_vworld_method='지상 include 블록을 합친 바깥 경계. 벽은 건물 주축에 맞춰 직선으로 정리(관측 기반 정리)',
             outline_axes_deg=tuned, outline_axes_source=axes_source, outline_chord_axis_deg=chord,
             blocks=sorted(blocks.values(), key=lambda q: (q['role'] == 'rooftop', -q['area_m2'])))
    print('   union rings', len(uni), 'area', b['footprint_vworld_area_m2'])
json.dump(vw, open(out_path, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
json.dump(SETTINGS, open(SET_PATH, 'w', encoding='utf-8'), indent=1)
