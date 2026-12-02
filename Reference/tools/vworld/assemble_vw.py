"""Assemble Reference/vworld_measurements.json from scratch analysis outputs.
usage: assemble_vw.py grid_stats_outlines.json grid_stats.json vw_apt.json vw_full.json out.json
"""
import json, sys
outl = json.load(open(sys.argv[1], encoding='utf-8'))
gs = json.load(open(sys.argv[2], encoding='utf-8'))
apt = json.load(open(sys.argv[3]))
full = json.load(open(sys.argv[4]))
bid = {b['id']: b for b in gs['blocks']}


def blocks(code):
    return [dict(roof_m=bid[i]['roof']['p50'], roof_max_m=bid[i]['roof']['max'], area_m2=bid[i]['area'],
                 center=dict(x=bid[i]['cx'], z=bid[i]['cz']), dtm_under_p50_m=bid[i]['dtm_under']['p50'])
            for i in outl[code]['blocks']]


B = {
    'B01_Heunghak': dict(roof_main_m=66.3, roof_top_m=67.9, ground_floor_elev_m=48.5, ground_floor_range=[47.6, 49.0], floor_height_m=4.1,
                         lowest_exposed_floor='B2', lowest_exposed_elev_m=40.3,
                         basis='서측(정문) B2 바닥 = 도로 40.3 m (VWorld DEM). 서측 노출 높이 66.3-40.3 = 26.0 m = 6개 층(B2~4F) + 파라펫 -> 층고 4.1. 1F = 40.3 + 2x4.1 = 48.5 (동측 출입구 지면 47.6과 일치). 2F ≈ 52.6 = 운동장 52.0과 연결.'),
    'B02_Hocheon': dict(roof_main_m=80.3, roof_top_m=84.7, ground_floor_elev_m=40.0, ground_floor_range=[39.5, 40.5], floor_height_m=3.6,
                        lowest_exposed_floor='1F', lowest_exposed_elev_m=40.0,
                        basis='1F = 북측 출입구(OSM node 13013239351) 지면 40.0 m. 주 지붕 80.3 -> 40.3 m (서울시 높이 40 m 이내 조건과 일치). (40.3-1.2)/11 = 3.55. 84.7 m = 옥탑(약 280 m2). 동측 72.7 m 저층부.'),
    'B03_Sejong': dict(roof_main_m=81.6, roof_top_m=85.0, ground_floor_elev_m=51.5, ground_floor_range=[51.4, 51.6], floor_height_m=3.2,
                       lowest_exposed_floor='1F', lowest_exposed_elev_m=51.4,
                       basis='1F = 서측 출입구 지면 51.4 m(운동장 단). (81.6-51.5-1.2)/9 = 3.2. 남·북 끝 85.0 m = 계단실 옥탑.'),
    'B04_Seoil': dict(roof_main_m=73.9, roof_top_m=77.4, ground_floor_elev_m=54.0, ground_floor_range=[52.7, 55.5], floor_height_m=3.1,
                      lowest_exposed_floor='1F', lowest_exposed_elev_m=54.0,
                      basis='건물 하부 DTM 54.0-55.8, 북측 지면 54.0. (73.9-54.0-1.2)/6 = 3.1. 남측 77.0 m 부분(약 100 m2) = 옥탑/박공.'),
    'B05_Jideok': dict(roof_main_m=76.9, roof_top_m=82.2, ground_floor_elev_m=54.0, ground_floor_range=[52.5, 55.0], floor_height_m=3.1,
                       lowest_exposed_floor='B1', lowest_exposed_elev_m=50.8,
                       basis='북측 출입구 지면 50.8-51.5 = B1 노출, 1F ≈ 54.0 (공식 마커 지면 54.4, 남측 출입구 54.7). (76.9-54.0-1.2)/7 = 3.1. 남서 날개 72.1 m, 옥탑 80.3-82.2 m.'),
    'B06_Nuri': dict(roof_main_m=73.8, roof_top_m=79.3, ground_floor_elev_m=49.5, ground_floor_range=[48.0, 51.0], floor_height_m=3.3,
                     lowest_exposed_floor='B1(추정)', lowest_exposed_elev_m=48.1,
                     basis='U01(way 1079180604)을 통합(브레인 결정 2026-12-02). 7층 주동 지붕 73.7-73.8 m (OSM U01 영역 + 누리관 외곽선 안 일부). 1F ≈ 49.5 (공식 마커 지면 49.7). (73.8-49.5-1.2)/7 = 3.3. 저층 날개 62.5 m(약 330 m2, 3-4층), 코어 옥탑 78.8-79.3 m.'),
    'B07_Library': dict(roof_main_m=101.4, roof_top_m=113.7, ground_floor_elev_m=59.0, ground_floor_range=[56.4, 60.6], floor_height_m=3.4,
                        lowest_exposed_floor='1F', lowest_exposed_elev_m=56.4,
                        basis='하부 DTM 57.8-62.7, 북측 지면 56.4, 공식 마커 지면 60.3 -> 1F ≈ 59.0. (101.4-59.0-1.2)/12 = 3.4. 113.7 m = 원통형 계단 타워 상단(약 47 m2), 104.3 m = 옥탑.'),
    'B08_Baeyang': dict(roof_main_m=82.4, roof_top_m=95.1, ground_floor_elev_m=59.3, ground_floor_range=[59.0, 59.6], floor_height_m=3.6,
                        lowest_exposed_floor='B3', lowest_exposed_elev_m=50.2,
                        basis='1F = 북측 출입구 지면 59.3. 좌우 날개 지붕 82.4 m = 6개 층 -> (82.4-59.3-1.2)/6 = 3.65. 중앙 파빌리온 89.7-95.1 m = 7층(가람실) + 박공. 7층 하늘공원 = 6층 날개 지붕 위 옥상정원으로 해석. 북서 날개 지붕 74.6 m, 86길 쪽 지면 50.2 = B3 노출(B3~B1 각 약 3.0 m).'),
    'B09_Club': dict(roof_main_m=57.0, roof_top_m=57.2, ground_floor_elev_m=48.0, ground_floor_range=[47.5, 48.5], floor_height_m=4.0,
                     lowest_exposed_floor='B2', lowest_exposed_elev_m=40.3,
                     basis='지붕 57.0 m 평탄. 2F = 운동장 52.0과 연결(대학저널 2021: 2층 주 출입구, 잔디마당 연결, 학생식당). 1F ≈ 48.0 (공식 마커 지면 47.9). B2 = 서측 도로 40.3.'),
    'B10_MainGate': dict(roof_main_m=None, roof_top_m=None, ground_floor_elev_m=39.9, ground_floor_range=[39.5, 40.3], floor_height_m=0,
                         lowest_exposed_floor='-', lowest_exposed_elev_m=39.9,
                         basis='공식 마커 지점 DEM 39.9 m. 반경 10 m 안에 높이 3 m 이상 구조물 없음 -> 독립 경비동 없음(차단기만). 로드뷰 2026-07과 일치.'),
    'B11_Kindergarten': dict(roof_main_m=53.7, roof_top_m=54.7, ground_floor_elev_m=39.5, ground_floor_range=[38.7, 40.0], floor_height_m=3.3,
                             lowest_exposed_floor='1F', lowest_exposed_elev_m=39.2,
                             basis='정문 남측 블록(브레인 결정으로 B11 승격). 지붕 53.7 m, 지면 39.2-39.9 m -> 약 14.2 m. 층수 미확보: 4층으로 가정하면 층고 (14.2-1.2)/4 = 3.3 (추정). 카카오맵 서일대학교 부설어린이집(용마산로90길 28-5).'),
}
out = dict(
    source='VWorld 디지털트윈국토 (https://map.vworld.kr/map/dtkmap.do) 3D 타일셋 map4/TG9ENA.json(사진측량 메시) + VWorld 지형. 웹 화면의 Cesium 엔진에서 scene.sampleHeightMostDetailed / sampleTerrain(level 15)으로 높이를 읽음(헤드리스 Edge 자동화, API 키 없음).',
    retrieved='2026-12-02',
    vertical='VWorld 표고 = 해발(정사표고)로 판단: 한강 수면 지점 3.4 m. Y = 해발 - 40.0',
    storage_note='밀집 격자(DSM/DTM) 원자료는 VWorld 약관 제19조 6항(무단 저장 금지) 때문에 리포지토리에 저장하지 않음. 이 파일은 측정에서 추출한 수치와 외곽선만 담음.',
    gis_building_info=dict(
        source='VWorld 2D 지도 > 주제도 "GIS건물통합정보" 레이어, 건물 폴리곤 직접 클릭(수동 11회, 2026-12-02, 로그인·키 없음). 레이어 갱신일 2026-08-27, 데이터기준일자 2026-11-06',
        fields_shown='사용승인일자, 연면적, 높이, 건축물면적, 건폐율, 용적율 (지상/지하 층수는 팝업에 없음)',
        caution='캠퍼스 대부분이 같은 필지(면목동 49-3)에 있어 건축물대장 속성이 다른 동과 섞인 것으로 보임. 1999-12-31은 전산 이관 기본값일 가능성. VWorld 3D 관측과 맞는 값만 확정으로 채택.',
        buildings={
            'B02_Hocheon': dict(use_approval='2017-02-15', gross_floor_area_m2=15638.03, height_m=39.97, building_area_m2=1376.58, consistent=True, conf='확정: GIS건물통합정보 (VWorld 관측 40.3 m, 2017 신축 보도와 일치)'),
            'B03_Sejong': dict(use_approval='1999-12-31', gross_floor_area_m2=4594.95, height_m=34.6, building_area_m2=423.11, consistent=True, conf='확정(높이·면적): GIS건물통합정보 (VWorld 최고점 33.5 m와 일치, 옥탑 포함 높이로 판단). 사용승인일은 기본값 가능성'),
            'B05_Jideok': dict(use_approval='1999-12-31', gross_floor_area_m2=4256.05, height_m=27.0, building_area_m2=505.68, consistent=True, conf='참고: VWorld B1 노출 기준 높이 26.1 / 최고점 28.2와 대체로 일치'),
            'B06_Nuri': dict(use_approval='2008-02-18', gross_floor_area_m2=5662.25, height_m=28.81, building_area_m2=997.61, consistent=True, conf='참고: VWorld 코어 최고점 29.8과 대체로 일치. 건축면적 998 m2는 누리관+U01 통합(838 m2)과 같은 규모 -> 통합 결정과 부합'),
            'B08_Baeyang': dict(use_approval='2008-02-18', gross_floor_area_m2=18818.95, height_m=29.31, building_area_m2=2714.94, consistent=True, conf='참고: VWorld 중앙 30.4(1F 기준) / B3 기준 32.2 사이'),
            'B07_Library': dict(use_approval='2008-02-18', gross_floor_area_m2=0.0, height_m=0.0, building_area_m2=0.0, consistent=False, conf='미기재(0). 사용승인일은 누리관·배양관과 같아 연결 오류 가능성'),
            'B04_Seoil': dict(use_approval='1999-12-31', gross_floor_area_m2=6267.75, height_m=37.8, building_area_m2=503.97, consistent=False, conf='불일치: VWorld 19.9 m(최고점 23.4), 6층 건물에 37.8 m는 불가능 -> 다른 동 속성으로 판단, 미채택'),
            'B01_Heunghak': dict(use_approval='1999-12-31', gross_floor_area_m2=3954.17, height_m=19.8, building_area_m2=911.43, consistent=False, conf='불일치: 신축 흥학관(2021, 연면적 12,402 m2)과 다름 -> 철거된 옛 건물 속성으로 판단, 미채택'),
            'B11_Kindergarten': dict(use_approval='1999-12-31', gross_floor_area_m2=2007.45, height_m=26.7, building_area_m2=319.51, consistent=False, conf='불일치: VWorld 3D 14.2 m. 26.7 m는 흥학관 서측 노출 높이(26.0)와 비슷해 속성 혼선으로 판단, 미채택(확인 필요)'),
            'B09_Club': dict(use_approval=None, gross_floor_area_m2=None, height_m=None, building_area_m2=None, consistent=False, conf='GIS 폴리곤 없음'),
        }),
    validation=dict(points={'정문(1.6,80.5)': 39.9, '호천관 지붕(40,100)': 80.3, '호천관 북측 지면(30,90)': 41.6, '운동장(24.1,8.6)': 52.2, '도서관 지붕(1.8,-96.3)': 101.4},
                    note='브라우저 화면 측정값과 헤드리스 측정값이 일치. 헤드리스 실행 중 일부 회차에서 전 지점이 57-59 m 평면으로 나오는 오류가 있어, 정문 검증점(<45 m)을 통과한 회차만 채택.'),
    method_roof='건물 셀 = DSM-DTM >= 3 m, 1.5 m 격자. 이웃 셀 높이차 < 1.2 m로 연결된 블록마다 지붕고 p50. roof_main = 가장 넓은 블록, roof_top = 최고점(옥탑·계단실 포함). 외곽선은 블록 셀 경계를 Douglas-Peucker 1.6 m로 단순화(격자 1.5 m -> 위치 오차 약 ±1 m).',
    buildings={}, apartment_calibration=[], spot_elevations={}, profiles={},
)
FLOORS = {'B01_Heunghak': 4, 'B02_Hocheon': 11, 'B03_Sejong': 9, 'B04_Seoil': 6, 'B05_Jideok': 7, 'B06_Nuri': 7, 'B07_Library': 12,
          'B08_Baeyang': 7, 'B09_Club': 2, 'B11_Kindergarten': 4}
