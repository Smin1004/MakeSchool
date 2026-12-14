"""Building-name signs (lettering, emblems) on the campus buildings' outer walls.

Usage: python -I -X utf8 Reference/tools/build_signage.py Reference
Writes signage.json and signage.md. Reads campus_local.json for block wall tops (top_y).
Sources were looked at on screen only, nothing saved:
  - the school's official campus-map photos (2026-12-10, small 240-570 px images),
  - user-provided street-view captures 1-4 and aerial photo 7 (files outside the repo),
  - Kakao road view at the main gate (2026-07 panorama, looked at 2026-12-15).
Position on the wall: `edge` = edge index of the block footprint (CCW), `t_center` = 0 at the edge's start
vertex .. 1 at its end. Standing outside and facing the wall, the start vertex is on the viewer's LEFT.
Heights: `top_below_wall_top_m` = from the block's wall top (top_y) down to the top of the lettering,
`letter_height_m` = Korean letter height. center_y = top_y - top_below - letter_height / 2.
"""
import json
import os
import sys

OUT = sys.argv[1] if len(sys.argv) > 1 else 'Reference'
CAMPUS = json.load(open(os.path.join(OUT, 'campus_local.json'), encoding='utf-8'))
TOP = {k['block_id']: k['top_y'] for b in CAMPUS['buildings'] for k in b['blocks']}
NAME = {b['code']: b['name'] for b in CAMPUS['buildings']}

PHOTO = 'https://www.seoil.ac.kr/sites/seoil/atchmnfl/campusMap/'
SEEN = '학교 캠퍼스맵 공식 사진, 화면 확대로만 봄(저장 안 함). 사진 원본이 240~570 px로 작아 글자 모양은 거의 읽히지 않음'
SV = '사용자 제공 네이버 거리뷰 캡처(저장소 밖 파일, 복사·커밋하지 않음)'
RV = '카카오 로드뷰 정문 파노라마 panoid 1212509947(2026-07 촬영), 2026-12-15 화면 확대로만 봄(저장 안 함)'
FACE_RULE = 'facades.json에서 같은 사진에 붙인 면 판단(추정)을 따름. 사진 왼쪽/오른쪽을 동서남북으로 바꾼 것'
NAME_RULE = '추정 (글자 수가 건물 이름 글자 수와 같고 자리가 건물 이름 간판 자리라 건물 이름으로 봄. 글자 모양은 판독 못 함)'
EN_NONE = '영문 줄 보이지 않음(관측, 작은 사진이라 작은 영문은 놓쳤을 수 있음)'


def sign(code, face, block, edge, t, where, top_below, letter_h, width, text_ko, text_ko_conf, text_en, text_en_conf,
         color, material, sources, conf, face_conf=None, size_conf=None, pos_conf=None, note='', chars=None, emblem=None):
    top = TOP.get(block)
    cy = round(top - top_below - letter_h / 2, 1) if top is not None and top_below is not None and letter_h else None
    return dict(
        code=code, building=NAME.get(code, ''), kind='name', face=face, face_conf=face_conf or '추정 (' + FACE_RULE + ')',
        block_id=block, block_top_y=top, edge=edge, t_center=t,
        position_conf=pos_conf or '추정 (사진 비율로 본 값, 원근 보정 없음. 가로 ±0.15, 세로 ±0.5 m)',
        position=where,
        top_below_wall_top_m=top_below, letter_height_m=letter_h, width_m=width, center_y=cy,
        size_conf=size_conf or '추정 (층 높이·창 띠와 비교한 눈대중, ±40%)',
        height_conf='추정 (사진 비율로 본 값, 원근 보정 없음)',
        text_ko=text_ko, text_ko_conf=text_ko_conf, text_en=text_en, text_en_conf=text_en_conf,
        text=text_ko, char_count=chars if chars is not None else len(text_ko.replace(' ', '')),
        text_conf=text_ko_conf,
        emblem=emblem or '',
        color=color, material=material, color_conf='관측 (정성, 색상값 아님)', material_conf='미확인 (화면 인상)',
        sources=sources, source='; '.join(s['what'] for s in sources),
        source_url=next((s.get('url', '') for s in sources if s.get('url')), ''), source_note=sources[0]['note'],
        conf=conf, note=note)


def ph(file):
    return dict(what='photo', url=PHOTO + file, note=SEEN)


def sv(n):
    return dict(what=f'sv{n}', url='', note=f'{SV}: {n}번')


RVS = dict(what='roadview', url='', note=RV)

