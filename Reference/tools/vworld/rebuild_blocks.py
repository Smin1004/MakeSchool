"""Rebuild ground blocks so that every rooftop has a mass under it. OFFLINE: reads an already collected grid, contacts nothing.

usage: rebuild_blocks.py <vw_grid.json (outside the repo)> block_selection.json ../../vworld_measurements.json

For each building:
  1. ground blocks (main/wing/pavilion) take over the cells of the rooftop standing on them -> supported_by
  2. unselected rim cells (parapet edges, small steps) next to the building are given to the nearest ground block,
     unless they were measured more than 3 m lower than that block's roof (left out and reported)
  3. masses that the first selection missed are added as wings (ADD_WING) - measured, ownership is a judgement
  4. a lower block is extended one cell under a taller neighbour, so no gap is left between blocks
Rooftop footprints are not changed.
"""
import sys, json, math
from collections import Counter, deque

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


owned = {i for ids in SEL.values() for i in ids}
OFFICIAL_FLOORS = {'B02_Hocheon': 11, 'B06_Nuri': 7}
for code, ids in SEL.items():
    b = vw['buildings'][code]
    blocks = {int(q['block_id'].split('#')[1]): q for q in b['blocks']}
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
    ground = {i: set(seg[i]) for i, q in blocks.items() if q['role'] != 'rooftop'}
    roof = {i: q['roof_elev_m'] for i, q in blocks.items()}
    home = {k: i for i, c in ground.items() for k in c}

    # 1. rooftops: supported by the highest lower ground block among those sharing a substantial edge with the rooftop
    for i, q in blocks.items():
        if q['role'] != 'rooftop':
            q['supported_by'] = ''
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
        # grid cells touched by the (unchanged) rooftop polygon, so the simplified outline is carried as well
        touch = {k for k in range(NX * NZ) if M[k] and (k not in home or roof[home[k]] < roof[sup]) and any(
            in_poly(X(k) + dx * ST / 3, Z(k) + dz * ST / 3, q['footprint']) for dx in (-1, 0, 1) for dz in (-1, 0, 1))}
        ground[sup] |= set(seg[i]) | touch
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

    # 4. lower blocks reach one cell under a taller neighbour
    grow = {i: {m for k in c for m in nb(k) if m in home and roof[home[m]] > roof[i] + 0.05} for i, c in ground.items()}
    report = []
    for i, c in ground.items():
        fp, a, other, holes = outline(c | grow[i])
        blocks[i].update(footprint=fp, area_m2=a)
        if other or holes:
            report.append(f'#{i} detached {other} holes {holes}')
    prev = b.get('footprint_vworld_area_m2')
    fp, a, other, holes = outline(union)
    b.update(footprint_vworld=fp, footprint_vworld_area_m2=a, footprint_vworld_method='지상 블록 셀 합집합의 바깥 경계 (옥탑 아래·테두리 셀 포함, 2026-12-03 재구성)',
             blocks=sorted(blocks.values(), key=lambda q: (q['role'] == 'rooftop', -q['area_m2'])))
    print(code, 'outline', prev, '->', a, '| rim filled m2', filled * ST * ST, '| rim left out (>3 m lower) m2', len(skipped) * ST * ST,
          '| union detached', other, 'holes', holes, '|', '; '.join(report))
json.dump(vw, open(out_path, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
