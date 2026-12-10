"""Straighten stair-stepped cell regions into walls along the building axes, with exactly shared borders. Needs numpy, offline.

Idea: wall lines (direction from OSM, position from the measured border) cut the plane into convex pieces; every piece goes to
the block that holds most of its measured area. Blocks are unions of pieces, so neighbours share the same edges: no gap, no overlap.
"""
import math
from collections import Counter, defaultdict
import numpy as np

SUB = 3                # samples per cell edge (0.5 m)
MAX_DIST = 1.5         # limits set by the brain session
MAX_AREA = 0.05


def poly_area(p):
    return sum(p[i - 1][0] * p[i][1] - p[i][0] * p[i - 1][1] for i in range(len(p))) / 2


def axes_from_rings(rings, share=0.08, join=9):
    """Wall directions (degrees, modulo 90) of OSM rings, clustered by edge length."""
    e = []
    for r in rings:
        for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
            L = math.hypot(x2 - x1, z2 - z1)
            if L > 0.5:
                e.append((math.degrees(math.atan2(z2 - z1, x2 - x1)) % 90, L))
    tot = sum(L for _, L in e)
    out = []
    while e:
        best = max((sum(L for b, L in e if abs((b - a + 45) % 90 - 45) <= join / 2), a) for a, _ in e)
        c = [(b, L) for b, L in e if abs((b - best[1] + 45) % 90 - 45) <= join / 2]
        w = sum(L for _, L in c)
        mean = (best[1] + sum(((b - best[1] + 45) % 90 - 45) * L for b, L in c) / w) % 90
        if w / tot >= share:
            out.append((round(mean, 1), w / tot))
        e = [q for q in e if q not in c]
    return out


def chord_axis(ring, span=9):
    """Main wall direction (mod 90) of a cell outline from ~12 m chords; less grid-biased than single runs."""
    a = [math.degrees(math.atan2(ring[(i + span) % len(ring)][1] - p[1], ring[(i + span) % len(ring)][0] - p[0])) % 90 for i, p in enumerate(ring)]
    d = lambda x, y: (x - y + 45) % 90 - 45
    best = max((sum(abs(d(x, t)) <= 6 for x in a), t) for t in range(90))[1]
    c = [d(x, best) for x in a if abs(d(x, best)) <= 6]
    return round((best + sum(c) / len(c)) % 90, 1)


def dist_to_ring(pts, ring):
    a = np.array(ring, float)
    b = np.roll(a, -1, 0)
    d = b - a
    L = (d ** 2).sum(1)
    L[L == 0] = 1e-12
    q = np.array(pts, float)[:, None, :] - a[None]
    t = np.clip((q * d[None]).sum(2) / L, 0, 1)
    return np.sqrt(((q - t[..., None] * d[None]) ** 2).sum(2)).min(1)


def densify(ring, step=0.5):
    out = []
    for (x1, z1), (x2, z2) in zip(ring, ring[1:] + ring[:1]):
        n = max(1, math.ceil(math.hypot(x2 - x1, z2 - z1) / step))
        out += [(x1 + (x2 - x1) * t / n, z1 + (z2 - z1) * t / n) for t in range(n)]
    return out


def hausdorff(r1, r2):
    return max(dist_to_ring(densify(r1), r2).max(), dist_to_ring(densify(r2), r1).max())


def runs(ring, simplify, eps=1.1):
    """Straight runs of a stair-stepped ring: (length, angle, centre of the border points)."""
    s = simplify(ring, eps)
    idx = [ring.index(p) for p in s] + [None]
    idx[-1] = idx[0] + len(ring)
    out = []
    for i, j in zip(idx, idx[1:]):
        if j <= i:
            j += len(ring)
        p = np.array([ring[k % len(ring)] for k in range(i, j + 1)], float)
        mid = (p[1:] + p[:-1]) / 2
        v = p[-1] - p[0]
        out.append((float(np.hypot(*v)), math.degrees(math.atan2(v[1], v[0])), mid.mean(0)))
    return out