SIGNS = [
    sign('B01_Heunghak', 'W', 'B01_Heunghak#214', 0, 0.35,
         '위쪽 돌출 박스의 맨 윗단 띠. 면 북쪽(왼쪽) 끝 NW 모서리 바로 옆에 원형 엠블럼, 그 오른쪽(남쪽)으로 한글 한 줄, 그 아래 영문 한 줄',
         0.5, 1.2, 7.5, '서일대학교', '관측 (로드뷰 확대에서 "서일대학교"로 읽힘. 건물 이름이 아니라 학교 이름)',
         'SEOIL UNIVERSITY', '관측 (한글 아래 작은 영문 한 줄. 글자 모양은 흐리지만 길이·자리로 학교 영문명으로 봄)',
         '짙은 남색(거의 검정) 글자, 회색 금속 프레임 띠 위. 엠블럼은 흰 원판 + 남색 테두리·문양', '입체 글자(띠 앞으로 떨어져 붙은 것으로 보임)',
         [RVS, ph('temp_1700551770502100.png'), dict(what='aerial7', url='', note='사용자 제공 항공 사진 7(저장소 밖): 같은 자리에 흰 원형 엠블럼')],
         '중간', face_conf='관측 (로드뷰: 정문에서 남동쪽을 볼 때 NW 모서리 오른쪽 면 = W면. 공식 사진 판단과 같음)',
         pos_conf='관측 (로드뷰, 가로 ±0.1, 세로 ±0.5 m)',
         emblem='흰 원형 엠블럼 지름 약 2.5 m(추정), 글자 왼쪽(t 약 0.08)',
         note='건물 이름("흥학관") 글자는 정문 쪽 W면에서 보이지 않음. 이 간판은 학교 이름'),
    sign('B02_Hocheon', 'S', 'B02_Hocheon#286', 0, 0.15,
         '타워 맨 위 띠(최상층 창 위). 면 서쪽(왼쪽) 끝, SW 모서리 가까이',
         1.0, 1.5, 5.0, '호천관', '관측 (로드뷰 확대에서 세 글자, 흐리지만 "호천관" 모양. 공식 사진도 3글자)', '', EN_NONE,
         '밝은 금색·베이지 글자, 회색 금속 띠 위', '입체 글자로 보임', [RVS, ph('temp_1705206164519100.jpg')], '중간',
         face_conf='관측 (로드뷰: 정문에서 북동쪽 위를 볼 때 SW 모서리 오른쪽 면 = S면(변 0, 방위 202도))',
         pos_conf='관측 (로드뷰: 모서리 바로 오른쪽, 가로 ±0.1, 세로 ±0.7 m)',
         note='공식 사진의 "면 가운데보다 오른쪽"은 사진 방향 판단(추정) 때문으로 보고 로드뷰를 따름'),
    sign('B03_Sejong', 'W', 'B03_Sejong#174', 9, 0.85,
         '맨 위 흰 띠(최상층 창 위), 면 남쪽(오른쪽) 끝 곡면 쪽', 1.0, 1.0, 3.4, '세종관', NAME_RULE, '', EN_NONE,
         '어두운 회청색 글자, 흰 벽 위', '벽에 붙인 글자', [ph('temp_1705296212689100.jpg')], '중간'),
    sign('B04_Seoil', 'N', 'B04_Seoil#79', 0, 0.85,
         '서쪽(사진 오른쪽) 블록의 맨 위 난간 벽', 0.6, 0.9, 3.0, '서일관', NAME_RULE, '', EN_NONE,
         '어두운 회색 글자, 밝은 석재 벽 위', '벽에 붙인 글자', [ph('temp_1705206085339100.jpg')], '중간',
         note='가운데 박공(B04_Seoil#pediment)에 청록 원형 엠블럼. 동쪽·가운데 블록 난간 띠의 더 긴 글자판(6~8자)은 판독 못 해 넣지 않음'),
    sign('B05_Jideok', 'N', 'B05_Jideok#90', 8, 0.85,
         '면 서쪽(오른쪽) 끝, 최상층 창 바로 위 흰 띠', 0.8, 0.8, 2.6, '지덕관', NAME_RULE, '', EN_NONE,
         '어두운 남색 글자, 흰 벽 위', '벽에 붙인 글자', [ph('temp_1705206128899100.jpg')], '중간',
         pos_conf='추정 (2026-12-15 공식 사진 5배 확대: 마지막 기둥 칸 위 띠, 가로 ±0.1, 세로 ±0.4 m)',
         size_conf='추정 (층 띠 간격 3.0 m와 비교해 글자 높이 약 0.25층, ±30%)',
         note='E면 2층 발코니 띠의 흰 바탕 글자판(4~5자)은 판독 못 해 넣지 않음'),
    sign('B06_Nuri', 'S', 'B06_Nuri#77', -1, 0.5,
         '필로티 통로 위 짙은 회색 석재 탑의 꼭대기(창 없는 면). 탑 면 가운데', 1.0, 1.2, 3.8, '누리관',
         '관측 (사용자 제공 거리뷰 4에서 "누리관"으로 읽힘)', '', '영문 줄 보이지 않음(관측, 거리뷰 4)',
         '밝은 회색·흰 글자, 짙은 회색 석재 위', '벽에 붙인 글자', [sv(4), sv(3), ph('temp_1705205891923100.jpg')], '중간',
         face_conf='관측 (facades.json B06 S면: 거리뷰 3·4에서 86길 끝 방위로 판정)',
         pos_conf='관측 (거리뷰 4, 탑 면 기준 가로 ±0.15. 탑이 #77의 어느 변인지는 모델 외곽선 오차로 확정 못 해 edge = -1, ±5 m)',
         note='공식 사진 N면 지붕선 아래 3글자(낮음)도 "누리관"으로 보이나 판독 못 함. 탑 아래 세로 석판의 글자는 판독 못 함'),
    sign('B07_Library', 'N', 'B07_Library#cylinder', -1, 0.5,
         '원통 계단실 맨 위 띠(띠창 위), 원통 북쪽 면(방위 약 0도)에 곡면을 따라 붙음', 1.0, 1.0, 3.4, '도서관', NAME_RULE, '', EN_NONE,
         '흰 글자, 파란 원통 벽 위', '벽에 붙인 글자', [ph('temp_1705205943392100.jpg')], '중간',
         pos_conf='추정 (원통이라 edge 대신 방위 약 0도(북)를 가운데로, ±20도)'),
    sign('B08_Baeyang', 'W', 'B08_Baeyang#26', 6, 0.2,
         '86길 쪽 W면 맨 위 띠(최상층 창 위 난간), 면 북쪽(왼쪽) 부분', 0.6, 1.0, 3.6, '배양관',
         '관측 (사용자 제공 거리뷰 4에서 "배양관"으로 읽힘)', '', '영문 줄 보이지 않음(관측, 거리뷰 4)',
         '짙은 회색 글자, 밝은 베이지 석재 띠 위', '벽에 붙인 글자', [sv(4)], '중간',
         face_conf='관측 (거리뷰 4: 86길에서 동쪽으로 볼 때 오른쪽 석재 건물의 길 쪽 면. facades.json B08 W면)',
         pos_conf='관측 (거리뷰 4, 가로 ±0.15. 블록이 #26인지 #15인지는 이 구역 외곽선 오차(5~9 m)로 추정)',
         note='세로 현수막(파란 바탕 흰 글자)은 임시물이라 넣지 않음'),
    sign('B08_Baeyang', 'N', 'B08_Baeyang#1', -1, 0.5,
         '마당 쪽 가운데 박공 탑의 동쪽(사진 왼쪽) 본관 난간 벽', 0.6, 0.9, 3.0, '배양관', NAME_RULE, '', EN_NONE,
         '어두운 회색 글자, 밝은 석재 벽 위', '벽에 붙인 글자', [ph('temp_1705206020704100.jpg')], '낮음',
         pos_conf='추정 (어느 변인지 확정 못 함, edge = -1)',
         note='도서관 사진(temp_1705205943392100.jpg) 오른쪽에도 배양관 박공 아래 벽에 같은 종류의 3글자가 보임(어느 박공인지 미확인)'),
]
EMBLEMS = [
    dict(code='B10_MainGate', kind='emblem', face='곡면 모서리', face_conf='관측 (로드뷰: 정문에서 남쪽을 볼 때 오른쪽 곡면 모서리)', block_id='',
         position='정문 쪽 곡면 모서리 맨 위', top_below_wall_top_m=1.0, height_conf='추정 (사진 비율)', letter_height_m=None, width_m=2.0,
         size_conf='추정 (지름 약 2 m)', text_ko='', text_en='', text='', char_count=0, text_conf='글자 없음(엠블럼만)',
         color='남색 원형 엠블럼, 흰 테두리, 베이지 석재 곡면 위', material='미확인',
         color_conf='관측 (정성)', material_conf='미확인', source='photo; roadview', source_url=PHOTO + 'temp_1700551770502100.png',
         source_note=SEEN + ' / ' + RV, conf='중간', note='건물 이름 글자는 아님. 아래쪽 어린이집 녹색 사인은 facades.json entrance에 있음'),
]
NONE_SEEN = {
    'B01_Heunghak': '"흥학관" 이름 글자는 공식 사진·거리뷰 1·2·로드뷰(W면)에서 보이지 않음. W면 간판은 학교 이름(signs 참조)',
    'B09_Club': '공식 사진(W·S면)에 이름 글자 없음 (temp_1705205984165100.jpg)',
    'B11_Kindergarten': '캠퍼스 건물 9동 범위 밖. 공식 사진 없음',
}
SOURCES_NOTE = ('공식 사진(작아서 글자 모양은 거의 안 읽힘), 사용자 제공 거리뷰 1~4·항공 사진 7, 카카오 로드뷰 정문 파노라마(2026-07). '
                '거리뷰 1·2·3에는 건물 이름 글자가 없음(1: 흥학관 W면 저층 주차장 표지만, 2: 흥학관 정문 쪽 별관의 한자 글귀와 "Technical Apprentice" 판, 3: 누리관 필로티 아래). '
                '캠퍼스 안쪽 면(세종관·서일관·지덕관·도서관)은 로드뷰가 닿지 않아 공식 사진만 씀')

