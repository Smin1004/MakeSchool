"""Fewer short wall pieces (teeth) on already straightened ground blocks of one building.

All blocks are handled as one net of shared corners: a change moves the corner in every block that uses it,
so neighbours keep exactly the same border. A run of corners is replaced by one straight wall (along a building
axis or along the run itself) or by one corner. A change is kept only if it stays inside the same limits as before:
1.5 m to the measured outline, 5 % area, >= 95 % of every include rooftop on its support.
The share of wall length along the building axes must not fall below the start value in any block (straight walls matter
more than a short-edge count of 0). Only target blocks are cleaned; a neighbour changes only where the shared border must move.
"""
import math
import numpy as np
import outlines as OL

SHORT = 1.6
MAX_DIST = 1.495        # leaves room for rounding to 1 cm
MAX_AREA = 0.049
MIN_SUPPORT = 0.9525
SPREAD = 12.0           # one corner or tooth is worth about 0.1 m of mean distance to the measured outline


def corners(r):
    """Ring without repeated and collinear points (tolerance a little above the 1 cm that node() accepts)."""
    r = [p for i, p in enumerate(r) if math.dist(p, r[i - 1]) > 1e-6]
    ch = True
    while ch and len(r) > 3:
        ch = False
        for i in range(len(r)):
            a, b, c = r[i - 1], r[i], r[(i + 1) % len(r)]
            L = math.dist(a, c)
            if L < 1e-6 or abs((c[0] - a[0]) * (b[1] - a[1]) - (c[1] - a[1]) * (b[0] - a[0])) / L < 0.012:
                r.pop(i)
                ch = True
                break
    return r


def simple(r):
    n = len(r)
    P = np.array(r)
    Q = np.roll(P, -1, 0)
    d = Q - P
    cr = lambda ax, az, bx, bz: ax * bz - az * bx
    s1 = cr(d[:, None, 0], d[:, None, 1], P[None, :, 0] - P[:, None, 0], P[None, :, 1] - P[:, None, 1])
    s2 = cr(d[:, None, 0], d[:, None, 1], Q[None, :, 0] - P[:, None, 0], Q[None, :, 1] - P[:, None, 1])
    X = (s1 * s2 < -1e-9)
    X = X & X.T
    i, j = np.where(X)
    return not any(abs(a - b) not in (0, 1, n - 1) for a, b in zip(i, j)) and OL.poly_area(r) > 1


def inside(P, r):
    on = np.zeros(len(P), bool)
    for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
        if z1 != z2:
            on ^= ((z1 > P[:, 1]) != (z2 > P[:, 1])) & (P[:, 0] < (x2 - x1) * (P[:, 1] - z1) / (z2 - z1) + x1)
    return on


def samples(r, st=0.125):
    xs, zs = [p[0] for p in r], [p[1] for p in r]
    U, V = np.meshgrid(np.arange(math.floor(min(xs) / st), math.ceil(max(xs) / st)) * st + st / 2, np.arange(math.floor(min(zs) / st), math.ceil(max(zs) / st)) * st + st / 2)
    P = np.c_[U.ravel(), V.ravel()]
    return P[inside(P, r)]


def node(rings):
    """Give every ring the corners of its neighbours that lie on its walls; nearly equal corners become equal."""
    pts = []

    def snap(p):
        for q in pts:
            if math.dist(p, q) < 0.01:
                return q
        pts.append(p)
        return p
    rings = {i: [snap(tuple(map(float, p))) for p in r] for i, r in rings.items()}
    out = {}
    for i, r in rings.items():
        n = []
        for a, b in zip(r, r[1:] + r[:1]):
            L = math.dist(a, b)
            if L == 0:
                continue
            ux, uz = (b[0] - a[0]) / L, (b[1] - a[1]) / L
            mid = []
            for q in pts:
                t, h = (q[0] - a[0]) * ux + (q[1] - a[1]) * uz, (q[1] - a[1]) * ux - (q[0] - a[0]) * uz
                if 0.005 < t < L - 0.005 and abs(h) < 0.01:
                    mid.append((t, q))
            n += [a] + [q for _, q in sorted(mid)]
        out[i] = n
    return out


def cross(p, u, q, v):
    """Point where the line p+u meets the line q+v."""
    d = u[0] * v[1] - u[1] * v[0]
    if abs(d) < 0.25 * math.hypot(*u) * math.hypot(*v):     # flatter than about 15 degrees
        return None
    t = ((q[0] - p[0]) * v[1] - (q[1] - p[1]) * v[0]) / d
    return (p[0] + u[0] * t, p[1] + u[1] * t)


def teeth(r):
    return sum(math.dist(a, b) < SHORT for a, b in zip(r, r[1:] + r[:1]))


def jags(r):
    """Like teeth, but fading out between 1.6 and 2.4 m, so a 1.7 m tooth is not free."""
    return sum(min(1.0, max(0.0, (2.4 - math.dist(a, b)) / 0.8)) for a, b in zip(r, r[1:] + r[:1]))


