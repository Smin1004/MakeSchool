"""Validate facade_rules.json against campus_local.json and facades.json. Reads repository files only; exit code 1 when a check fails.

usage (from repo root): python -I -X utf8 Reference/tools/check_facade_rules.py Reference [facade_rules.json]

Fails on: unknown block_id, hold block, edge that does not exist or whose end points moved, wall listed on no face or twice,
placeholder face/wall carrying values, observed text that is not a literal part of facades.json, value without conf,
zone edge not marked observed (or the other way round), bay/floor numbers that facades.json does not have, size-like fields.
"""
import sys, json, math
sys.stdout.reconfigure(encoding='utf-8')   # Windows consoles default to cp949, which cannot print some characters (e.g. the dash)

root = sys.argv[1]
load = lambda p: json.load(open(p, encoding='utf-8'))
R = load(sys.argv[2] if len(sys.argv) > 2 else f'{root}/facade_rules.json')
L = {b['code']: b for b in load(f'{root}/campus_local.json')['buildings']}
F = {b['code']: {f['face']: f for f in b['faces']} for b in load(f'{root}/facades.json')['buildings']}
NONE = '미확보'
TEXT = dict(window_type='window_type_conf', curtain_wall='curtain_wall_conf', material='material_conf', color_note='color_conf', entrance='entrance_conf')
WALL_KEYS = {'block_id', 'edge', 'x0', 'z0', 'x1', 'z1', 'length_m', 'azimuth_deg', 'exposure', 'neighbor_block_id', 'face_note', 'status', 'zone_ids'}
ZONE_KEYS = {'zone_id', 'label', 'order_from_left', 'block_ids', 'edges', 'map_conf', 'map_basis', 'bays', 'bays_conf', 'bays_note', 'bands', *TEXT, *TEXT.values()}
BAND_KEYS = {'order_from_bottom', 'label', 'floor_from', 'floor_to', 'floors_conf', *TEXT, *TEXT.values()}
fails = []
bad = lambda m: fails.append(m)
rows, seen_n, ph_n = [], 0, 0


def block(n, where):
    k = next((k for k in L[n.split('#')[0]].get('blocks', []) if k['block_id'] == n), None) if n.split('#')[0] in L else None
    if k is None:
        bad(f'{where}: block_id {n} does not exist')
    elif k['mass_status'] != 'include':
        bad(f'{where}: {n} is a {k["mass_status"]} block')
    return k


def edge_ok(w, where):
    k = block(w['block_id'], where)
    if k is None:
        return
    if k['shape'] == 'cylinder':
        if w['edge'] != -1:
            bad(f'{where}: cylinder {w["block_id"]} must use edge -1')
        return
    r = k['footprint']
    if not 0 <= w['edge'] < len(r):
        bad(f'{where}: {w["block_id"]} has no edge {w["edge"]}')
        return
    p, q = r[w['edge']], r[(w['edge'] + 1) % len(r)]
    if max(abs(p['x'] - w['x0']), abs(p['z'] - w['z0']), abs(q['x'] - w['x1']), abs(q['z'] - w['z1'])) > 0.011:
        bad(f'{where}: {w["block_id"]} edge {w["edge"]} has moved, run build_facade_rules.py again')


def texts(o, rec, where):
    for t, c in TEXT.items():
        if o[t] and o[t] not in rec[t]:
            bad(f'{where}: {t} "{o[t]}" is not in facades.json')
        if bool(o[t]) != (o[c] != NONE) or (o[t] and o[c] != rec[c]):
            bad(f'{where}: {t} and {c} do not match')


if [b['code'] for b in R['buildings']] != list(L):
    bad('building codes differ from campus_local.json')