data = dict(meta=dict(updated='2026-12-15', source=SOURCES_NOTE, roadview=RV,
                      fields='face = 글자가 붙은 벽 방향(N/E/S/W), block_id = campus_local.json 블록, edge = 그 블록 footprint 변 번호(-1 = 확정 못 함), '
                             't_center = 변 시작점 0 ~ 끝점 1 (밖에서 벽을 볼 때 시작점이 왼쪽), top_below_wall_top_m = 블록 벽 윗끝(top_y)에서 글자 위쪽까지, '
                             'letter_height_m = 한글 글자 높이, width_m = 글자 줄 전체 폭, center_y = 글자 가운데 Y. '
                             'text_ko/text_en과 각 conf: 관측 = 화면에서 읽힘, 추정 = 글자 수와 자리로 건물 이름이라고 봄',
                      rule='글자가 안 보이는 건물은 signs에 넣지 않고 none_seen에 이유를 적음. 임시 현수막은 넣지 않음. 크기는 모두 추정',
                      unity_note='P1: 글자 메시 또는 텍스트를 벽 법선 쪽으로 약 5 cm 띄워 붙이고, 원통(도서관)은 곡면을 따라 배치. 영문이 비어 있으면 영문 줄 없음'),
            signs=SIGNS, emblems=EMBLEMS, none_seen=NONE_SEEN)
