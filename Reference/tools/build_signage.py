"""Building-name signs (lettering, emblems) seen in the school's official campus-map photos.

Usage: python -I -X utf8 Reference/tools/build_signage.py Reference
Writes signage.json and signage.md. Photos were looked at on screen only (2026-12-10), nothing saved.
Heights are given against the block's wall top (top_y in campus_local.json), read from the photo by eye.
"""
import json
import os
import sys

OUT = sys.argv[1] if len(sys.argv) > 1 else 'Reference'
PHOTO = 'https://www.seoil.ac.kr/sites/seoil/atchmnfl/campusMap/'
SEEN = '학교 캠퍼스맵 공식 사진, 2026-12-10 화면 확대로만 봄(저장 안 함). 사진 원본이 240~570 px로 작아 글자는 거의 읽히지 않음'
FACE_RULE = 'facades.json에서 같은 사진에 붙인 면 판단(추정)을 따름. 사진 왼쪽/오른쪽을 동서남북으로 바꾼 것'


def sign(code, face, block, where, top_below_m, text, chars, color, material, photo, conf, note=''):
    return dict(code=code, kind='name', face=face, face_conf='추정 (' + FACE_RULE + ')', block_id=block,
                position=where, top_below_wall_top_m=top_below_m,
                height_conf='추정 (사진 비율로 본 값, 원근 보정 없음)' if top_below_m is not None else '미확보',
                text=text, char_count=chars, text_conf='미확인 (글자 판독 불가, 글자 수와 자리만 보임)',
                color=color, material=material, color_conf='관측 (정성, 작은 사진)', material_conf='미확인 (화면 인상)',
                source='photo', source_url=PHOTO + photo, source_note=SEEN, conf=conf, note=note)


SIGNS = [
    sign('B01_Heunghak', 'W', 'B01_Heunghak#214', '위쪽 돌출 박스의 맨 윗단 띠, 면 왼쪽(북쪽) 끝에서 시작',
         0.5, '', 5, '흰 원형 엠블럼 + 글자 한 줄. 정문 사진에서는 밝은 띠 위 어두운 글자로, 학생회관 사진(배경)에서는 짙은 띠 위 흰 글자로 보임',
         '박스 윗단 띠에 붙인 글자(입체 글자인지 미확인)', 'temp_1700551770502100.png', '낮음',
         '학생회관 사진(temp_1705205984165100.jpg) 왼쪽 배경에도 같은 엠블럼 띠가 보임. 글자가 건물 이름인지 학교 이름인지 미확인'),
    sign('B02_Hocheon', 'S', 'B02_Hocheon#286', '타워 맨 위 띠(최상층 창 위), 면 가운데보다 오른쪽',
         1.5, '', 3, '밝은 금색·베이지 글자, 회색 금속 띠 위', '입체 글자로 보임(미확인)', 'temp_1705206164519100.jpg', '중간',
         '사진 면이 S인지 W인지는 facades.json에서도 추정. 3글자 = "호천관"일 가능성이 높지만 읽히지 않음'),
    sign('B03_Sejong', 'W', 'B03_Sejong#174', '맨 위 흰 띠(최상층 창 위), 면 남쪽 끝 곡면 쪽에 가까운 자리',
         1.0, '', 3, '어두운 회청색 글자, 흰 벽 위', '벽에 붙인 글자', 'temp_1705296212689100.jpg', '중간'),
    sign('B04_Seoil', 'N', 'B04_Seoil#79', '서쪽(사진 오른쪽) 블록의 맨 위 난간 벽',
         0.6, '', 3, '어두운 회색 글자, 밝은 석재 벽 위', '벽에 붙인 글자', 'temp_1705206085339100.jpg', '중간',
         '가운데 박공(B04_Seoil#pediment)에 청록 원형 엠블럼, 동쪽·가운데 블록 난간 띠에도 더 긴 글자판(6~8자, 판독 불가)이 있음'),
    sign('B05_Jideok', 'N', 'B05_Jideok#90', '면 서쪽(사진 오른쪽) 끝, 최상층 창 바로 위',
         1.0, '', 3, '어두운 남색 글자, 흰 벽 위', '벽에 붙인 글자', 'temp_1705206128899100.jpg', '중간',
         'E면 2층 발코니 띠에도 흰 바탕 글자판(4~5자, 판독 불가). 1층 창의 "방송국" 글자는 facades.json에 있음'),
    sign('B06_Nuri', 'N', 'B06_Nuri#77', '주동 위쪽 면의 서쪽(사진 오른쪽) 끝, 지붕선 바로 아래',
         1.5, '', 3, '어두운 글자, 노출 콘크리트 벽 위', '벽에 붙인 글자', 'temp_1705205891923100.jpg', '낮음',
         '어느 블록 면인지(주동 #77 또는 #110) 사진만으로는 확정 못 함'),
    sign('B07_Library', 'N', 'B07_Library#cylinder', '원통 계단실 맨 위 띠(띠창 위)',
         1.0, '', 3, '흰 글자, 파란 원통 벽 위', '벽에 붙인 글자', 'temp_1705205943392100.jpg', '중간',
         '원통 북쪽(카메라 쪽) 면. 원통이므로 글자가 곡면을 따라 붙음'),
    sign('B08_Baeyang', 'N', 'B08_Baeyang#1', '마당 쪽 가운데 박공 탑의 동쪽(사진 왼쪽) 본관 난간 벽',
         0.6, '', 3, '어두운 회색 글자, 밝은 석재 벽 위', '벽에 붙인 글자', 'temp_1705206020704100.jpg', '낮음',
         '도서관 사진(temp_1705205943392100.jpg) 오른쪽에도 배양관 박공 아래 벽에 같은 종류의 3글자가 보임(어느 박공인지 미확인)'),
]
EMBLEMS = [
    dict(code='B10_MainGate', kind='emblem', face='곡면 모서리', face_conf='추정 (흥학관 사진 오른쪽 끝)', block_id='',
         position='정문 쪽 곡면 모서리 맨 위', top_below_wall_top_m=1.0, height_conf='추정 (사진 비율)',
         text='', char_count=0, text_conf='글자 없음(엠블럼만)', color='남색 원형 엠블럼, 흰 테두리', material='미확인',
         color_conf='관측 (정성)', material_conf='미확인', source='photo', source_url=PHOTO + 'temp_1700551770502100.png',
         source_note=SEEN, conf='중간', note='건물 이름 글자는 아님. 아래쪽 어린이집 녹색 사인은 facades.json entrance에 있음'),
]
NONE_SEEN = {
    'B09_Club': '공식 사진(W·S면)에 이름 글자 없음 (temp_1705205984165100.jpg)',
    'B11_Kindergarten': '공식 사진 없음. 로드뷰 미확인',
}
ROADVIEW = ('로드뷰는 이번에 보지 못함: 브라우저 창이 가려진 상태라 로드뷰 화면이 검게만 나옴(2026-12-10). '
            '이전 로드뷰 관찰(comparison.md, facades.json)에서도 건물 이름 글자 기록은 없음')

