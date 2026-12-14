"""Wall material per building face (face IDs as in facades.json: code + N/E/S/W).

Usage: python -I -X utf8 Reference/tools/build_facade_materials.py Reference
Writes facade_materials.json and facade_materials.md. Colours are not set here: color_ref points at the
existing material_palette.json key (P1 Data) for the same face, so the existing colour stays.
Basis: the school's official campus-map photos and earlier road-view notes (facades.json), looked at on
screen only (no image saved). Faces not seen are inferred from another face of the same building.
"""
import json
import os
import sys

OUT = sys.argv[1] if len(sys.argv) > 1 else 'Reference'
MATERIALS = ('exposed_concrete', 'painted_concrete', 'tile', 'brick', 'stone', 'metal_panel', 'curtain_wall', 'glass_block')
P = 'https://www.seoil.ac.kr/sites/seoil/atchmnfl/campusMap/'
PHOTO = {
    'B01_Heunghak': P + 'temp_1700551770502100.png', 'B02_Hocheon': P + 'temp_1705206164519100.jpg',
    'B03_Sejong': P + 'temp_1705296212689100.jpg', 'B04_Seoil': P + 'temp_1705206085339100.jpg',
    'B05_Jideok': P + 'temp_1705206128899100.jpg', 'B06_Nuri': P + 'temp_1705205891923100.jpg',
    'B07_Library': P + 'temp_1705205943392100.jpg', 'B08_Baeyang': P + 'temp_1705206020704100.jpg',
    'B09_Club': P + 'temp_1705205984165100.jpg',
}
RV = 'https://map.kakao.com (로드뷰 2026-07 촬영분, 촬영점·방향은 compare_views.json / comparison.md)'
SEEN = '관측 (화면 인상, 실제 재료는 미확인)'
SV = '사용자 제공 네이버 거리뷰 캡처 {n} (저장소 밖. 촬영점·방위는 compare_views.json SV{n})'
INFER = '추정 (같은 건물 {src}면에서 미룸, 이 면은 사진·로드뷰에 안 보임)'