with open(os.path.join(OUT, 'signage.json'), 'w', encoding='utf-8', newline='\n') as f:
    json.dump(data, f, ensure_ascii=False, indent=1)
    f.write('\n')

md = ['# 건물 외벽 이름 간판 (2026-12-15)', '', SOURCES_NOTE + '.', '',
      '- 가로 위치 `t`는 블록 변의 시작점 0 ~ 끝점 1이고, 밖에서 벽을 보면 시작점이 왼쪽입니다.',
      '- 높이는 블록 벽 윗끝(`top_y`)에서 글자 위쪽까지의 거리이고, 크기와 높이는 모두 **추정**입니다.',
      '- 글자 내용은 화면에서 읽힌 것만 **관측**, 글자 수·자리로 건물 이름이라고 본 것은 **추정**으로 적었습니다.', '',
      '| 건물 | 면 | 블록·변 | t | 윗끝에서 (m) | 글자 높이 (m) | 폭 (m) | 가운데 Y | 한글 | 영문 | 글자 출처 | 색 | 신뢰 |',
      '|---|---|---|---|---|---|---|---|---|---|---|---|---|']
for s in SIGNS:
    md.append(f"| {s['building']} | {s['face']} | {s['block_id']} 변 {s['edge']} | {s['t_center']} | {s['top_below_wall_top_m']} | {s['letter_height_m']} | {s['width_m']} | "
              f"{s['center_y']} | {s['text_ko']} | {s['text_en'] or '-'} | {s['text_ko_conf'].split(' ')[0]} | {s['color']} | {s['conf']} |")
md += ['', '자리:', ''] + [f"- {s['building']} {s['face']}: {s['position']}" + (f". 엠블럼: {s['emblem']}" if s['emblem'] else '') for s in SIGNS]
md += ['', '메모:', ''] + [f"- {s['building']}: {s['note']}" for s in SIGNS if s['note']]
md += ['', '엠블럼:', ''] + [f"- {e['code']}: {e['position']}, {e['color']}. {e['note']}" for e in EMBLEMS]
md += ['', '이름 글자가 안 보인 건물:', ''] + [f'- {k}: {v}' for k, v in NONE_SEEN.items()]
with open(os.path.join(OUT, 'signage.md'), 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(md) + '\n')
print(len(SIGNS), 'signs', len(EMBLEMS), 'emblems', len(NONE_SEEN), 'none')
