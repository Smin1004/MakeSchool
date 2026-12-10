"""Baeyang pavilion (comparison.md item 13): one gable between two columns of tower / lower part / tower.

usage (from repo root): python -X utf8 Reference/tools/vworld/fit_pavilion.py <scratch>/vw_grid.json Reference/tools/vworld/outline_shapes.json
Reads the stored grid only. u runs across the ridge, v along it (axis 66 degrees, origin (-45, -116)). Adds 'B08_pavilion' to the file.
"""
import sys, json, math, itertools

g = json.load(open(sys.argv[1]))
G = g['G']
NX = int((G['x1'] - G['x0']) // G['st']) + 1
AX, OX, OZ, ST = 66.0, -45.0, -116.0, G['st']
t = math.radians(AX)
U, V = (math.sin(t), -math.cos(t)), (math.cos(t), math.sin(t))
cells = []
for k, d in enumerate(g['dsm'].split(',')):
    x, z = G['x0'] + (k % NX) * ST, G['z0'] + (k // NX) * ST
    if d != 'n' and -66 < x < -26 and -138 < z < -98:
        cells.append(((x - OX) * U[0] + (z - OZ) * U[1], (x - OX) * V[0] + (z - OZ) * V[1], int(d) / 10))
NAMES = ['4', '4nw', '4w', '9', '24', '4e', '4se']


def rects(p):
    u0, u1, u2, u3, g0, g1, w0, w1, w2, w3, e0, e1, e2, e3 = p
    return {'4': (u1, u2, g0, g1), '4nw': (u0, u1, w2, w3), '4w': (u0, u1, w1, w2), '9': (u0, u1, w0, w1), '24': (u2, u3, e2, e3), '4e': (u2, u3, e1, e2), '4se': (u2, u3, e0, e1)}


def kind(d):
    return 'mid' if 87.4 <= d <= 87.8 else 'tower' if 89.6 <= d <= 90.25 else 'gable' if 90.25 < d < 95.5 else ''


WANT = {'4': ('gable', 'tower'), '4nw': ('tower',), '9': ('tower',), '24': ('tower',), '4se': ('tower',), '4w': ('mid', 'tower'), '4e': ('mid', 'tower')}


def cost(p):
    R, c = rects(p), 0.0
    if any(b - a < 1 for a, b in [(r[0], r[1]) for r in R.values()] + [(r[2], r[3]) for r in R.values()]):
        return 1e9
    n = dict.fromkeys(R, 0)
    for u, v, d in cells:
        q = next((i for i, r in R.items() if r[0] <= u < r[1] and r[2] <= v < r[3]), None)
        k = kind(d)
        if q is None:
            c += 1.0 * bool(k)
        else:
            n[q] += 1
            c += 0 if k == WANT[q][0] else 0.25 if k in WANT[q] else 1.0
    for i, r in R.items():
        a = (r[1] - r[0]) * (r[3] - r[2])
        c += 30 * max(0, abs(a / max(n[i], 1) / ST / ST - 1) - 0.04)
    return c


p = [-9.8, -6.2, 4.7, 8.4, -12.3, 9.4, -12.3, -4.8, 2.4, 9.4, -12.3, -4.8, 2.4, 9.4]
best, step = cost(p), 0.6
for step in (0.6, 0.3, 0.15, 0.08, 0.3, 0.15, 0.05):
    ch = True
    while ch:
        ch = False
        for js in [(j,) for j in range(14)] + list(itertools.combinations(range(14), 2)):
            for s in itertools.product((step, -step), repeat=len(js)):
                q = p[:]
                for j, a in zip(js, s):
                    q[j] += a
                c = cost(q)
                if c < best - 1e-6:
                    p, best, ch = q, c, True
R = rects(p)
n = {i: [c for c in cells if r[0] <= c[0] < r[1] and r[2] <= c[1] < r[3]] for i, r in R.items()}
print('cost %.2f' % best, {i: (round((r[1] - r[0]) * (r[3] - r[2]), 1), len(n[i]) * ST * ST) for i, r in R.items()})
# roof planes of the gable: height against distance from the ridge
gab = [(u, d) for u, v, d in n['4'] if kind(d) == 'gable']
fit = lambda c0: (lambda m, q: (sum((d - q - m * abs(u - c0)) ** 2 for u, d in gab), c0, m, q))(*(lambda xs, ys, k: (lambda m: (m, (sum(ys) - m * sum(xs)) / k))((k * sum(a * b for a, b in zip(xs, ys)) - sum(xs) * sum(ys)) / (k * sum(a * a for a in xs) - sum(xs) ** 2)))([abs(u - c0) for u, _ in gab], [d for _, d in gab], len(gab)))
err, c0, m, q = min(fit(-2 + 0.05 * i) for i in range(50))
half = max(R['4'][1] - c0, c0 - R['4'][0])
print('ridge u %.2f (centre of the gable %.2f), slope %.2f, ridge %.1f, eave %.1f, rms %.2f' % (c0, (R['4'][0] + R['4'][1]) / 2, m, q, q + m * half, math.sqrt(err / len(gab))))
roof = {i: sorted(d for *_, d in c)[len(c) // 2] for i, c in n.items()}
xz = lambda u, v, n=6: dict(x=round(OX + u * U[0] + v * V[0], n), z=round(OZ + u * U[1] + v * V[1], n))     # exact, so that shared walls fall on one line
S = json.load(open(sys.argv[2], encoding='utf-8'))
mid = (R['4'][0] + R['4'][1]) / 2
S['B08_pavilion'] = dict(basis='항공사진의 박공과 모서리 탑, VWorld 격자 높이 (comparison.md 13번)', axis_deg=AX, rects={i: [xz(r[0], r[2]), xz(r[1], r[2]), xz(r[1], r[3]), xz(r[0], r[3])] for i, r in R.items()},
                         roof_elev_m=roof, ridge_elev_m=round(q, 1), eave_elev_m=round(q + m * half, 1), ridge_from=xz(mid, R['4'][2], 2), ridge_to=xz(mid, R['4'][3], 2))
print(S['B08_pavilion']['roof_elev_m'], S['B08_pavilion']['ridge_elev_m'], S['B08_pavilion']['eave_elev_m'])
json.dump(S, open(sys.argv[2], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
