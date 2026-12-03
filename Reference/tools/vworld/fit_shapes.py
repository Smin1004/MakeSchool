"""Straight outlines for blocks whose shape was confirmed on the aerial photo (comparison.md, items 1, 2, 3, 9, 10, 21).

usage (from repo root): python -X utf8 Reference/tools/vworld/fit_shapes.py Reference/campus_local.json Reference/tools/vworld/outline_shapes.json

The photo only says which walls are straight: that is the list of corners per building below. Where the corners are comes from the
measured cells (footprint_measured): they are moved until the blocks cover their own cells as well as possible.
A corner may be tied to the line between two others ('on'), so that a wall stays straight past a block border.
rebuild_blocks.py reads the result. EXCEPTIONS are per block (brain decision 2026-12-03, at most 2.5 m, only B02 items 1-3).
"""
import sys, json, math, os
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import outlines as OL
from polish import inside, simple

# corners: name -> (x, z) start value, or ('on', A, B, t); faces: block number -> corners counter-clockwise
TEMPLATE = {
    'B02_Hocheon': dict(
        pts=dict(P0=(18.4, 96.6), P1=(21.5, 95.5), P2=(46.5, 85.2), P3=(53.5, 84.3), P4=(57.5, 119.3), P5=(49, 119.3), P6=(48.5, 126.5), P7=(34, 127.6),
                 Q=('on', 'P1', 'P7', 0.5), T=(33.5, 130.6), R=('on', 'P0', 'T', 0.5), N1=(43.5, 128.2), N2=('on', 'P7', 'P6', 0.65), S1=(57.5, 125.2), S2=('on', 'P5', 'P6', 0.8)),
        faces={'286': ['P1', 'P2', 'P5', 'S2', 'P6', 'N2', 'P7', 'Q'], '283': ['P2', 'P3', 'P4', 'P5'], '324': ['P5', 'P4', 'S1', 'S2'],
               '290': ['P0', 'P1', 'Q', 'R'], '311': ['R', 'Q', 'P7', 'N2', 'N1', 'T']}),
    'B05_Jideok': dict(
        pts=dict(A=(-26, -29), B=(-33, -27), C=(-37, -39), D=(-36, -39.5), E=(-41, -55.5), F=(-35, -58), G=(-36, -62), H=(-26, -65), I=(-20, -44), J=(-14, -46), K=(-10, -34),
                 L=(-25.2, -68.3), M=(-35.6, -77), N=(-42.5, -70.8), O=(-44.5, -63.5)),
        faces={'90': ['A', 'D', 'E', 'F', 'G', 'H', 'I', 'J', 'K'], '136': ['A', 'B', 'C', 'D'], '75': ['E', 'O', 'N', 'M', 'L', 'H', 'G', 'F']}),
    'B09_Club': dict(pts=dict(A=(-29, -8), B=(-17, -14), C=(-1, 18), D=(-16, 23)), faces={'162': ['A', 'B', 'C', 'D']}),
    'B11_Kindergarten': dict(pts=dict(A=(-27, 80), B=(-13.5, 74), C=(-16, 60), D=(-12, 56), E=(-8.5, 64), F=(-4, 79), G=(-24, 88)), faces={'227': ['A', 'B', 'C', 'D', 'E', 'F', 'G']}),
}
LIMIT = {'B02_Hocheon': 2.5}        # the search may go up to this for the EXC blocks only; anything above 1.5 m becomes a listed exception
EXC = {'286', '290', '311'}
BASIS = {'B02_Hocheon': '항공사진과 로드뷰에서 타워 벽이 곧은 한 면 (comparison.md 1~3번)', 'B05_Jideok': '항공사진에서 W쪽의 작은 단차가 보이지 않음 (9번)',
         'B09_Club': '항공사진에서 지붕 E변이 곧음 (21번)', 'B11_Kindergarten': '항공사진에서 ㄱ자 건물 (10번)'}
