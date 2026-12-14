"""Coarse far-terrain data (radius ~15 km) for the distant mountain ring, from the public SRTM GL1 DEM.

usage: python -I -X utf8 terrain_far.py <campus_local.json> <cache_dir> <out_dir> [peaks_osm.json]

Samples OpenTopoData's public API (dataset srtm30m = NASA SRTM GL1 v3, public domain; no account needed):
  - a square grid, 300 m step, x/z -15000..15000 m around the project origin
  - 72 rays (every 5 degrees), 100 m step, 1..15 km, to find the visible ridge (horizon) per bearing
  - each named peak (OSM natural=peak, from an Overpass export) and 8 points around it (45 m), to compare heights
Responses are cached per request in <cache_dir> so re-runs do not call the API again.
"""
import sys, os, json, math, time, hashlib, urllib.request

src, cache, out_dir = sys.argv[1:4]
peaks_file = sys.argv[4] if len(sys.argv) > 4 else ''
d = json.load(open(src, encoding='utf-8'))
lat0, lon0 = d['meta']['origin']['lat'], d['meta']['origin']['lon']
KX, KZ = d['meta']['KX_m_per_deg_lon'], d['meta']['KZ_m_per_deg_lat']
DATUM = d['meta']['elevation_datum_m']
DATASET = 'srtm30m'
STEP, R = 300, 15000
AZ_STEP, RAY_STEP, RAY_D0 = 5, 100, 1000
EYE_ELEV = 52.0 + 1.6          # 대운동장 지면 52.0 m (terrain.md) + 눈높이 1.6 m
EARTH_R, REFRACTION_K = 6371000.0, 0.13
os.makedirs(cache, exist_ok=True)


def ll(x, z):
    return lat0 + z / KZ, lon0 + x / KX


def query(pts):
    res = []
    for i in range(0, len(pts), 100):
        locs = '|'.join(f'{la:.6f},{lo:.6f}' for la, lo in pts[i:i + 100])
        fn = os.path.join(cache, DATASET + '_' + hashlib.sha1(locs.encode()).hexdigest()[:16] + '.json')
        if os.path.exists(fn):
            r = json.load(open(fn))
        else:
            req = urllib.request.Request(f'https://api.opentopodata.org/v1/{DATASET}?interpolation=bilinear&locations={locs}',
                                         headers={'User-Agent': 'Mozilla/5.0 (compatible; campus-reference-research)'})
            for attempt in range(6):
                try:
                    r = json.load(urllib.request.urlopen(req, timeout=60))
                    if r.get('status') == 'OK':
                        break
                except Exception as e:
                    print('retry', attempt, e, flush=True)
                time.sleep(3 * (attempt + 1))
            else:
                raise SystemExit('OpenTopoData failed')
            json.dump(r, open(fn, 'w'))
            time.sleep(1.1)
        res += [x['elevation'] for x in r['results']]
        print(f'{i + 100}/{len(pts)}', flush=True)
    return res


# grid
XS = list(range(-R, R + 1, STEP))
grid = query([ll(x, z) for z in XS for x in XS])
rows = [[None if v is None else round(v) for v in grid[j * len(XS):(j + 1) * len(XS)]] for j in range(len(XS))]

# rays
AZS = list(range(0, 360, AZ_STEP))
DS = list(range(RAY_D0, R + 1, RAY_STEP))
ray_pts = [ll(dd * math.sin(math.radians(a)), dd * math.cos(math.radians(a))) for a in AZS for dd in DS]
ray = query(ray_pts)
rays = []
for k, a in enumerate(AZS):
    prof = ray[k * len(DS):(k + 1) * len(DS)]
    best, best_flat, top = None, None, None
    for dd, h in zip(DS, prof):
        if h is None:
            continue
        drop = dd * dd / (2 * EARTH_R) * (1 - REFRACTION_K)
        ang = math.degrees(math.atan2(h - drop - EYE_ELEV, dd))
        ang_flat = math.degrees(math.atan2(h - EYE_ELEV, dd))
        if best is None or ang > best[2]:
            best = (dd, h, ang)
        if best_flat is None or ang_flat > best_flat[2]:
            best_flat = (dd, h, ang_flat)
        if top is None or h > top[1]:
            top = (dd, h)
    rays.append(dict(azimuth_deg=a,
                     horizon=dict(distance_m=best[0], elev_m=round(best[1]), angle_deg=round(best[2], 2)),
                     horizon_flat=dict(distance_m=best_flat[0], elev_m=round(best_flat[1]), angle_deg=round(best_flat[2], 2)),
                     max_on_ray=dict(distance_m=top[0], elev_m=round(top[1])),
                     profile_elev_m=[None if h is None else round(h) for h in prof]))