# (code, face): (material, accents [(part, material, note)], basis, source_url, memo)
# basis 'seen' = face visible in the source; otherwise the face letter it is inferred from.
F = {
    ('B01_Heunghak', 'N'): ('curtain_wall', [('frame', 'metal_panel', '차콜 금속 격자 프레임(세로 멀리언이 굵게 드러남)'),
                                              ('base', 'curtain_wall', '1층 유리 로비')],
                            'seen', PHOTO['B01_Heunghak'], '정문에서 본 긴 면. 층마다 짙은 금속 띠, 2층은 기둥이 드러난 개방층'),
    ('B01_Heunghak', 'W'): ('curtain_wall', [('frame', 'metal_panel', '차콜 금속 격자 프레임'),
                                              ('base', 'curtain_wall', '저층 2개 층 높이 유리 커튼월, 짙은 멀리언(거리뷰 1)'),
                                              ('base', 'metal_panel', '남쪽 끝 약 7 m 저층: 석재 기둥 + 타공 금속 패널 + 지하주차장 입구(거리뷰 1)'),
                                              ('band', 'metal_panel', '돌출 박스 맨 윗단 띠(엠블럼 사인 자리)')],
                            'seen', SV.format(n=1), '주차장 입구 면. 저층부는 무창이 아니라 2개 층 높이 유리. 공식 사진과 학생회관 사진 배경에서도 같은 격자 면. 남쪽으로 이어지는 긴 타공 금속 패널 벽은 운동장 서쪽 매스(environment.json wall/pitch_west)'),
    ('B01_Heunghak', 'E'): ('curtain_wall', [('frame', 'metal_panel', '')], 'N', '', ''),
    ('B01_Heunghak', 'S'): ('curtain_wall', [('frame', 'metal_panel', '')], 'W', '', '대운동장 쪽. 지하층 노출부 재질은 미확보'),
    ('B02_Hocheon', 'S'): ('metal_panel', [('accent', 'metal_panel', '흰 패널 위 촘촘한 세로 알루미늄 핀(거리뷰 2)'),
                                            ('accent', 'curtain_wall', '가운데 구간 유리 계단탑, 저층부터 상층까지(거리뷰 2)'),
                                            ('band', 'metal_panel', '최상부 짙은 회색 띠(이름 글자 자리)')],
                           'seen', SV.format(n=2), '대계단 쪽 면 = 타워 #286 변 0. 흰 금속 패널 + 촘촘한 세로 알루미늄 핀, 창은 층을 이어 세로 띠. 서쪽부터 창 구간 / 유리 계단탑 / 금속 패널 돌출부(facade_rules.json). 무창 벽 아님. 공식 사진과도 같은 면'),
    ('B02_Hocheon', 'W'): ('metal_panel', [('base', 'metal_panel', '저층부(약 3개 층)가 앞으로 나온 매스, 같은 패널로 보임')],
                           'seen', PHOTO['B02_Hocheon'], '사진 왼쪽 면'),
    ('B02_Hocheon', 'N'): ('metal_panel', [], 'seen', RV, '로드뷰 N1(호천관 북쪽 도로). 세로로 긴 좁은 창'),
    ('B02_Hocheon', 'E'): ('metal_panel', [('accent', 'curtain_wall', '사진 오른쪽 끝 계단실·연결 다리 쪽 유리')], 'S', '', ''),
    ('B03_Sejong', 'W'): ('painted_concrete', [('accent', 'painted_concrete', '파란 세로 띠(층을 관통)'),
                                                ('band', 'painted_concrete', '최상층 위 흰 띠, 회청색 테두리')],
                          'seen', PHOTO['B03_Sejong'], '흰 도장 벽 + 가로로 긴 창. 금속 패널 줄눈은 안 보임'),
    ('B03_Sejong', 'S'): ('painted_concrete', [('accent', 'curtain_wall', '둥근 모서리 쪽 층마다 곡면 유리 창 띠'),
                                                ('accent', 'painted_concrete', '회청색 계단실 벽')],
                          'seen', PHOTO['B03_Sejong'], 'W면 사진의 오른쪽 끝'),
    ('B03_Sejong', 'N'): ('painted_concrete', [], 'W', '', '숲 쪽'),
    ('B03_Sejong', 'E'): ('painted_concrete', [], 'W', '', '숲 쪽'),
    ('B04_Seoil', 'N'): ('stone', [('base', 'stone', '1~2층 저층부는 더 짙은 회색 석재, 키 큰 유리창'),
                                   ('accent', 'stone', '돌출 기둥부는 거친 면(러스티케이션) 석재'),
                                   ('band', 'stone', '층 사이 수평 띠와 난간 벽, 박공')],
                         'seen', PHOTO['B04_Seoil'], '아이보리 석재풍 판. 창틀은 청색'),
    ('B04_Seoil', 'E'): ('stone', [], 'N', '', ''),
    ('B04_Seoil', 'S'): ('stone', [], 'N', '', ''),
    ('B04_Seoil', 'W'): ('stone', [], 'N', '', '도서관 사진 왼쪽에도 같은 거친 석재 면과 청색 창이 보이나 어느 면인지 미확인'),
    ('B05_Jideok', 'N'): ('painted_concrete', [('accent', 'painted_concrete', '회청색 세로 기둥 띠'),
                                                ('base', 'metal_panel', '1층 창 아래 보라·분홍 패널("방송국" 글자 자리)')],
                          'seen', PHOTO['B05_Jideok'], '흰 벽. 패널 줄눈이 보이지 않아 도장으로 봄(금속 패널일 수 있음)'),
    ('B05_Jideok', 'E'): ('painted_concrete', [('accent', 'painted_concrete', '층마다 흰 발코니 난간 + 회청색 받침')],
                          'seen', PHOTO['B05_Jideok'], 'N면 사진의 왼쪽 면'),
    ('B05_Jideok', 'S'): ('painted_concrete', [], 'N', '', ''),
    ('B05_Jideok', 'W'): ('painted_concrete', [], 'N', '', ''),
    ('B06_Nuri', 'N'): ('exposed_concrete', [('base', 'curtain_wall', '1층 출입구 유리'),
                                              ('accent', 'metal_panel', '앞쪽 낮은 부속동의 파란 금속 지붕')],
                        'seen', PHOTO['B06_Nuri'], '회색 콘크리트 면에 얼룩과 판 줄눈. 노출콘크리트로 보임(시멘트 패널일 수 있음)'),
    ('B06_Nuri', 'S'): ('stone', [('accent', 'stone', '탑(#77 변 10): 창 없는 짙은 회색 석재, 꼭대기 "누리관" 글자'),
                                  ('base', 'curtain_wall', '서남쪽 매스(#94 변 7) 저층 2개 층 짙은 녹색 유리 + 흰 원기둥 필로티'),
                                  ('accent', 'stone', '서남쪽 매스 위층 회색 석재 패널')],
                        'seen', SV.format(n=4), '86길에서 봄(거리뷰 3·4). 이전 "짙은 회색 패널"(로드뷰)을 석재로 고침'),
    ('B06_Nuri', 'W'): ('curtain_wall', [('base', 'curtain_wall', '남쪽 끝(#77 변 9) 저층 2개 층 짙은 녹색 유리 + 흰 원기둥(거리뷰 4)'),
                                         ('accent', 'stone', '남쪽 끝 위층 회색 석재 패널(거리뷰 4)')],
                        'seen', RV, '로드뷰 E1. 청록 반사 유리. 남쪽 끝은 사용자 제공 거리뷰 4'),
    ('B06_Nuri', 'E'): ('exposed_concrete', [], 'N', '', '면마다 재질이 달라 미룬 값의 신뢰가 낮음'),
    ('B07_Library', 'N'): ('painted_concrete', [('accent', 'painted_concrete', '원통 계단실: 파란 도장 벽 + 층마다 가로 띠창'),
                                                 ('base', 'curtain_wall', '저층부 파란 유리')],
                           'seen', PHOTO['B07_Library'], '판상부는 흰~밝은 회색 매끈한 벽에 작은 사각 창. 도장으로 봄(패널일 수 있음)'),
    ('B07_Library', 'E'): ('painted_concrete', [], 'N', '', ''),
    ('B07_Library', 'S'): ('painted_concrete', [], 'N', '', ''),
    ('B07_Library', 'W'): ('painted_concrete', [], 'N', '', ''),
    ('B08_Baeyang', 'N'): ('stone', [('accent', 'stone', '가운데 현관 포르티코의 석재 기둥 2개 층'),
                                     ('band', 'stone', '박공 탑과 층 사이 수평 띠'),
                                     ('accent', 'stone', '86길 끝 북서쪽 끝(#26 변 5, #63 변 2): 밝은 회색 거친 화강석 기둥 + 파란 창틀 유리(거리뷰 3, 배양관 판정은 추정)')],
                           'seen', PHOTO['B08_Baeyang'], '서일관과 같은 아이보리 석재풍 판, 청색 유리'),
    ('B08_Baeyang', 'W'): ('stone', [('accent', 'curtain_wall', '북쪽 끝 파란 유리 세로 띠(거리뷰 4)')], 'seen', SV.format(n=4),
                           '밝은 베이지 석재. 세로로 긴 펀치창이 2개씩 짝지어 반복(띠창 아님). 파란 바탕 흰 글자 세로 현수막은 임시물. 로드뷰 F1과 같은 면'),
    ('B08_Baeyang', 'E'): ('stone', [], 'N', '', ''),
    ('B08_Baeyang', 'S'): ('stone', [], 'N', '', ''),
    ('B09_Club', 'W'): ('metal_panel', [('accent', 'metal_panel', '짙은 갈색 세로 핀(층 높이 2배)'),
                                        ('base', 'curtain_wall', '아래층 청록 유리 커튼월')],
                        'seen', PHOTO['B09_Club'], '위층은 짙은 갈색 금속 패널 사이로 키 큰 창'),
    ('B09_Club', 'S'): ('metal_panel', [('accent', 'stone', '모서리 쪽 베이지 석재풍 벽')],
                        'seen', PHOTO['B09_Club'], 'W면 사진의 오른쪽 면'),
    ('B09_Club', 'N'): ('metal_panel', [], 'W', '', ''),
    ('B09_Club', 'E'): ('metal_panel', [], 'W', '', ''),
    ('B11_Kindergarten', 'N'): ('stone', [('accent', 'curtain_wall', '정문 쪽 곡면 모서리의 여러 층 높이 유리')],
                                'seen', RV, '로드뷰. 아이보리·베이지 석재풍 벽, 석재 벽 사이 세로 창. 흥학관 공식 사진 오른쪽 끝에도 보임'),
    ('B11_Kindergarten', 'E'): ('stone', [], 'N', '', ''),
    ('B11_Kindergarten', 'S'): ('stone', [], 'N', '', ''),
    ('B11_Kindergarten', 'W'): ('stone', [], 'N', '', ''),
}