LOCAL = {b['code']: b for b in json.load(open(sys.argv[1], encoding='utf-8'))['buildings']}
out = {}
for code, t in TEMPLATE.items():
    raw = {k['block_id'].split('#')[1]: [(p['x'], p['z']) for p in k['footprint_measured']] for k in LOCAL[code]['blocks'] if k['block_id'].split('#')[1] in t['faces']}
    tops = {}
    for k in LOCAL[code]['blocks']:
        if k['supported_by'] and k['mass_status'] == 'include' and k['shape'] == 'prism':
            tops.setdefault(k['supported_by'].split('#')[1], []).append([(p['x'], p['z']) for p in k['footprint']])
    P = [p for r in raw.values() for p in r]
    xs, zs = [p[0] for p in P], [p[1] for p in P]
    ST = 0.375
    U, V = np.meshgrid(np.arange(min(xs) - 3, max(xs) + 3, ST), np.arange(min(zs) - 3, max(zs) + 3, ST))
    S = np.c_[U.ravel(), V.ravel()]
    lab = np.zeros(len(S), int)
    ids = list(t['faces'])
    for n, i in enumerate(ids, 1):
        lab[inside(S, raw[i])] = n
    dr = {i: OL.densify(raw[i], 0.5) for i in ids}
    ts = {}
    for i, rs in tops.items():
        ts[i] = [S[inside(S, r)] for r in rs]
    par = [[n, j] for n, p in t['pts'].items() if p[0] != 'on' for j in (0, 1)] + [[n, 3] for n, p in t['pts'].items() if p[0] == 'on']
    val = {n: list(p) for n, p in t['pts'].items()}

    def rings(v):
        at = {n: tuple(p) for n, p in v.items() if p[0] != 'on'}
        for n, p in v.items():
            if p[0] == 'on':
                a, b = at[p[1]], at[p[2]]
                at[n] = (a[0] + (b[0] - a[0]) * p[3], a[1] + (b[1] - a[1]) * p[3])
        return {i: [at[n] for n in f] for i, f in t['faces'].items()}

    def dev(i, r):
        return max(OL.dist_to_ring(dr[i], r).max(), OL.dist_to_ring(OL.densify(r, 0.5), raw[i]).max()), OL.poly_area(r) / OL.poly_area(raw[i]) - 1

    def cost(v, lim):
        R = rings(v)
        if not all(simple(r) for r in R.values()):
            return 1e9
        m = np.zeros(len(S), int)
        for n, i in enumerate(ids, 1):
            m[inside(S, R[i])] = n
        c = (m != lab).sum() * ST * ST
        for i, r in R.items():
            d, a = dev(i, r)
            c += 60 * max(0, d - (lim if code in LIMIT and i in EXC else 1.5) + 0.02) + 1500 * max(0, abs(a) - 0.047)
            for q in ts.get(i, []):
                c += 3000 * max(0, 0.955 - inside(q, r).mean())
        return c
    for lim in [q for q in (1.5, 1.6, 1.7, 1.8, 2.0, 2.5) if q <= LIMIT.get(code, 1.5)]:        # smallest exception that works
        v = {n: list(p) for n, p in val.items()}
        best = cost(v, lim)
        step = 0.8
        while step > 0.04:
            better = False
            for n, j in par:
                for s in (step, -step):
                    old = v[n][j]
                    v[n][j] = old + (s if j != 3 else s * 0.04)
                    c = cost(v, lim)
                    if c < best - 1e-6:
                        best, better = c, True
                        break
                    v[n][j] = old
            if not better:
                step /= 2
        R = rings(v)
        D = {i: dev(i, r) for i, r in R.items()}
        print(code, 'limit', lim, 'cost %.1f' % best, {i: ('%.2f m' % d, '%+.1f%%' % (100 * a)) for i, (d, a) in D.items()}, flush=True)
        if all(d <= (lim if code in LIMIT and i in EXC else 1.5) + 0.005 and abs(a) <= 0.05 for i, (d, a) in D.items()):
            break
    ok = all(d <= (lim if code in LIMIT and i in EXC else 1.5) + 0.005 and abs(a) <= 0.05 for i, (d, a) in D.items())
    out[code] = dict(ok=bool(ok), basis=BASIS[code], blocks={i: [dict(x=round(x, 2), z=round(z, 2)) for x, z in r] for i, r in R.items()},
                     distance_m={i: round(float(d), 2) for i, (d, _) in D.items()}, exceptions={i: round(float(d), 2) for i, (d, _) in D.items() if d > 1.505})
json.dump(out, open(sys.argv[2], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