def split(polys, lines):
    """Convex pieces of the plane arrangement: [(signature, polygon)]."""
    cur = [((), polys)]
    for a, c in lines:
        nx, nz = -math.sin(a), math.cos(a)
        nxt = []
        for sig, p in cur:
            s = [x * nx + z * nz - c for x, z in p]
            for side in (0, 1):
                q = []
                for i in range(len(p)):
                    s0, s1 = s[i - 1], s[i]
                    if side:
                        s0, s1 = -s0, -s1
                    if (s0 < -1e-9 and s1 > 1e-9) or (s0 > 1e-9 and s1 < -1e-9):
                        t = s0 / (s0 - s1)
                        q.append((p[i - 1][0] + (p[i][0] - p[i - 1][0]) * t, p[i - 1][1] + (p[i][1] - p[i - 1][1]) * t))
                    if s1 <= 1e-9:
                        q.append(p[i])
                if len(q) >= 3 and abs(poly_area(q)) > 1e-6:
                    nxt.append((sig + (side,), q))
        cur = nxt
    return cur


def rings_of(pieces):
    """Outline(s) of a union of arrangement pieces. Pieces share whole edges, so inner edges cancel."""
    key = lambda p: (round(p[0], 4), round(p[1], 4))
    e = set()
    for p in pieces:
        k = [key(q) for q in p]
        k = [q for i, q in enumerate(k) if q != k[i - 1]]
        if poly_area(k) < 0:
            k.reverse()
        for a, b in zip(k, k[1:] + k[:1]):
            if (b, a) in e:
                e.discard((b, a))
            else:
                e.add((a, b))
    nxt = defaultdict(list)
    for a, b in e:
        nxt[a].append(b)
    out = []
    while nxt:
        a = next(iter(nxt))
        r = [a]
        b = nxt[a].pop()
        if not nxt[a]:
            del nxt[a]
        while b != r[0]:
            r.append(b)
            if b not in nxt:
                break
            d = math.atan2(b[1] - a[1], b[0] - a[0])
            c = max(nxt[b], key=lambda q: (math.atan2(q[1] - b[1], q[0] - b[0]) - d + math.pi) % (2 * math.pi))
            nxt[b].remove(c)
            if not nxt[b]:
                del nxt[b]
            a, b = b, c
        # drop collinear points
        k = [r[i] for i in range(len(r)) if abs((r[i][0] - r[i - 1][0]) * (r[(i + 1) % len(r)][1] - r[i][1]) - (r[i][1] - r[i - 1][1]) * (r[(i + 1) % len(r)][0] - r[i][0])) > 2e-3]
        if len(k) >= 3:
            out.append(k)
    return sorted(out, key=lambda r: -poly_area(r))