for code, v in B.items():
    e = dict(v)
    e['conf'] = '관측(VWorld 3D); 층고·1층 레벨은 관측값에서 계산'
    key = code + '@union' if (code + '@union') in outl else code
    if code in outl:
        e['footprint_vworld'] = outl[key]['footprint']
        e['footprint_vworld_area_m2'] = outl[key]['area_m2']
        e['footprint_vworld_method'] = '블록 합집합 + 2셀 closing' if key.endswith('@union') else '단일 블록'
        ids = outl[code]['blocks']
        main = max(ids, key=lambda i: bid[i]['area'])
        mr = bid[main]['roof']['p50']
        fh = v['floor_height_m'] or 3.3
        g0 = v['ground_floor_elev_m']
        bl = []
        for i in sorted(ids, key=lambda i: -bid[i]['area']):
            b = bid[i]
            o = outl.get(f'{code}#{i}')
            roof = b['roof']['p50']
            if i == main:
                role = 'main'
            elif roof > mr and ((roof - mr) < 6 or b['area'] < 60):
                role = 'rooftop'
            else:
                role = 'wing'
            base = min(g0, round(b['dtm_under']['p10'], 1))
            if role == 'rooftop':
                floors = 0
                note = f'주 지붕({mr}) 위 옥탑·계단실, 높이 약 {round(roof - mr, 1)} m'
            else:
                floors = min(FLOORS.get(code, 99), max(1, round((roof - g0 - 1.2) / fh)))
                note = '1층 바닥부터 지붕까지 층수(관측 계산)'
            if code == 'B08_Baeyang' and roof >= 89:
                note += '. 중앙 파빌리온(7층) + 박공'
            bl.append(dict(block_id=f'{code}#{i}', role=role, roof_elev_m=roof, roof_max_elev_m=b['roof']['max'],
                           area_m2=b['area'], center=dict(x=b['cx'], z=b['cz']), base_elev_m=base,
                           floors_from_1f_est=floors, note=note,
                           footprint=o['footprint'] if o else []))
        e['blocks'] = bl
    out['buildings'][code] = e
