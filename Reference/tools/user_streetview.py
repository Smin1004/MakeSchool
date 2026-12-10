"""User-provided Naver street-view captures (2026-12-10), kept OUTSIDE the repo (MakeSchool_ref/streetview_user_2026-12-10/1~4.webp).

usage (repo root): python -I -X utf8 Reference/tools/user_streetview.py <vw_grid.json, kept outside the repo> Reference
Adds or updates views SV1~SV4 in compare_views.json (other views untouched). Camera position and heading were read from each
capture's mini-map, compass and the buildings and signs in it. The images are not copied anywhere.
Other modules import SRC / VIEWS from here.
"""
import json
import os
import sys

SRC = {1: '사용자 제공 거리뷰 1(2026-02 촬영)', 2: '사용자 제공 거리뷰 2(2026-02 촬영)',
       3: '사용자 제공 거리뷰 3(2026-03 촬영)', 4: '사용자 제공 거리뷰 4(2026-06 촬영)'}
FILE = 'MakeSchool_ref/streetview_user_2026-12-10/{n}.webp (저장소 밖, 사용자 제공. 복사·커밋하지 않음)'
POS = '추정 (캡처의 미니맵 핀 위치 + 보이는 건물·도로로 판정, ±5 m)'
HEAD = '추정 (캡처 오른쪽 나침반의 빨간 바늘 = 북쪽, ±10도)'
PITCH = '추정 (지평선이 화면 세로 가운데 근처)'

# n: (x, z, heading, eye_height, captured, codes, note)
VIEWS = {
    1: (1.5, 74.0, 158, 2.4, '2026-02', ['B01_Heunghak'],
        '정문 남쪽 도로. 왼쪽 흥학관 W면(차콜 격자 유리 + 타공 패널 벽, 지하주차장 OUT/IN 입구), 앞쪽 차단기와 남쪽으로 오르는 차로, 차로 왼쪽 흰 난간벽 보행 계단. 미니맵 핀: 캠퍼스 북쪽 끝, 서일대학교 표시 바로 위'),
    2: (2.0, 84.0, 95, 2.4, '2026-02', ['B02_Hocheon', 'B01_Heunghak'],
        '정문 횡단보도 위. 왼쪽 호천관 SW 모서리, 오른쪽 흥학관(차콜 격자), 가운데 대계단(흰 난간벽)과 그 위 유리 연결 브리지, 계단 아래 기념석, 오른쪽 흰 저층 매스("知行結合 初志一貫" 글자)와 유리 출입구. 왼쪽 뒤 차량 게이트'),
    3: (-65.0, -74.8, 25, 2.0, '2026-03', ['B06_Nuri', 'B05_Jideok'],
        '용마산로86길 끝에서 누리관 필로티 통로(OSM 보도 way/1416050568)로 들어가는 자리. 위 왼쪽은 누리관 필로티(짙은 회색 석재 천장, 둥근 기둥), 오른쪽은 석재 + 파란 틀 유리 벽과 북동쪽으로 오르는 계단, 뒤 가운데는 지덕관 서쪽 면. 도보 촬영으로 보여 눈높이를 낮게 둠'),
    4: (-87.0, -67.6, 100, 2.4, '2026-06', ['B06_Nuri', 'B08_Baeyang', 'B05_Jideok'],
        '용마산로86길에서 동쪽(캠퍼스 후문 쪽)을 봄. 왼쪽 누리관 서남쪽 유리 매스와 흰 둥근 기둥, 가운데 "누리관" 글자가 있는 짙은 회색 탑과 다이아몬드 무늬 석판 옆 계단, 오른쪽 "배양관" 글자의 석재 건물, 길 끝 현수막 달린 문틀, 왼쪽 길가 볼라드형 금속 난간. 오른쪽 앞은 캠퍼스 밖 건물'),
}


def main():
    grid, out = sys.argv[1], sys.argv[2]
    sys.path.insert(0, os.path.dirname(__file__))
    d = json.load(open(os.path.join(out, 'campus_local.json'), encoding='utf-8'))
    g = json.load(open(grid))
    G, D = g['G'], d['meta']['elevation_datum_m']
    st = G['st']
    nx = int((G['x1'] - G['x0']) // st) + 1
    T = [int(v) / 10 for v in g['dtm'].split(',')]

    def ground(x, z):
        i, j = (x - G['x0']) / st, (z - G['z0']) / st
        a, b = int(i), int(j)
        u, v = i - a, j - b
        k = b * nx + a
        return round((T[k] * (1 - u) + T[k + 1] * u) * (1 - v) + (T[k + nx] * (1 - u) + T[k + nx + 1] * u) * v - D, 1)

    path = os.path.join(out, 'compare_views.json')
    cv = json.load(open(path, encoding='utf-8'))
    views = [v for v in cv['views'] if not v['view_id'].startswith('SV')]
    for n, (x, z, h, eye, cap, codes, note) in VIEWS.items():
        gy = ground(x, z)
        views.append(dict(view_id=f'SV{n}', service='네이버 거리뷰(사용자 제공 캡처)', captured=cap, pano_id='', x=x, z=z, position_conf=POS,
                          ground_y=gy, ground_conf='관측 (VWorld 지형)', eye_height_m=eye,
                          eye_height_conf='추정 (도보 촬영 장비로 보임)' if eye < 2.4 else '추정 (촬영 차량 카메라 높이 미확인)', eye_y=round(gy + eye, 1),
                          heading_deg=h, heading_conf=HEAD, pitch_up_deg=0, pitch_conf=PITCH, codes=codes,
                          source=SRC[n], source_file=FILE.format(n=n),
                          fov_note='캡처 화면 가로 시야 미확보(약 100~120도로 보임). 사진은 저장소에 없으므로 비교는 사용자 쪽 파일로 함',
                          note=note))
    cv['views'] = views
    cv['meta']['updated'] = '2026-12-10'
    with open(path, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(cv, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print(len(views), 'views')


if __name__ == '__main__':
    main()