facades = json.load(open(os.path.join(OUT, 'facades.json'), encoding='utf-8'))
pal_path = os.path.join(OUT, '..', 'Assets', '_Project', 'Data', 'material_palette.json')
palette = json.load(open(pal_path, encoding='utf-8'))['colors'] if os.path.exists(pal_path) else {}

faces, counts = [], {'관측': 0, '추정': 0, '비움': 0}
for b in facades['buildings']:
    for fc in b.get('faces', []):
        key = (b['code'], fc['face'])
        if key not in F:
            faces.append(dict(code=b['code'], face=fc['face'], material='', status='비움', conf='미확보', basis='근거 없음'))
            counts['비움'] += 1
            continue
        mat, acc, basis, url, memo = F[key]
        assert mat in MATERIALS and all(a[1] in MATERIALS for a in acc), key
        seen = basis == 'seen'
        if not seen:
            src = F[(b['code'], basis)]
            url = src[3]
        status = '관측' if seen else '추정'
        counts[status] += 1
        faces.append(dict(
            code=b['code'], face=fc['face'], material=mat,
            accents=[dict(part=p, material=m, note=n) for p, m, n in acc],
            status=status, conf=SEEN if seen else INFER.format(src=basis),
            inferred_from='' if seen else b['code'] + '/' + basis,
            source_url=url, memo=memo,
            color_ref=sorted(k for k in palette if k.startswith(f"{b['code']}/{fc['face'] if seen else basis}/")),
            color_note=fc.get('color_note', ''),
        ))