data = dict(meta=dict(updated='2026-12-10', source=SEEN, roadview=ROADVIEW,
                      fields='face = 글자가 붙은 벽 변(N/E/S/W), block_id = campus_local.json 블록, '
                             'top_below_wall_top_m = 블록 벽 윗끝(top_y)에서 글자 위쪽까지 내려온 거리(m, 추정), '
                             'text는 읽히지 않아 비움(글자 수만 기록)',
                      rule='글자가 안 보이는 건물은 signs에 넣지 않고 none_seen에 이유를 적음. 값은 사진 화면 관찰만'),
            signs=SIGNS, emblems=EMBLEMS, none_seen=NONE_SEEN)
with open(os.path.join(OUT, 'signage.json'), 'w', encoding='utf-8', newline='\n') as f:
    json.dump(data, f, ensure_ascii=False, indent=1)
    f.write('\n')

md = ['# 건물 이름 간판 (2026-12-10)', '', SEEN + '.', '', ROADVIEW + '.', '',
      '높이는 블록 벽 윗끝(`top_y`)에서 글자 위쪽까지 내려온 거리이며, 사진을 눈으로 본 **추정**입니다. 글자는 읽히지 않아 글자 수만 적었습니다.', '',
      '| 건물 | 면 | 블록 | 자리 | 윗끝에서 (m) | 글자 수 | 색 | 신뢰 |', '|---|---|---|---|---|---|---|---|']
for s in SIGNS + EMBLEMS:
    md.append(f"| {s['code']} | {s['face']} | {s['block_id']} | {s['position']} | {s['top_below_wall_top_m']} | {s['char_count']} | {s['color']} | {s['conf']} |")
md += ['', '메모:', ''] + [f"- {s['code']}: {s['note']}" for s in SIGNS + EMBLEMS if s['note']]
md += ['', '글자가 안 보인 건물:', ''] + [f'- {k}: {v}' for k, v in NONE_SEEN.items()]
with open(os.path.join(OUT, 'signage.md'), 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(md) + '\n')
print(len(SIGNS), 'signs', len(EMBLEMS), 'emblems', len(NONE_SEEN), 'none')