# peaks
peaks = []
if peaks_file:
    els = [e for e in json.load(open(peaks_file, encoding='utf-8'))['elements'] if e['tags'].get('name')]
    OFF = [(0, 0)] + [(45 * math.cos(math.radians(t)), 45 * math.sin(math.radians(t))) for t in range(0, 360, 45)]
    pts = []
    for e in els:
        x, z = (e['lon'] - lon0) * KX, (e['lat'] - lat0) * KZ
        pts += [ll(x + dx, z + dz) for dx, dz in OFF]
    hs = query(pts)
    for n, e in enumerate(els):
        x, z = (e['lon'] - lon0) * KX, (e['lat'] - lat0) * KZ
        dd = math.hypot(x, z)
        if dd > R * 1.05:
            continue
        h = [v for v in hs[n * len(OFF):(n + 1) * len(OFF)] if v is not None]
        ele = e['tags'].get('ele', '')
        try:
            ele_v = float(ele.replace(',', '.').split()[0].replace('m', ''))
        except (ValueError, IndexError):
            ele_v = None
        peaks.append(dict(name=e['tags']['name'], osm_id=f"node/{e['id']}", lat=e['lat'], lon=e['lon'], x=round(x), z=round(z),
                          distance_m=round(dd), azimuth_deg=round(math.degrees(math.atan2(x, z)) % 360, 1),
                          osm_ele_m=ele_v, srtm_at_node_m=round(h[0]) if h else None, srtm_max_45m_m=round(max(h)) if h else None,
                          diff_m=None if ele_v is None or not h else round(max(h) - ele_v)))
    peaks.sort(key=lambda p: -(p['osm_ele_m'] or p['srtm_max_45m_m'] or 0))

out = dict(
    meta=dict(
        purpose='원경(반경 약 2~15 km) 산 능선 배경용 거친 지형. 캠퍼스 안·근경 지형에는 쓰지 않음(그쪽은 vw_grid 기반 자료와 terrain.md 1~3절)',
        source=f'OpenTopoData public API (https://www.opentopodata.org), dataset {DATASET} = NASA SRTM GL1 v3 (1 arc-second, 약 30 m)',
        license='SRTM GL1: 미국 정부 자료, 퍼블릭 도메인(재배포 가능). OpenTopoData 공개 API는 계정·약관 동의 없이 호출(하루 1000회, 1초 1회 제한)',
        peaks_source='OpenStreetMap natural=peak 노드(Overpass API로 추출), (c) OpenStreetMap contributors, ODbL 1.0' if peaks_file else '',
        retrieved='2026-12-14', interpolation='bilinear (API 쪽)', vertical_datum='EGM96 지오이드 높이(해발과 약 같음)',
        warning='SRTM은 표면 모델이라 숲·건물 높이가 일부 들어가 있고, 오차는 수 m~10 m. 격자는 300 m 간격의 점 표본이라 좁은 봉우리 꼭대기를 놓쳐 낮게 나올 수 있음(봉우리 표 참조)',
        origin=d['meta']['origin'], projection='프로젝트 로컬 평면(x 동, z 북, m). lat = lat0 + z / KZ, lon = lon0 + x / KX. 15 km에서 평면 근사 오차는 수 m 수준',
        KX_m_per_deg_lon=KX, KZ_m_per_deg_lat=KZ, elevation_datum_m=DATUM, note_y='Y = elev_m - elevation_datum_m',
        curvature_note=f'격자·단면 값은 지구 곡률을 빼지 않은 해발 높이. horizon은 곡률(R {EARTH_R:.0f} m)과 대기 굴절(k {REFRACTION_K})을 빼서 고른 능선, horizon_flat은 빼지 않은 값. '
                       '15 km에서 곡률 강하는 약 15 m. 평면 Unity 장면에 그대로 놓으면 horizon_flat과 같은 모양이 됨',
        eye=dict(elev_m=EYE_ELEV, note='대운동장 지면 52.0 m + 눈높이 1.6 m, 프로젝트 원점 위치')),
    grid=dict(x0=-R, z0=-R, step_m=STEP, nx=len(XS), nz=len(XS), layout='elev_m[j][i]: j = z 오름차순(남 -> 북), i = x 오름차순(서 -> 동). 정수 m. null = 자료 없음',
              elev_m=rows),
    rays=dict(azimuth_step_deg=AZ_STEP, distance_step_m=RAY_STEP, distance_from_m=RAY_D0, distance_to_m=R,
              azimuth_note='방위는 진북 기준 시계방향(0 = 북, 90 = 동). 프로젝트 +Z = 북', items=rays),
    peaks=peaks)
json.dump(out, open(f'{out_dir}/terrain_far.json', 'w', encoding='utf-8'), ensure_ascii=False)
print('grid min/max', min(v for v in grid if v is not None), max(v for v in grid if v is not None))
for p in peaks[:30]:
    print(p['name'], p['osm_ele_m'], p['srtm_max_45m_m'], p['diff_m'], p['distance_m'], p['azimuth_deg'])