assert len(F) == counts['관측'] + counts['추정'], 'face missing from facades.json'

data = dict(
    meta=dict(updated='2026-12-11', materials=list(MATERIALS),
              face='facades.json의 면 ID(코드 + N/E/S/W). B10_MainGate는 facades.json에 면이 없어 뺌',
              color='색은 정하지 않음. color_ref = material_palette.json(Assets/_Project/Data)의 키. 관측 면은 그 면, 추정 면은 미룬 면의 키. 빈 목록이면 팔레트에 그 면 색이 없음',
              accents='part: base(기단·저층부), band(수평 띠·난간·최상부 띠), frame(격자 프레임), accent(포인트 구간)',
              status='관측 = 사진이나 로드뷰에 그 면이 보임(재질은 화면 인상, 실제 재료 확인은 없음). 추정 = 같은 건물 다른 면에서 미룸. 비움 = 근거 없음',
              sources='학교 캠퍼스맵 공식 사진(2026-12-10 화면으로만 봄, 저장 안 함), 카카오 로드뷰 2026-07 촬영분의 이전 관찰(facades.json), 사용자 제공 네이버 거리뷰 캡처 1~4(2026-12-11, 저장소 밖). 위성 화면은 지붕만 보여 벽 재질 근거로 쓰지 않음',
              counts=counts),
    faces=faces)
with open(os.path.join(OUT, 'facade_materials.json'), 'w', encoding='utf-8', newline='\n') as f:
    json.dump(data, f, ensure_ascii=False, indent=1)
    f.write('\n')

md = ['# 면별 외벽 재질 (2026-12-10)', '', data['meta']['status'] + '.', '', data['meta']['sources'] + '.', '',
      f"관측 {counts['관측']}면, 추정 {counts['추정']}면, 비움 {counts['비움']}면. 재질 확인(시공 자료 등)으로 확정한 면은 없습니다.", '',
      '| 건물 | 면 | 재질 | 띠·기단·포인트 | 상태 | 메모 |', '|---|---|---|---|---|---|']
for x in faces:
    acc = '; '.join(f"{a['part']}={a['material']}" + (f" ({a['note']})" if a['note'] else '') for a in x.get('accents', []))
    st = x['status'] + (f" ({x['inferred_from']})" if x.get('inferred_from') else '')
    md.append(f"| {x['code']} | {x['face']} | {x['material']} | {acc} | {st} | {x.get('memo', '')} |")
with open(os.path.join(OUT, 'facade_materials.md'), 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(md) + '\n')
print(counts)