def regularize(cells, centre, ST, simplify, trace, axes, fixed_lines=(), dont_care=None, lam=0.6, tau=2.0, repair=False, carry=None, must=None, refine=False):
    """cells {label: set(cell)}; returns rings per label, the lines used and per-label deviation from the measured cells."""
    labels = list(cells)
    raw = {l: max(trace(cells[l]), key=poly_area) for l in labels}
    allc = {k: l for l in labels for k in cells[l]}
    R = [r for l in labels for r in runs(raw[l], simplify)]

    tuned = [a for a, _ in axes]                    # not tuned to the cells: a 1.5 m staircase pulls measured angles towards the grid
    cand = []
    for L, g, m in R:
        if L < 1.4:
            continue
        d = min(((t + 90 * q) for t in tuned for q in (0, 1)), key=lambda t: abs((g - t + 90) % 180 - 90))
        off = abs((g - d + 90) % 180 - 90)
        if off > 25 and L >= 6:
            d = g                                   # a long wall in no known direction keeps its own
        a = math.radians(d % 180)
        cand.append((a, float(-math.sin(a) * m[0] + math.cos(a) * m[1]), L))
    lines = [[a, c, 1e6] for a, c in fixed_lines]
    n_fixed = len(lines)
    for a, c, L in sorted(cand, key=lambda q: -q[2]):
        near = [l for l in lines if abs(math.sin(l[0] - a)) < 0.02 and abs(l[1] - c) < 0.9]
        if near:
            l = min(near, key=lambda l: abs(l[1] - c))
            if l[2] < 1e6:
                l[1] = (l[1] * l[2] + c * L) / (l[2] + L)
                l[2] += L
        else:
            lines.append([a, c, L])
    lines = [(a, c) for a, c, _ in lines]

    xs = [centre(k)[0] for k in allc]
    zs = [centre(k)[1] for k in allc]
    x0, x1, z0, z1 = min(xs) - 7.5, max(xs) + 7.5, min(zs) - 7.5, max(zs) + 7.5
    nx, nz = round((x1 - x0) / ST) + 1, round((z1 - z0) / ST) + 1
    grid = np.zeros((nz, nx), int)
    for k, l in allc.items():
        x, z = centre(k)
        grid[round((z - z0) / ST), round((x - x0) / ST)] = labels.index(l) + 1
    lab = grid.repeat(SUB, 0).repeat(SUB, 1)
    u = x0 - ST / 2 + (np.arange(nx * SUB) + 0.5) * ST / SUB
    v = z0 - ST / 2 + (np.arange(nz * SUB) + 0.5) * ST / SUB
    U, V = np.meshgrid(u, v)
    w = np.full(lab.shape, (ST / SUB) ** 2)
    if dont_care:
        w[np.hypot(U - dont_care[0], V - dont_care[1]) < dont_care[2]] *= 0.02
    U, V, lab, w = U.ravel(), V.ravel(), lab.ravel(), w.ravel()
    n = len(labels) + 1

    def vote(ls):
        sig = np.zeros(len(U), dtype=object) if len(ls) > 62 else np.zeros(len(U), np.int64)
        for i, (a, c) in enumerate(ls):
            sig += ((-math.sin(a) * U + math.cos(a) * V - c) > 0) * (1 << i)
        key, inv = np.unique(sig, return_inverse=True)
        t = np.zeros((len(key), n))
        np.add.at(t, (inv, lab), w)
        return key, t

    def miss(ls):
        t = vote(ls)[1]
        return float(t.sum() - t.max(1).sum())

    # drop lines that hardly matter (each kept line must explain at least tau m2)
    base = miss(lines)
    while len(lines) > 4:
        tries = [(miss(lines[:i] + lines[i + 1:]), i) for i in range(n_fixed, len(lines))]
        if not tries:
            break
        m, i = min(tries)
        if m - base > tau:
            break
        lines.pop(i)
        base = m
    if refine:                                      # shift walls in parallel (up to 0.6 m) to match the measured area of every block
        full = np.array([w[lab == q].sum() for q in range(n)])

        def score(ls):
            t = vote(ls)[1]
            win = t.argmax(1)
            got = np.bincount(win, t.sum(1), n)
            dev = np.abs(got[1:] / full[1:] - 1)
            return t.sum() - t.max(1).sum() + (60 * np.maximum(0, dev - 0.03)).sum()
        cur, moved = score(lines), [0.0] * len(lines)
        for step in (0.3, 0.15):
            for _ in range(3):
                better = False
                for i in range(n_fixed, len(lines)):
                    for d in (-step, step):
                        if abs(moved[i] + d) > 0.61:
                            continue
                        t2 = lines[:i] + [(lines[i][0], lines[i][1] + d)] + lines[i + 1:]
                        v2 = score(t2)
                        if v2 < cur - 0.05:
                            lines, cur, better = t2, v2, True
                            moved[i] += d
                            break
                if not better:
                    break
    key, t = vote(lines)
    votes = {int(k): t[i] for i, k in enumerate(key)}
    box = [(x0 - 1, z0 - 1), (x1 + 1, z0 - 1), (x1 + 1, z1 + 1), (x0 - 1, z1 + 1)]
    pieces = split(box, lines)
    cost = [(votes.get(sum((1 << i) for i, s in enumerate(sig) if s), np.zeros(n))) for sig, _ in pieces]
    own = [int(c.argmax()) if c.sum() else 0 for c in cost]
    edge = {}
    adj = defaultdict(float)
    for i, (_, p) in enumerate(pieces):
        for a, b in zip(p, p[1:] + p[:1]):
            k = tuple(sorted(((round(a[0], 3), round(a[1], 3)), (round(b[0], 3), round(b[1], 3)))))
            if k[0] == k[1]:
                continue
            if k in edge and edge[k] != i:
                adj[(edge[k], i)] += math.dist(*k)
            edge[k] = i
    nb = defaultdict(list)
    for (i, j), L in adj.items():
        nb[i].append((j, L))
        nb[j].append((i, L))
    for _ in range(20):                             # smooth: a label change must pay for the extra wall length
        ch = False
        for i in range(len(pieces)):
            tot = cost[i].sum()
            opts = {own[i]} | {own[j] for j, _ in nb[i]}
            best = min(opts, key=lambda l: (tot - cost[i][l] + lam * sum(L for j, L in nb[i] if own[j] != l), l != own[i]))
            if best != own[i]:
                own[i], ch = best, True
        if not ch:
            break
    polys = [p for _, p in pieces]
    own = tidy(polys, own)

    def compare(q, polys, own):
        l = labels[q - 1]
        r = rings_of([p for p, o in zip(polys, own) if o == q])
        if not r:
            return dict(ring=None, raw=raw[l], dist=9.9, area=-1.0, pieces=0, holes=0, spots=[], loose=0)
        pr, pc = densify(raw[l], 0.25), densify(r[0], 0.25)
        dr, dc = dist_to_ring(pr, r[0]), dist_to_ring(pc, raw[l])
        ratio = poly_area(r[0]) / poly_area(raw[l])
        if dont_care:                               # a curve modelled elsewhere: compare outline + circle with cells + circle
            cx, cz, rad = dont_care
            C = [(cx + rad * math.cos(t * math.pi / 36), cz + rad * math.sin(t * math.pi / 36)) for t in range(72)]
            for pts, dd in ((pr, dr), (pc, dc)):
                dd[:] = np.where([math.hypot(x - cx, z - cz) <= rad + 0.3 for x, z in pts], 0, np.minimum(dd, dist_to_ring(pts, C)))
            circ = np.hypot(U - cx, V - cz) < rad
            on = np.zeros(len(U), bool)
            for (x1, z1), (x2, z2) in zip(r[0], r[0][1:] + r[0][:1]):
                if z1 != z2:
                    on ^= ((z1 > V) != (z2 > V)) & (U < (x2 - x1) * (V - z1) / (z2 - z1) + x1)
            ratio = (on | circ).sum() / ((lab == q) | circ).sum()
        spots = [p for p, v in zip(pr, dr) if v > MAX_DIST] + [p for p, v in zip(pc, dc) if v > MAX_DIST]
        loose = 0
        for cells_on_top in (must if must is not None else carry or {}).get(l, []):   # rooftops standing on this block
            c = np.array([(centre(k)[0] + a, centre(k)[1] + b) for k in cells_on_top for a in (-0.5, 0, 0.5) for b in (-0.5, 0, 0.5)])
            on = np.zeros(len(c), bool)
            for (x1, z1), (x2, z2) in zip(r[0], r[0][1:] + r[0][:1]):
                if z1 != z2:
                    on ^= ((z1 > c[:, 1]) != (z2 > c[:, 1])) & (c[:, 0] < (x2 - x1) * (c[:, 1] - z1) / (z2 - z1) + x1)
            loose += on.mean() < 0.955
            if must is not None and on.mean() < 0.96:
                spots += [tuple(p) for p in c[~on]]
        return dict(ring=r[0], raw=raw[l], dist=round(float(max(dr.max(), dc.max())), 2), area=round(float(ratio - 1), 4),
                    pieces=sum(poly_area(x) > 0 for x in r), holes=sum(poly_area(x) < 0 for x in r), spots=spots, loose=loose)

    res = {l: compare(q, polys, own) for q, l in enumerate(labels, 1)}
    if repair:
        res = do_repair(res, labels, polys, own, grid, (x0, z0, ST), compare, simplify)
        polys, own = res.pop('_polys')
    union = rings_of([p for p, o in zip(polys, own) if o])
    return res, lines, union, [round(t % 90, 1) for t in tuned]