for b in R['buildings']:
    code, listed = b['code'], []
    if [f['face'] for f in b['faces']] != list(F.get(code, {})):
        bad(f'{code}: faces differ from facades.json')
        continue
    for f in b['faces']:
        rec, w0 = F[code][f['face']], f'{code} {f["face"]}'
        seen = rec['status'] == '관측'
        if f['status'] != ('observed' if seen else 'placeholder'):
            bad(f'{w0}: status {f["status"]} but facades.json says {rec["status"]}')
        if any(f[k] != rec[k] for k in ('floors_visible', 'floors_visible_conf', 'floors_note', 'note', 'source', 'source_note')):
            bad(f'{w0}: face values differ from facades.json')
        seen_n, ph_n = seen_n + seen, ph_n + (not seen)
        if not seen and (f['zones'] or f['floors_visible'] != -1 or f['note'] or f['floors_note'] or f['source'] or f['face_conf'] != NONE or any(w['status'] != 'placeholder' for w in f['walls'])):
            bad(f'{w0}: placeholder face carries values')
        used, notes = set(), rec['note'] + '\n' + rec['floors_note'] + '\n' + rec['bays_note'] + '\n' + rec['window_type']
        for z in f['zones']:
            w1 = f'{w0} zone {z["zone_id"]}'
            if set(z) != ZONE_KEYS:
                bad(f'{w1}: unexpected or missing fields {set(z) ^ ZONE_KEYS}')
                continue
            texts(z, rec, w1)
            if z['label'] and z['label'] not in notes:
                bad(f'{w1}: label is not in facades.json')
            if z['bays'] not in (-1, rec['bays']) or (z['bays'] > 0) != (z['bays_conf'] != NONE) or (z['bays_note'] and z['bays_note'] != rec['bays_note']):
                bad(f'{w1}: bays differ from facades.json')
            if (z['map_conf'] == NONE) != (not z['block_ids']) or (z['edges'] and not z['map_basis']) or (z['map_conf'] != NONE and not z['map_conf'].startswith('추정')):
                bad(f'{w1}: map_conf does not fit block_ids/edges')
            for n in z['block_ids']:
                block(n, w1)
            for e in z['edges']:
                edge_ok(e, w1)
                used.add((e['block_id'], e['edge'], z['zone_id']))
                if e['block_id'] not in z['block_ids']:
                    bad(f'{w1}: edge of {e["block_id"]} but the block is not in block_ids')
            for p in z['bands']:
                if set(p) != BAND_KEYS:
                    bad(f'{w1}: unexpected or missing band fields {set(p) ^ BAND_KEYS}')
                    continue
                texts(p, rec, w1 + ' band')
                if p['label'] not in notes:
                    bad(f'{w1}: band label is not in facades.json')
                if (p['floor_from'] > 0) != (p['floors_conf'] != NONE) or (p['floor_from'] > 0) != (p['floor_to'] > 0) or p['floor_from'] > p['floor_to'] or (p['floor_to'] > 0 and p['floor_to'] > rec['floors_visible']):
                    bad(f'{w1}: band floors {p["floor_from"]}-{p["floor_to"]} do not fit floors_visible {rec["floors_visible"]}')
        for w in f['walls']:
            w2 = f'{w0} wall {w["block_id"]}/{w["edge"]}'
            if set(w) != WALL_KEYS:
                bad(f'{w2}: unexpected or missing fields {set(w) ^ WALL_KEYS}')
                continue
            edge_ok(w, w2)
            listed.append((w['block_id'], w['edge']))
            z = {i for n, e, i in used if (n, e) == (w['block_id'], w['edge'])}
            if set(w['zone_ids']) != z or (w['status'] == 'observed') != bool(z):
                bad(f'{w2}: status/zone_ids do not match the zones')
        if {(n, e) for n, e, _ in used} - {(w['block_id'], w['edge']) for w in f['walls']}:
            bad(f'{w0}: zone edge is not in the walls of this face')
        rows.append((code, f['face'], f['status'], len(f['zones']), sum(bool(z['edges']) for z in f['zones']), sum(w['status'] == 'observed' for w in f['walls']), len(f['walls'])))
    want = []
    for k in L[code].get('blocks', []):
        if k['mass_status'] == 'include' and not k['supported_by']:
            want += [(k['block_id'], -1)] if k['shape'] == 'cylinder' else [(k['block_id'], i) for i in range(len(k['footprint']))]
    if sorted(listed) != sorted(want):
        bad(f'{code}: walls missing {sorted(set(want) - set(listed))[:4]}, extra or repeated {len(listed) - len(set(listed))}')
    for r in b['rooftops']:
        block(r['block_id'], f'{code} rooftops')
        if r['status'] != 'placeholder' or set(r) != {'block_id', 'status'}:
            bad(f'{code}: rooftop {r["block_id"]} must be a bare placeholder')
m = R['meta']
if (m['faces_observed'], m['faces_placeholder']) != (seen_n, ph_n) or (m['walls_observed'], m['walls_placeholder']) != (sum(r[5] for r in rows), sum(r[6] - r[5] for r in rows)):
    bad('meta counts are wrong')
print('| 건물 | 면 | 상태 | 구간 수 | 벽이 정해진 구간 | 관측이 연결된 벽 | 면의 벽 수 |\n|---|---|---|---|---|---|---|')
for r in rows:
    print('| ' + ' | '.join(map(str, r)) + ' |')
print(f'\nfaces: {seen_n} observed, {ph_n} placeholder. walls: {sum(r[5] for r in rows)} observed, {sum(r[6] - r[5] for r in rows)} placeholder')
print('FAIL' if fails else 'PASS', len(fails))
for x in fails:
    print(' -', x)
sys.exit(1 if fails else 0)