for k, r in apt['RES'].items():
    osm_id, h, lv = k.split('_')
    h = int(h[1:]); lv = int(lv[1:])
    base = r['ground_p10']
    out['apartment_calibration'].append(dict(osm_way=osm_id, osm_height_m=h, osm_levels=lv, vworld_roof_p50_m=r['roof_p50'],
                                              vworld_roof_p90_m=r['roof_p90'], vworld_ground_p10_m=base,
                                              vworld_height_p50=round(r['roof_p50'] - base, 1), vworld_height_p90=round(r['roof_p90'] - base, 1)))
spots = {'정문 (공식 마커)': (1.6, 80.5, 39.9), '정문 서쪽 도로': (-5, 80, 39.5), '어린이집 앞 도로': (-15, 90, 38.7),
         '흥학관 서측 출입구(B2)': (8.7, 59.0, 40.5), '흥학관 동측 출입구(1F)': (44.7, 62.9, 47.6), '호천관 북측 출입구': (24.6, 105.0, 40.0),
         '세종관 출입구': (58.7, 31.1, 51.4), '대운동장 중심': (24.1, 8.6, 52.2), '운동장 남쪽 끝': (10, -25, 52.1), '남측 광장': (0, -35, 52.7),
         '서일관 북측': (12, -35, 54.0), '지덕관 북측(보도 끝)': (-27.0, -22.5, 51.5), '지덕관 남측(보도 끝)': (-33.2, -79.2, 54.7),
         '도서관 북측': (0, -76, 56.4), '배양관 북측 출입구': (-39.5, -102.5, 59.3), '배양관 북서 도로 끝(86길)': (-62.5, -77.8, 50.2),
         '동아리관 북측': (-11.6, 22.0, 42.2), '동아리관 서측 도로': (-32, 5, 46.8), '누리관 서측 86길': (-88, -45, 47.7)}
