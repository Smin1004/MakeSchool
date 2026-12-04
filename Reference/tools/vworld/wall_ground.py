"""Terrain against the outside of selected walls: where the ground stands above a block's first floor, the wall is earth-bermed.

usage (from repo root): python -X utf8 Reference/tools/vworld/wall_ground.py <scratch>/vw_grid.json Reference/campus_local.json Reference/tools/vworld/outline_shapes.json
Reads the stored grid only. Writes 'earth_bermed' (block -> edges) into outline_shapes.json; build.py attaches it to the blocks.
Run after build.py has the final outlines and floor levels, then run build.py again.
"""
import sys, json, math

BLOCKS = ['B07_Library#31']          # brain request 2026-12-04 (library ground floor moved to 16.4)
OUT_M, STEP, MIN_M = 1.5, 0.75, 0.3  # sample 1.5 m outside the wall every 0.75 m; ignore less than 0.3 m

g = json.load(open(sys.argv[1]))
G = g['G']
NX = int((G['x1'] - G['x0']) // G['st']) + 1
T = [int(v) / 10 - 40 for v in g['dtm'].split(',')]


def ground(x, z):
    i, j = (x - G['x0']) / G['st'], (z - G['z0']) / G['st']
    a, b = int(i), int(j)
    u, v = i - a, j - b
    q = lambda p, r: T[r * NX + p]
    return q(a, b) * (1 - u) * (1 - v) + q(a + 1, b) * u * (1 - v) + q(a, b + 1) * (1 - u) * v + q(a + 1, b + 1) * u * v


blocks = {k['block_id']: k for b in json.load(open(sys.argv[2], encoding='utf-8'))['buildings'] for k in b.get('blocks', [])}
out = {}
for bid in BLOCKS:
    k = blocks[bid]
    r, g0 = k['footprint'], k['ground_floor_y']
    edges = []
    for i, (p, q) in enumerate(zip(r, r[1:] + r[:1])):
        L = math.hypot(q['x'] - p['x'], q['z'] - p['z'])
        nx, nz = (q['z'] - p['z']) / L, -(q['x'] - p['x']) / L      # outward normal of a counter-clockwise ring
        n = max(2, int(L / STEP))
        hs = [ground(p['x'] + (q['x'] - p['x']) * t / n + nx * OUT_M, p['z'] + (q['z'] - p['z']) * t / n + nz * OUT_M) - g0 for t in range(n + 1)]
        top = max(hs)
        print(bid, i, 'L %.1f' % L, 'ground above 1F: min %.1f max %.1f' % (min(hs), top))
        if top >= MIN_M:
            edges.append(dict(edge=i, x0=p['x'], z0=p['z'], x1=q['x'], z1=q['z'], ground_above_floor_min_m=round(max(0, min(hs)), 1), ground_above_floor_max_m=round(top, 1),
                              conf='관측 계산 (VWorld 지형을 벽 1.5 m 바깥에서 0.75 m 간격으로 읽음, 지형 해상도 1.5 m)'))
    out[bid] = edges
S = json.load(open(sys.argv[3], encoding='utf-8'))
S['earth_bermed'] = out
json.dump(S, open(sys.argv[3], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