def spikes(r):
    """Corners sharper than 60 degrees (inside or outside): building walls hardly ever meet like that."""
    n = 0
    for a, b, c in zip(r[-1:] + r[:-1], r, r[1:] + r[:1]):
        u = (math.atan2(a[1] - b[1], a[0] - b[0]) - math.atan2(c[1] - b[1], c[0] - b[0])) % (2 * math.pi)
        n += min(u, 2 * math.pi - u) < math.radians(60)
    return n


def polish(rings, raw, axes, tops, cyl=None, targets=None, log=print):
    """rings/raw {block: ring}; axes in degrees modulo 90; tops [(supporter, rooftop ring)]. Returns (rings, union rings)."""
    rings = {i: list(rings[i]) for i in sorted(rings, key=str)}      # fixed order and start corner: same input, same result
    for i, r in rings.items():
        k = r.index(min(r))
        rings[i] = r[k:] + r[:k]
    net = node(rings)
    start = {i: corners(r) for i, r in net.items()}
    dirs = [math.radians(a + 90 * q) for a in axes for q in (0, 1)]
    tops = [(s, samples(t)) for s, t in tops]
    dense_raw = {i: OL.densify(r, 0.25) for i, r in raw.items()}
    C = [(cyl[0] + cyl[2] * math.cos(t * math.pi / 36), cyl[1] + cyl[2] * math.sin(t * math.pi / 36)) for t in range(72)] if cyl else None
    gp = {}
    if cyl:
        for i, r in raw.items():
            xs, zs = [p[0] for p in r + C], [p[1] for p in r + C]
            U, V = np.meshgrid(np.arange(min(xs) - 2, max(xs) + 2, 0.25), np.arange(min(zs) - 2, max(zs) + 2, 0.25))
            P = np.c_[U.ravel(), V.ravel()]
            circ = np.hypot(P[:, 0] - cyl[0], P[:, 1] - cyl[1]) < cyl[2]
            gp[i] = (P, circ, (inside(P, r) | circ).sum())

    def measure(i, r):
        dc = OL.densify(r, 0.25)
        a, b = OL.dist_to_ring(dense_raw[i], r), OL.dist_to_ring(dc, raw[i])
        if cyl:
            for pts, dd in ((dense_raw[i], a), (dc, b)):
                dd[:] = np.where([math.hypot(x - cyl[0], z - cyl[1]) <= cyl[2] + 0.3 for x, z in pts], 0, np.minimum(dd, OL.dist_to_ring(pts, C)))
            P, circ, full = gp[i]
            da = (inside(P, r) | circ).sum() / full - 1
        else:
            da = OL.poly_area(r) / OL.poly_area(raw[i]) - 1
        return float(max(a.max(), b.max())), float(da), float(a.mean() + b.mean())

    def support(i, r):
        return [inside(P, r).mean() for s, P in tops if s == i]

    lim = {}
    for i, r in start.items():
        d, a, _ = measure(i, r)
        lim[i] = (max(MAX_DIST, d), max(MAX_AREA, abs(a)), [min(MIN_SUPPORT, s) for s in support(i, r)])

    def off_axis(r):
        t = 0.0
        for a, b in zip(r, r[1:] + r[:1]):
            g = math.atan2(b[1] - a[1], b[0] - a[0])
            if min(abs((g - d + math.pi / 2) % math.pi - math.pi / 2) for d in dirs) > 0.035:
                t += math.dist(a, b)
        return t

    def on_share(r, tol=math.radians(0.9)):
        s = t = 0.0
        for a, b in zip(r, r[1:] + r[:1]):
            g, L = math.atan2(b[1] - a[1], b[0] - a[0]), math.dist(a, b)
            t += L
            s += L * (min(abs((g - d + math.pi / 2) % math.pi - math.pi / 2) for d in dirs) < tol)
        return s / t
    floor = {i: on_share(r) for i, r in start.items()}
    targets = set(net) if targets is None else {i for i in net if i in targets}

    def cost(i, r):
        return jags(r) + 0.25 * len(r) + 0.2 * off_axis(r) + 2.0 * spikes(r)

    def apply(move):
        """net after moving corners, only the rings that change."""
        out = {}
        for i, r in net.items():
            if any(p in move for p in r):
                n = [move.get(p, p) for p in r]
                n = [p for k, p in enumerate(n) if p != n[k - 1]]
                out[i] = n
        return out

    def slide(v, along, L):
        """New place of corner v on line L=(point, direction): along the wall `along`, else straight across."""
        q = cross(v, along, *L) if along else None
        if q is None or math.dist(q, v) > 2.2:
            t = (v[0] - L[0][0]) * L[1][0] + (v[1] - L[0][1]) * L[1][1]
            q = (L[0][0] + L[1][0] * t, L[0][1] + L[1][1] * t)
        return q

    def wall_at(v, run):
        """Direction of a wall that ends in corner v and does not belong to the run."""
        for r in net.values():
            for k, p in enumerate(r):
                if p == v:
                    for q in (r[k - 1], r[(k + 1) % len(r)]):
                        if q not in run:
                            return (q[0] - v[0], q[1] - v[1])
        return None

    def moves():
        for i in net:
            if i not in targets:
                continue
            c = corners(net[i])
            n = len(c)
            for k in range(n):
                for m in range(2, min(9, n - 2)):
                    run = [c[(k + j) % n] for j in range(m)]
                    if not any(math.dist(a, b) < 2.4 for a, b in zip(run, run[1:])):
                        continue
                    prev, nxt = c[k - 1], c[(k + m) % n]
                    # corners of the net on this stretch, with those of neighbours in between
                    r = net[i]
                    s, e = r.index(run[0]), r.index(run[-1])
                    full = r[s:e + 1] if s <= e else r[s:] + r[:e + 1]
                    u0, u1 = (run[0][0] - prev[0], run[0][1] - prev[1]), (run[-1][0] - nxt[0], run[-1][1] - nxt[1])
                    q = cross(run[0], u0, run[-1], u1)      # one corner instead of the run
                    if q and max(math.dist(q, p) for p in (run[0], run[-1])) < 4:
                        yield {p: q for p in full}
                    if m <= 3:
                        for q in run:
                            yield {p: q for p in full if p != q}
                    seg = [((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, math.dist(a, b)) for a, b in zip(run, run[1:])]
                    w = sum(x[2] for x in seg)
                    mx, mz = sum(x[0] * x[2] for x in seg) / w, sum(x[1] * x[2] for x in seg) / w
                    ch = math.atan2(run[-1][1] - run[0][1], run[-1][0] - run[0][0])
                    for d in dirs + [ch]:
                        if abs((d - ch + math.pi / 2) % math.pi - math.pi / 2) > 0.9:
                            continue
                        u = (math.cos(d), math.sin(d))
                        for o in (0, 0.12, -0.12, 0.25, -0.25, 0.4, -0.4, 0.6, -0.6, 0.8, -0.8):
                            L = ((mx - u[1] * o, mz + u[0] * o), u)
                            mv = {p: slide(p, u0 if p == run[0] else u1 if p == run[-1] else wall_at(p, full), L) for p in full}
                            yield mv

    same = lambda a, b: len(a) == len(b) and all(min(math.dist(p, q) for q in b) < 0.005 for p in a)
    phase = 1                                       # 1: other blocks frozen, 2: their shared border may move
    for _ in range(120):
        base = {i: cost(i, corners(r)) for i, r in net.items()}
        cand = []
        for mv in moves():
            mv = {p: (round(q[0], 4), round(q[1], 4)) for p, q in mv.items()}
            if any(math.dist(p, q) > 4 for p, q in mv.items()):
                continue
            ch = apply(mv)
            if any(len(r) < 3 for r in ch.values()):
                continue
            cs = {i: corners(r) for i, r in ch.items()}
            gain = sum(base[i] - cost(i, r) for i, r in cs.items())
            if gain <= 0.3 or any(len(r) < 4 or on_share(r) < floor[i] - 1e-4 for i, r in cs.items()):
                continue
            rest = {i for i in cs if i not in targets and not same(cs[i], corners(net[i]))}
            if rest and (phase == 1 or any(teeth(cs[i]) > teeth(corners(net[i])) for i in rest)
                         or sum(jags(corners(net[i])) - jags(cs[i]) for i in cs if i in targets) < 0.9):
                continue
            cand.append((gain, len(cand), ch, cs))
        cand.sort(key=lambda t: (-round(t[0], 1), t[1]))
        pick = None
        for gain, _, ch, cs in cand:
            if pick and gain < pick[0] - 0.75:
                break
            ok, spread = True, 0.0
            for i, r in cs.items():
                if not simple(r):
                    ok = False
                    break
                d, a, mean = measure(i, r)
                if d > lim[i][0] or abs(a) > lim[i][1] or any(s < t for s, t in zip(support(i, r), lim[i][2])):
                    ok = False
                    break
                spread += mean - measure(i, corners(net[i]))[2]
            if not ok:
                continue
            u = OL.rings_of(list({**net, **ch}.values()))
            if len(u) != 1 or not simple(corners(list(u[0]))):
                continue
            val = gain - SPREAD * spread
            if pick and val <= pick[1]:
                continue
            after = {i: corners(r) for i, r in node({**net, **ch}).items()}     # as it will be stored
            if any(on_share(r) < floor[i] - 1e-4 or (i not in targets and teeth(r) > teeth(start[i])) for i, r in after.items()):
                continue
            if not pick or val > pick[1]:
                pick = (gain, val, ch)
        if not pick or pick[1] <= 0:
            if phase == 2:
                break
            phase = 2
            continue
        net.update(pick[2])
        net = node(net)
    out = {i: corners(r) for i, r in net.items()}
    for i in out:
        kind = '' if i in targets else ' (kept)' if same(start[i], out[i]) else ' (neighbour, shared border moved)'
        d, a, _ = measure(i, out[i])
        log(f'   polish {i}{kind}: on-axis {floor[i]:.1%} -> {on_share(out[i]):.1%}, short edges {teeth(start[i])} -> {teeth(out[i])}, corners {len(start[i])} -> {len(out[i])}, dist {d:.2f} area {a:+.1%}')
    return out, OL.rings_of(list(net.values())), {i: 1 - on_share(r) for i, r in out.items()}