out['spot_elevations'] = {k: dict(x=x, z=z, elev_m=e, y=round(e - 40.0, 1)) for k, (x, z, e) in spots.items()}
G = full['grid']
NX = int((G['x1'] - G['x0']) / G['step']) + 1


def un(s, sc):
    o = []
    for t in s.split(','):
        v, n = (t.split('*') + ['1'])[:2]
        o += [None if v == 'n' else int(v) * sc] * int(n)
    return o


DT = un(full['dtm'], 0.1)


def at(x, z):
    return round(DT[round((z - G['z0']) / G['step']) * NX + round((x - G['x0']) / G['step'])], 1)


out['profiles'] = {
    'x=0 (남북)': [[z, at(0, z)] for z in range(-150, 131, 10)],
    'x=-40 (남북)': [[z, at(-40, z)] for z in range(-150, 131, 10)],
    'z=60 (동서, 흥학관)': [[x, at(x, 60)] for x in range(-120, 121, 10)],
    'z=10 (동서, 운동장)': [[x, at(x, 10)] for x in range(-120, 121, 10)],
    'z=-60 (동서, 남측 건물군)': [[x, at(x, -60)] for x in range(-120, 121, 10)],
}
json.dump(out, open(sys.argv[5], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
for a in out['apartment_calibration']:
    print(a)
