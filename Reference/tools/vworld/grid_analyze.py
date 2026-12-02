"""Segment VWorld DSM grid into building blocks and trace outlines (scratch analysis).
usage: grid_analyze.py vw_grid.json campus_local.json out.json
"""
import sys, json, math
from collections import defaultdict
g = json.load(open(sys.argv[1]))
d = json.load(open(sys.argv[2], encoding='utf-8'))
G = g['G']; ST = G['st']; NX = int((G['x1'] - G['x0']) // ST) + 1; NZ = int((G['z1'] - G['z0']) // ST) + 1
DSM = [None if v == 'n' else int(v) / 10 for v in g['dsm'].split(',')]
DTM = [int(v) / 10 for v in g['dtm'].split(',')]
assert len(DSM) == NX * NZ == len(DTM)


def X(i): return G['x0'] + i * ST
def Z(j): return G['z0'] + j * ST
def K(i, j): return j * NX + i


ND = [None if DSM[k] is None else DSM[k] - DTM[k] for k in range(NX * NZ)]


def inside(x, z, r):
    c = False
    for a in range(len(r)):
        x1, z1 = r[a]; x2, z2 = r[(a + 1) % len(r)]
        if (z1 > z) != (z2 > z) and x < (x2 - x1) * (z - z1) / (z2 - z1) + x1:
            c = not c
    return c


# roof-level segmentation: cells with nd>=3, grouped by connectivity where neighbouring DSM differs < 1.2 m
blk = [-1] * (NX * NZ)
blocks = []
for k0 in range(NX * NZ):
    if ND[k0] is None or ND[k0] < 3 or blk[k0] >= 0:
        continue
    st = [k0]; blk[k0] = len(blocks); cells = []
    while st:
        k = st.pop(); cells.append(k)
        i, j = k % NX, k // NX
        for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ii, jj = i + di, j + dj
            if 0 <= ii < NX and 0 <= jj < NZ:
                n = K(ii, jj)
                if blk[n] < 0 and ND[n] is not None and ND[n] >= 3 and abs(DSM[n] - DSM[k]) < 1.2:
                    blk[n] = blk[k0]; st.append(n)
    blocks.append(cells)


def stats(vals):
    v = sorted(vals)
    q = lambda p: round(v[min(len(v) - 1, int(p * (len(v) - 1) + .5))], 1)
    return dict(p10=q(.1), p50=q(.5), p90=q(.9), max=round(v[-1], 1), min=round(v[0], 1))


res = dict(blocks=[], buildings={})
info = []
for bi, cells in enumerate(blocks):
    if len(cells) * ST * ST < 25:
        continue
    xs = [X(k % NX) for k in cells]; zs = [Z(k // NX) for k in cells]
    roof = [DSM[k] for k in cells]; base = [DTM[k] for k in cells]
    info.append(dict(id=bi, area=round(len(cells) * ST * ST), cx=round(sum(xs) / len(xs), 1), cz=round(sum(zs) / len(zs), 1),
                     bbox=[min(xs), max(xs), min(zs), max(zs)], roof=stats(roof), dtm_under=stats(base)))
res['blocks'] = info
items = [(b['code'], b['footprint']) for b in d['buildings'] if b['footprint']] + [(b['code'], b['footprint']) for b in d['unidentified_buildings']]
for code, fp in items:
    r = [(p['x'], p['z']) for p in fp]
    cnt = defaultdict(int); n_in = 0
    for j in range(NZ):
        for i in range(NX):
            if inside(X(i), Z(j), r):
                n_in += 1
                k = K(i, j)
                if blk[k] >= 0:
                    cnt[blk[k]] += 1
    res['buildings'][code] = dict(n_in=n_in, blocks=[dict(id=b, cells_in=c, frac_of_fp=round(c / n_in, 2)) for b, c in sorted(cnt.items(), key=lambda t: -t[1]) if c >= 6])
json.dump(res, open(sys.argv[3], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
bid = {b['id']: b for b in info}
for code, v in res['buildings'].items():
    print(code, 'cells', v['n_in'])
    for b in v['blocks']:
        bb = bid.get(b['id'])
        if bb:
            print('   blk', b['id'], 'frac', b['frac_of_fp'], 'area', bb['area'], 'c', (bb['cx'], bb['cz']), 'roof', bb['roof'], 'dtm', bb['dtm_under'])


# ---------- outline tracing for selected blocks (boundary of cell union, simplified) ----------
def trace(cellset):
    """Return outer boundary polygon (list of (x,z)) of a set of grid cells (k indices), each cell a ST square centred on its sample."""
    edges = {}
    h = ST / 2
    for k in cellset:
        i, j = k % NX, k // NX
        x, z = X(i), Z(j)
        sq = [(x - h, z - h), (x + h, z - h), (x + h, z + h), (x - h, z + h)]
        for a in range(4):
            e = (sq[a], sq[(a + 1) % 4])
            rev = (e[1], e[0])
            if rev in edges:
                del edges[rev]
            else:
                edges[e] = True
    nxt = {}
    for a, b in edges:
        nxt.setdefault(a, []).append(b)
    loops = []
    used = set()
    for start in list(nxt):
        for b0 in nxt[start]:
            if (start, b0) in used:
                continue
            loop = [start]; a, b = start, b0
            while True:
                used.add((a, b)); loop.append(b)
                if b == start:
                    break
                cands = [c for c in nxt[b] if (b, c) not in used]
                if not cands:
                    break
                a, b = b, cands[0]
            loops.append(loop[:-1])
    def area(p):
        return sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p))) / 2
    loops.sort(key=lambda p: -abs(area(p)))
    return loops[0] if loops else []


def dp(pts, eps):
    if len(pts) < 3:
        return pts
    def rec(a, b):
        (x1, z1), (x2, z2) = pts[a], pts[b]
        L = math.hypot(x2 - x1, z2 - z1) or 1e-9
        best, bi = 0, None
        for i in range(a + 1, b):
            x0, z0 = pts[i]
            dd = abs((z2 - z1) * x0 - (x2 - x1) * z0 + x2 * z1 - z2 * x1) / L
            if dd > best:
                best, bi = dd, i
        if best > eps:
            return rec(a, bi)[:-1] + rec(bi, b)
        return [pts[a], pts[b]]
    # split closed ring at farthest pair
    far = max(range(len(pts)), key=lambda i: math.hypot(pts[i][0] - pts[0][0], pts[i][1] - pts[0][1]))
    return rec(0, far)[:-1] + rec(far, len(pts) - 1)[:-1] + [pts[-1]]


CLOSE = 0


def outline_for(block_ids, eps=1.6):
    cells = set()
    for b in block_ids:
        cells |= set(blocks[b])
    # morphological closing (dilate CLOSE cells, then erode) so separate blocks of one building join into one ring
    for _ in range(CLOSE):
        cells = cells | {K(i + di, j + dj) for k in cells for (i, j) in [(k % NX, k // NX)] for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1))
                         if 0 <= i + di < NX and 0 <= j + dj < NZ}
    for _ in range(CLOSE):
        cells = {k for k in cells if all(((k % NX) + di, (k // NX) + dj) and K((k % NX) + di, (k // NX) + dj) in cells
                                         for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1))
                                         if 0 <= (k % NX) + di < NX and 0 <= (k // NX) + dj < NZ)}
    ring = trace(cells)
    simp = dp(ring, eps)
    a = sum(simp[i][0] * simp[(i + 1) % len(simp)][1] - simp[(i + 1) % len(simp)][0] * simp[i][1] for i in range(len(simp))) / 2
    if a < 0:
        simp = simp[::-1]
    return [dict(x=round(x, 1), z=round(z, 1)) for x, z in simp], round(abs(a), 1)


sel = json.loads(open(sys.argv[4], encoding='utf-8').read()) if len(sys.argv) > 4 else {}
outl = {}
for name, ids in sel.items():
    CLOSE = 2 if name.endswith('@union') else 0
    pts, ar = outline_for(ids)
    outl[name] = dict(blocks=ids, area_m2=ar, n_vertices=len(pts), footprint=pts,
                      roof=[bid[i]['roof']['p50'] for i in ids if i in bid])
    print('OUTLINE', name, ar, len(pts), outl[name]['roof'])
json.dump(outl, open(sys.argv[3].replace('.json', '_outlines.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