def neighbours(polys):
    edge, adj = {}, defaultdict(float)
    for i, p in enumerate(polys):
        for a, b in zip(p, p[1:] + p[:1]):
            k = tuple(sorted(((round(a[0], 3), round(a[1], 3)), (round(b[0], 3), round(b[1], 3)))))
            if k[0] != k[1]:
                if k in edge and edge[k] != i:
                    adj[(edge[k], i)] += math.dist(*k)
                edge[k] = i
    nb = defaultdict(list)
    for (i, j), L in adj.items():
        nb[i].append((j, L))
        nb[j].append((i, L))
    return nb


def tidy(polys, own):
    """Give detached scraps and enclosed outside pieces to the label they share the longest border with."""
    own = list(own)
    nb = neighbours(polys)
    for _ in range(4):
        comp, seen = defaultdict(list), set()
        for i in range(len(polys)):
            if i in seen:
                continue
            st, c = [i], []
            seen.add(i)
            while st:
                k = st.pop()
                c.append(k)
                for j, L in nb[k]:
                    if j not in seen and own[j] == own[i] and L > 0.02:
                        seen.add(j)
                        st.append(j)
            comp[own[i]].append(c)
        moved = False
        for l, cs in comp.items():
            cs.sort(key=lambda c: -sum(abs(poly_area(polys[k])) for k in c))
            for c in cs[1:]:
                t = Counter()
                for k in c:
                    for j, L in nb[k]:
                        if own[j] != l:
                            t[own[j]] += L
                if t:
                    for k in c:
                        own[k] = t.most_common(1)[0][0]
                    moved = True
        if not moved:
            break
    return own


