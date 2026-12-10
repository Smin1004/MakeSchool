"""Sample public 30 m DEMs (OpenTopoData public API) on a local grid and at key points.

usage: python -I -X utf8 dem.py <campus_local.json> <out_dir>
"""
import sys, json, time, urllib.request

src, out_dir = sys.argv[1:3]
d = json.load(open(src, encoding='utf-8'))
lat0, lon0 = d['meta']['origin']['lat'], d['meta']['origin']['lon']
KX, KZ = d['meta']['KX_m_per_deg_lon'], d['meta']['KZ_m_per_deg_lat']
STEP = 10
XS = list(range(-150, 201, STEP))
ZS = list(range(-170, 151, STEP))


def ll(x, z):
    return lat0 + z / KZ, lon0 + x / KX


def query(dataset, pts):
    res = []
    for i in range(0, len(pts), 100):
        chunk = pts[i:i + 100]
        locs = '|'.join(f'{la:.7f},{lo:.7f}' for la, lo in chunk)
        req = urllib.request.Request(f'https://api.opentopodata.org/v1/{dataset}?interpolation=bilinear&locations={locs}',
                                     headers={'User-Agent': 'Mozilla/5.0 (compatible; campus-reference-research)'})
        for attempt in range(5):
            try:
                r = json.load(urllib.request.urlopen(req, timeout=60))
                break
            except Exception as e:
                print('retry', e)
                time.sleep(3)
        res += [x['elevation'] for x in r['results']]
        time.sleep(1.2)
    return res


grid_pts = [ll(x, z) for z in ZS for x in XS]
keypts = {b['code']: [b['centroid']['x'], b['centroid']['z']] for b in d['buildings']}
for p in d['points']:
    if p['kind'] == 'official_marker':
        keypts['marker:' + p['name']] = [p['x'], p['z']]
for a in d['areas']:
    if a['name'] == '대운동장':
        keypts['pitch_center'] = [a['centroid']['x'], a['centroid']['z']]
names = list(keypts)
kp_ll = [ll(*keypts[n]) for n in names]
out = dict(meta=dict(
    source='OpenTopoData public API (https://www.opentopodata.org), datasets srtm30m (NASA SRTM GL1 v3, public domain) and aster30m (NASA/METI ASTER GDEM v3)',
    retrieved='2026-12-02', interpolation='bilinear', vertical_datum='EGM96 geoid (orthometric, ~= MSL)',
    warning='30 m resolution surface model: includes building/tree heights partially, vertical error several metres. Use only for overall slope until a 5 m NGII DEM is obtained.',
    grid=dict(x_values=XS, z_values=ZS, step_m=STEP, layout='rows ordered by z ascending, each row x ascending'),
    origin=d['meta']['origin'], elevation_datum_m=d['meta']['elevation_datum_m'],
    note_y='Y = elev_m - elevation_datum_m'))
for ds in ('srtm30m', 'aster30m'):
    g = query(ds, grid_pts)
    out[ds] = dict(grid=[g[i * len(XS):(i + 1) * len(XS)] for i in range(len(ZS))])
    k = query(ds, kp_ll)
    out[ds]['points'] = {n: dict(x=keypts[n][0], z=keypts[n][1], elev_m=e, y=round(e - d['meta']['elevation_datum_m'], 1)) for n, e in zip(names, k)}
    print(ds, 'min', min(g), 'max', max(g))
    for n, e in zip(names, k):
        print(' ', n, keypts[n], e)
json.dump(out, open(f'{out_dir}/terrain_dem30m.json', 'w', encoding='utf-8'), ensure_ascii=False)