def same_area(ring, ref):
    """Scale a simplified ring about its centre (a few per cent) so that it encloses the measured area again."""
    f = math.sqrt(poly_area(ref) / poly_area(ring))
    cx, cz = sum(p[0] for p in ref) / len(ref), sum(p[1] for p in ref) / len(ref)
    return [(cx + (x - cx) * f, cz + (z - cz) * f) for x, z in ring]


def clip_ring(ring, p, q, d):
    """Part of ring on the left of the line p->q moved d to the right (p->q: wall of a counter-clockwise block, so left is inside)."""
    L = math.dist(p, q)
    nx, nz = -(q[1] - p[1]) / L, (q[0] - p[0]) / L
    h = [(x - p[0]) * nx + (z - p[1]) * nz + d for x, z in ring]
    out = []
    for i in range(len(ring)):
        (x1, z1), (x2, z2), h1, h2 = ring[i - 1], ring[i], h[i - 1], h[i]
        if h1 * h2 < 0:
            t = h1 / (h1 - h2)
            out.append((x1 + (x2 - x1) * t, z1 + (z2 - z1) * t))
        if h2 >= 0:
            out.append(ring[i])
    return out


def in_ring(x, z, r):
    c = False
    for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
        if (z1 > z) != (z2 > z) and x < (x2 - x1) * (z - z1) / (z2 - z1) + x1:
            c = not c
    return c


def do_repair(res, labels, polys, own, grid, frame, compare, simplify):
    """Where a limit is exceeded, go back to the measured cells: around single points for distance, the whole block for area."""
    x0, z0, ST = frame
    ix = lambda x: math.floor((x - x0) / ST + 0.5)
    iz = lambda z: math.floor((z - z0) / ST + 0.5)
    base_polys, base_own = polys, own
    spots, whole, soft, hits = defaultdict(list), set(), {}, Counter()
    now = res
    for _ in range(12):
        bad = False
        for q, l in enumerate(labels, 1):
            r = now[l]
            if q in whole or not (r['ring'] is None or abs(r['area']) > MAX_AREA or r['spots']):
                continue
            bad = True
            hits[q] += 1
            if q in soft:                            # the simplified measured line is not enough either: exact cells
                del soft[q]
                whole.add(q)
            elif r['ring'] is None or abs(r['area']) > MAX_AREA or hits[q] > 3:
                opts = [same_area(simplify(r['raw'], e), r['raw']) for e in (1.5, 1.3, 1.1, 0.9, 0.7)]
                fit = [o for o in opts if len(o) >= 4 and abs(poly_area(o) / poly_area(r['raw']) - 1) < 0.045 and hausdorff(o, r['raw']) < 1.45]
                soft[q] = min(fit or opts[2:3], key=len)
                spots.pop(q, None)
            else:
                spots[q] += r['spots']
        if not bad:
            break
        zone = {}
        for q in set(spots) | whole:
            cs = {(int(i), int(j)) for j, i in zip(*np.where(grid == q))}
            if q in whole:
                r = res[labels[q - 1]]['ring'] or []
                c0 = cs | {(ix(x), iz(z)) for x, z in (densify(r) if r else [])}
                rad = 1
            else:
                c0, rad = {(ix(x), iz(z)) for x, z in spots[q]}, hits[q] - 1 - 1
            zone[q] = {(i + a, j + b) for i, j in c0 for a in range(-rad, rad + 1) for b in range(-rad, rad + 1)}
        allz = set().union(*zone.values()) if zone else set()
        cuts = [(math.pi / 2, -(x0 + (i - 0.5) * ST)) for i in {i + e for i, _ in allz for e in (0, 1)}]
        cuts += [(0.0, z0 + (j - 0.5) * ST) for j in {j + e for _, j in allz for e in (0, 1)}]
        for r in soft.values():
            for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
                a = math.atan2(z2 - z1, x2 - x1)
                cuts.append((a, -math.sin(a) * x1 + math.cos(a) * z1))
        polys, own = [], []
        for p, o in zip(base_polys, base_own):
            for _, part in split(p, cuts):
                polys.append(part)
                own.append(o)
        for n, p in enumerate(polys):
            cx, cz = sum(v[0] for v in p) / len(p), sum(v[1] for v in p) / len(p)
            c = (ix(cx), iz(cz))
            g = int(grid[c[1], c[0]]) if 0 <= c[1] < grid.shape[0] and 0 <= c[0] < grid.shape[1] else 0
            if any(c in zn and (g == q or own[n] == q) for q, zn in zone.items()):
                own[n] = g
            for q, r in soft.items():
                if in_ring(cx, cz, r):
                    own[n] = q
                elif own[n] == q:
                    own[n] = g if g != q else -1
        nbp = neighbours(polys) if -1 in own else {}
        while -1 in own:                            # sliver between the cells and the simplified line: goes to the longest neighbour
            n = own.index(-1)
            t = Counter()
            for j, L in nbp[n]:
                if own[j] not in (-1, *soft):
                    t[own[j]] += L
            own[n] = t.most_common(1)[0][0] if t else 0
        own = tidy(polys, own)
        now = {l: compare(q, polys, own) for q, l in enumerate(labels, 1)}
    status = {q: 'measured' if q in whole else 'measured_simplified' if q in soft else 'straightened_except_spots' if q in spots else 'straightened' for q in range(1, len(labels) + 1)}
    for q, l in enumerate(labels, 1):               # a neighbour that kept its cells also bends the shared border of this block
        if status[q] == 'straightened' and (spots or whole or soft) and res[l]['ring'] and now[l]['ring'] and hausdorff(res[l]['ring'], now[l]['ring']) > 0.05:
            status[q] = 'straightened_except_spots'
    out = {l: dict(compare(q, polys, own), status=status[q]) for q, l in enumerate(labels, 1)}
    out['_polys'] = (polys, own)
    return out
