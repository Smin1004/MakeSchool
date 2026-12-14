"""Write Reference/facade_rules.json: facade observations tied to blocks[] walls (draft input for the P3 generator v2).

usage (from repo root): python -I -X utf8 Reference/tools/build_facade_rules.py Reference

Observations come only from facades.json. The tables below say where on the building an observation belongs and which part
of its text applies; every text must be a literal part of the facades.json field (checked here and in check_facade_rules.py).
A face nobody has seen is 'placeholder' and carries no values. Where the link to a wall is weak, 'edges' stays empty.
Run again after campus_local.json or facades.json changes.
"""
import sys, json, math

root = sys.argv[1]
LOCAL = json.load(open(f'{root}/campus_local.json', encoding='utf-8'))
FAC = json.load(open(f'{root}/facades.json', encoding='utf-8'))
NONE = '미확보'
TEXT = ('window_type', 'curtain_wall', 'material', 'color_note', 'entrance')
CONF = dict(window_type='window_type_conf', curtain_wall='curtain_wall_conf', material='material_conf', color_note='color_conf', entrance='entrance_conf')
COUNTED = '추정 (관측한 단 수를 아래부터 센 층 번호)'


def z(zone_id, label, label_from, blocks=(), edges=(), basis='', order=-1, bays=False, bands=(), **text):
    """label: literal text of facades.json field label_from. edges: [(block number, edge index)], empty = wall not known.
    order: position from the left seen from outside (1..), -1 unknown. bays: the face's bay count belongs to this zone alone."""
    return dict(zone_id=zone_id, label=label, label_from=label_from, blocks=list(blocks), edges=list(edges), basis=basis, order=order, bays=bays, bands=list(bands), text=text)


def band(label, label_from, lo=-1, hi=-1, **text):
    return dict(label=label, label_from=label_from, lo=lo, hi=hi, text=text)


ZONES = {
    ('B01_Heunghak', 'N'): [z('main', '', '', ['214'], [('214', 3)], '블록이 하나뿐이고 긴 면 중 N을 향한 변(40 m)', window_type='세로로 긴 창, 불규칙 간격', curtain_wall='세로 프레임 + 유리', material='금속 프레임 격자 + 유리', color_note='차콜 프레임, 청록빛 유리', entrance='흰색 저층 매스에 틀을 두른 출입구, 그 위 데크')],
    ('B01_Heunghak', 'W'): [z('main', '', '', ['214'], [('214', 0)], 'N면과 모서리를 공유하는 짧은 변(18 m)', order=1, bays=True, material='금속 프레임 격자 + 유리', color_note='차콜(짙은 회색) 프레임, 청록빛 유리', bands=[
        band('2개 층 높이 유리 커튼월', 'note', curtain_wall='저층부는 2개 층 높이 유리 커튼월(짙은 멀리언, 가로 3단 분할. 거리뷰 1)', entrance='저층부가 유리 커튼월'),
        band('세로 창 박스', 'note', window_type='세로로 긴 창이 폭을 달리하며 불규칙하게 반복', curtain_wall='그 위 박스 전체가 세로 프레임 + 유리'),
        band('기둥이 드러난 개방층', 'note'),
        band('돌출 박스(상단 엠블럼 사인)', 'note')]),
        z('south_base', '남쪽 끝(약 7 m) 저층', 'note', ['214'], [('214', 0)], '사용자 제공 거리뷰 1: W변 남쪽 끝(4.9, 53.8)에서 약 7 m. 주차장 입구는 시선과 W변 교점 약 (7.4, 59.5)', order=2,
          material='남쪽 끝 저층은 석재 기둥 + 타공 금속 패널(거리뷰 1)', entrance='남쪽 끝 저층에 지하주차장 출입구("OUT / 지하주차장 / IN", 출구 차단기. 거리뷰 1)')],
    ('B02_Hocheon', 'N'): [z('tower', '', '', ['286'], [('286', 4), ('286', 5)], '로드뷰 N1에서 북서 모서리 왼쪽의 높은 면 = 타워 #286의 N벽. 저층 #311·#324의 N벽은 나무에 가림',
                              window_type='세로로 긴 좁은 창이 층마다 엇갈려 배치. 로드뷰 N1 최대 확대로 본 위쪽 2개 층: 층마다 창 3개(동쪽 끝 열은 나무에 가려 미확인). 엇갈림: 동쪽 1열은 위아래로 같은 자리에 쌓이고, 나머지 2개 묶음은 한 층 내려갈 때마다 서쪽(북서 모서리 쪽)으로 창 약 1칸씩 옮겨 가는 사선 배치로 보임(반 칸 엇갈림은 아님). 창 폭 합은 면 폭의 약 20%(화면에서 잰 값, 원근 보정 없음, 벽 약 80%). 창 높이는 같은 열 위아래 창 간격의 약 0.85~0.9(그 간격이 1개 층인지는 층 선이 안 보여 미확인). 창마다 가로 분할 4~5쪽', material='금속 패널', color_note='밝은 회색~회색 패널, 어두운 창')],
    ('B02_Hocheon', 'S'): [
        z('left', '왼쪽 창 구간', 'bays_note', ['290', '286'], [('290', 0), ('286', 0)], '사용자 제공 거리뷰 2 (2.0, 87.0)에서 대계단 쪽 면이 타워 #286 변 0(25 m, 방위 202도). 구간 경계는 화면 방위로 계산(±3 m). 변 0 서쪽 끝에서 약 0~5 m와 #290의 짧은 S변(3 m)', order=1, window_type='왼쪽 구간: 층마다 3~5쪽 창'),
        z('middle', '가운데 유리 구간', 'bays_note', ['286'], [('286', 0)], '사용자 제공 거리뷰 2 (2.0, 87.0)에서 대계단 쪽 면이 타워 #286 변 0(25 m, 방위 202도). 구간 경계는 화면 방위로 계산(±3 m). 변 0 서쪽 끝에서 약 5~12 m', order=2, curtain_wall='가운데 구간이 저층부터 상층까지 이어지는 유리 커튼월(거리뷰 2에서 유리 계단탑으로 보임)'),
        z('right', '오른쪽 금속 패널 돌출부', 'bays_note', ['286'], [('286', 0)], '사용자 제공 거리뷰 2 (2.0, 87.0)에서 대계단 쪽 면이 타워 #286 변 0(25 m, 방위 202도). 구간 경계는 화면 방위로 계산(±3 m). 변 0 서쪽 끝에서 약 12~23 m', order=3),
        z('face', '', '', ['286', '290'], [('286', 0), ('290', 0)], '사용자 제공 거리뷰 2 (2.0, 87.0)에서 대계단 쪽 면이 타워 #286 변 0(25 m, 방위 202도). 구간 경계는 화면 방위로 계산(±3 m). 구간을 나누지 않은 관측', bays=True, window_type='거리뷰 2: 창은 층을 이어 세로로 긴 띠, 저층부는 세로 창 2~3개 묶음', material='흰 금속 패널 + 촘촘한 세로 알루미늄 핀 + 유리', color_note='흰~밝은 회색 패널, 푸른 유리, 최상부 짙은 회색 띠')],
    ('B02_Hocheon', 'W'): [
        z('podium', '저층부(약 3개 층)', 'note', ['311'], [('311', 5)], '저층부 높이가 #311 슬래브(Y 12.3)와 맞고, 로드뷰 B1의 유리 출입구(약 (28, 117), 출입구 후보)가 #311의 W변 위에 있음', window_type='세로 띠창', entrance='저층부 1층 캐노피 출입구. 로드뷰: 유리 출입구, 왼쪽에 지하주차장 램프'),
        z('tower', '타워부', 'window_type', ['290', '286'], [('290', 3), ('286', 6)], '로드뷰 A2·B1과 항공사진: 남쪽 절반은 #290 띠가 타워 면이고, 북쪽 절반은 저층부 위로 물러난 #286 벽', window_type='타워부는 세로 핀 사이'),
        z('groove', '검은 수평 홈', 'note', ['290'], [('290', 3)], '로드뷰 A2: 남쪽 절반에만 보임'),
        z('face', '', '', basis='저층부와 타워를 나누지 않은 관측', material='금속 패널', color_note='밝은 회색~회색')],
    ('B03_Sejong', 'S'): [z('corner', '층마다 창 1개인 좁은 곡면 구간', 'bays_note', basis='면 전체가 아니라 모서리 일부만 보였고, 남쪽 끝이 세 단으로 물러나 있어 어느 변인지 정하지 못함', bays=True, window_type='층마다 모서리 곡면 창', material='도장 외벽(추정)', color_note='흰색, 회청색 벽')],
    ('B03_Sejong', 'W'): [
        z('long', '파란 수직 띠 3줄이 장변을 4구간으로 나눔', 'bays_note', ['174'], [('174', 9)], 'W를 향한 가장 긴 변(29 m). 4구간이 이 변 전체인지는 미확인', bays=True, bands=[band('9단', 'note', 1, 9, window_type='구간마다 층별 가로 띠창(여러 쪽으로 분할)')], material='도장 외벽(추정)', color_note='흰색 벽, 파란 수직 띠, 회청색 테두리. 최상층 일부 창은 녹색 유리'),
        z('curved', '곡면 돌출 구간', 'bays_note', basis='사진에서는 장변 오른쪽(남쪽)이지만 측정 외곽선의 남쪽은 물러나 있고 비스듬한 변은 북쪽에 있어 맞지 않음', entrance='곡면 구간 1층에 유리 출입구, 그 왼쪽에 파란 캐노피 출입구')],
    ('B04_Seoil', 'N'): [
        z('wing', '바깥 날개(창 2열)', 'bays_note', ['79'], [('79', 0)], 'N을 향한 변이 하나(33 m). 측정 외곽선에는 돌출이 나타나지 않아 구간 경계 위치는 미확보. 좌우 양 끝', bands=[band('2개 층 높이 저층 유리', 'floors_note_or_note', 1, 2, curtain_wall='날개 저층부: 2개 층 높이 세로 유리'), band('4단의 창', 'note', 3, 6, window_type='날개: 십자 분할 창 2열')]),
        z('projection', '돌출부', 'bays_note', ['79'], [('79', 0)], '위와 같음. 중앙 양옆', window_type='돌출부: 파란 세로 판이 낀 4~5쪽 창', material='돌출부는 거친 면'),
        z('center', '중앙', 'bays_note', ['79'], [('79', 0)], '위와 같음', curtain_wall='중앙: 약 3개 층 높이 커튼월(몇 층부터인지는 미확인)', entrance='중앙 돌출 포치(기둥 + 유리문, 앞에 계단)'),
        z('face', '', '', ['79'], [('79', 0)], '구간을 나누지 않은 관측', bays=True, material='석재풍 패널', color_note='아이보리, 저층부 일부 회색, 창은 청색')],
    ('B05_Jideok', 'N'): [z('main', '', '', ['90'], [('90', 8)], '#90에서 N을 향한 가장 긴 변(17 m). 보도 끝점 (-27.0, -22.5)도 북쪽', bays=True, material='패널 또는 도장(미확인)', color_note='흰색 벽, 회청색 기둥, 녹색빛 유리', entrance='1층 캐노피(3개 구간 폭) 아래 유리문. 앞에 흰 난간벽이 있는 경사로 또는 계단', window_type='구간마다 층별 가로 띠창(4쪽 안팎)', bands=[band('최상 2개 층이 벽면보다 돌출', 'note', 6, 7)])],
    ('B05_Jideok', 'E'): [z('main', '', '', ['90'], [('90', 7)], 'N면 변과 모서리를 공유하는 E쪽 변(13 m). 남쪽으로 물러난 변(#90 5번)은 사진에 들어왔는지 미확인', window_type='층별 띠창', material='패널 또는 도장(미확인)', color_note='흰색 발코니 난간, 회청색 받침')],
    ('B06_Nuri', 'N'): [
        z('tower', '주동', 'window_type', basis='7층 블록이 #77과 #110 둘이고 매스가 겹쳐 보여 벽을 정하지 못함', window_type='주동: 작은 창 세로 1열(5개 보임)'),
        z('low_wing', '3개 층 안팎의 저층 날개', 'note', basis='#94일 수 있으나 층수(4)와 정확히 맞지 않아 비움', window_type='저층 날개: 가로 창과 세로 창 혼합'),
        z('lowest', '더 낮은 난간 딸린 매스', 'note', ['141'], [], '관측 기록의 추정(#141일 수 있음). 벽은 비움'),
        z('face', '', '', basis='구간을 나누지 않은 관측', material='노출콘크리트 또는 시멘트 패널(미확인)', color_note='회색, 얼룩 있음. 청록빛 유리', entrance='창 없는 코어 아래 유리 현관, 옆에 둥근 기둥의 필로티')],
    ('B06_Nuri', 'S'): [
        z('tower', '탑', 'note', ['77'], [('77', 10)], '사용자 제공 거리뷰 4 (-87.0, -67.6)에서 "누리관" 탑의 방위(약 94~114도)가 #77 변 10(S, 10.5 m)과 맞음. 탑이 변 전체인지는 미확인', order=2,
          material='짙은 회색 석재(탑)', entrance='탑 아래 외부 계단, 다이아몬드 무늬 패널'),
        z('sw_mass', '서남쪽 매스', 'note', ['94'], [('94', 7)], '거리뷰 4에서 가까운 흰 원기둥의 방위(약 62도)가 #94 변 7(S, 10.9 m)과 만남', order=1,
          curtain_wall='서남쪽 매스 저층 2개 층 높이 짙은 녹색 유리 커튼월 + 흰 원기둥(필로티)', material='회색 석재 패널(서남쪽 매스 위층)', entrance='흰 원기둥 뒤 유리 출입구'),
        z('face', '', '', basis='구간을 나누지 않은 관측', window_type='세로 띠 형태의 녹색 유리 구간', color_note='짙은 회색, 녹색 유리')],
    ('B07_Library', 'N'): [
        z('cylinder', '원통 구간', 'bays_note', ['cylinder'], [('cylinder', -1)], '원통 블록이 하나뿐. 보인 것은 북서쪽 절반 정도이며 뒤쪽은 미확보', order=1, window_type='원통: 층마다 곡면 띠창', color_note='원통 회청색', entrance='원통 아래 유리 출입구', bands=[band('출입구층', 'note', 1, 1), band('띠창 11단', 'note', 2, 12)]),
        z('slab', '흰 판상 구간', 'bays_note', ['31'], [('31', 8)], '북서를 향한 변(20 m). 원통 바로 남서쪽', order=2, window_type='판상: 층마다 가로 슬롯 창 1개 + 작은 창 1개', color_note='판상 흰색~밝은 회색'),
        z('face', '', '', ['31', 'cylinder'], [('31', 8), ('cylinder', -1)], '구간을 나누지 않은 관측', bays=True, material='패널 또는 도장(미확인)', color_note='청록빛 유리')],
    ('B08_Baeyang', 'N'): [z('pavilion', '중앙 파빌리온만', 'bays_note', ['4'], [('4', 0)], '중앙 파빌리온 박공 부분에서 마당(N)을 향한 변(10 m). 모서리 탑(#4nw, #24)과 날개(#1, #15, #26)의 값은 아님', bays=True, material='석재풍 패널', color_note='아이보리, 청색 유리', bands=[
        band('포르티코 2개 층', 'note', 1, 2, curtain_wall='현관 안쪽 2개 층 높이 유리', entrance='2개 층 높이 열주 포르티코 안 유리문'), band('창 5단', 'note', 3, 7, window_type='격자 분할 창, 최상단은 작은 창 한 쌍')]),
        z('nw_end', '86길 끝 북서쪽 끝', 'note', ['26', '63'], [('26', 5), ('63', 2)], '추정: 사용자 제공 거리뷰 3에서 필로티 통로 오른쪽 건물을 재질로 배양관이라 판정. 모델 좌표로는 그 방위에 배양관이 오지 않아(위치 또는 외곽선 어긋남) 벽 연결 신뢰 낮음',
          material='북서쪽 끝: 밝은 회색 거친 화강석 + 파란 창틀 유리')],
    ('B06_Nuri', 'W'): [z('face', '', '', ['94', '141'], [('94', 6), ('141', 0)], '로드뷰 E1에서 화면 방향과 모델 벽의 교점(#141 변 0이 낮은 왼쪽, #94 변 6이 높은 오른쪽)', curtain_wall='격자형 청록 반사 유리 커튼월', material='유리', color_note='청록 반사 유리'),
        z('sw_mass', '남서쪽 매스', 'note', ['77'], [('77', 9)], '사용자 제공 거리뷰 4: 먼 흰 원기둥과 유리 출입구의 방위(약 84~92도)가 #77 변 9(W, 12.3 m)와 만남', bands=[
            band('저층 2개 층', 'note', curtain_wall='남쪽 끝 저층: 2개 층 높이 짙은 녹색 유리 커튼월 + 흰 원기둥', entrance='남쪽 끝 흰 원기둥 뒤 유리 출입구(거리뷰 4)'),
            band('위층은 회색 석재 패널', 'note', material='남쪽 끝 위층은 회색 석재 패널')])],
    ('B08_Baeyang', 'W'): [z('face', '', '', ['26'], [('26', 6)], '로드뷰 F1에서 화면 오른쪽이 #26 변 6(36 m)과 같은 방향. 사용자 제공 거리뷰 4에서도 방위 약 120~142도로 이 변. 남쪽 #15는 가려졌는지 미확인',
                              window_type='층마다 격자 창. 거리뷰 4: 세로로 긴 펀치창이 2개씩 짝지어 반복(띠창 아님)', material='밝은 베이지 석재', color_note='밝은 베이지, 북쪽 끝 파란 유리 세로 띠')],
    ('B09_Club', 'S'): [z('main', '', '', ['162'], [('162', 0)], 'S를 향한 가장 긴 변(14 m). 면의 일부만 보였음', material='금속 패널 + 밝은 석재풍 벽', color_note='짙은 갈색 + 베이지', window_type='상부 세로 창', curtain_wall='저층 모서리 유리')],
    ('B09_Club', 'W'): [z('main', '', '', ['162'], [('162', 3)], 'W를 향한 변이 하나(34 m)', window_type='상부: 세로로 긴 창, 폭이 서로 다름', curtain_wall='남쪽 저층: 통유리(청록), 가로 2~3단 분할', material='금속 패널(추정)', color_note='짙은 갈색, 청록빛 유리')],
    ('B11_Kindergarten', 'N'): [z('face', '', '', ['227'], [('227', 5)], '로드뷰 A3에서 지붕선과 벽이 #227 변 5(22 m)와 같은 자리', bays=True, bands=[band('창 3단', 'window_type', window_type='창 3단(1층 아치창, 2·3층)')], window_type='석재 벽 사이 세로 창', curtain_wall='정문 쪽 곡면 모서리가 여러 층 높이 유리 커튼월', material='석재풍 벽 + 유리', color_note='아이보리·베이지, 푸른 유리', entrance='어린이집 출입구(녹색 사인). 곡면 모서리 1층에 "안내" 창구(공식 정문 사진에서도 보임)')],
}
# the library stands at 45 degrees to the compass; the observation says the photographed 'N' face looks north-west
FACE_OF = {'B07_Library': {'N': (270, 360), 'E': (0, 90), 'S': (90, 180), 'W': (180, 270)}}
AZ = dict(N=0, E=90, S=180, W=270)


def ring(k):
    return [(p['x'], p['z']) for p in k['footprint']]


def inside(x, zz, r):
    c = False
    for (x1, z1), (x2, z2) in zip(r, r[1:] + r[:1]):
        if (z1 > zz) != (z2 > zz) and x < (x2 - x1) * (zz - z1) / (z2 - z1) + x1:
            c = not c
    return c


def face_of(code, az):
    if code in FACE_OF:
        f = next(f for f, (a, b) in FACE_OF[code].items() if a <= az % 360 < b)
        return f, '건물이 방위와 약 45도로 놓여 관측 기록의 설명(N면 = 북서향)에 맞춰 나눔'
    d = {f: abs((az - a + 180) % 360 - 180) for f, a in AZ.items()}
    f = min(d, key=d.get)
    return f, '' if d[f] <= 35 else '대각선 방향이라 면 구분이 약함'


def walls(b):
    """Every wall of the include ground blocks, put on the nearest compass face."""
    g = [k for k in b.get('blocks', []) if k['mass_status'] == 'include' and not k['supported_by']]
    out = {f: [] for f in 'NESW'}
    for k in g:
        n = k['block_id']
        if k['shape'] == 'cylinder':
            c = k['center']
            out['N'].append(dict(block_id=n, edge=-1, x0=c['x'], z0=c['z'], x1=c['x'], z1=c['z'], length_m=-1, azimuth_deg=-1, exposure='outer', neighbor_block_id='', face_note='원통 전체. 방위로 나누지 않음'))
            continue
        r = ring(k)
        for i, ((x0, z0), (x1, z1)) in enumerate(zip(r, r[1:] + r[:1])):
            L = math.hypot(x1 - x0, z1 - z0)
            az = math.degrees(math.atan2(z1 - z0, x0 - x1)) % 360         # outward normal of a counter-clockwise ring, clockwise from north
            nx, nz = (z1 - z0) / L, (x0 - x1) / L
            hit = {}
            N = max(3, int(L / 0.5))
            for t in range(N):
                s = (t + 0.5) / N
                x, zz = x0 + (x1 - x0) * s + nx * 0.3, z0 + (z1 - z0) * s + nz * 0.3
                for q in g:
                    if q is not k and (math.hypot(x - q['center']['x'], zz - q['center']['z']) < q['radius_m'] if q['shape'] == 'cylinder' else inside(x, zz, ring(q))):
                        hit[q['block_id']] = hit.get(q['block_id'], 0) + 1 / N
                        break
            cov = sum(hit.values())
            nbr = max(hit, key=hit.get) if hit else ''
            low = nbr and next(q for q in g if q['block_id'] == nbr)['top_y'] < k['top_y'] - 0.5
            f, note = face_of(b['code'], az)
            out[f].append(dict(block_id=n, edge=i, x0=x0, z0=z0, x1=x1, z1=z1, length_m=round(L, 2), azimuth_deg=round(az, 1),
                               exposure='outer' if cov < 0.05 else 'partial' if cov < 0.95 else 'above_neighbor' if low else 'hidden', neighbor_block_id=nbr, face_note=note))
    return out


def literal(text, src, where):
    assert not text or text in src, f'{where}: "{text}" is not in facades.json'


def fields(text, rec, where):
    out = {}
    for t in TEXT:
        v = text.get(t, '')
        literal(v, rec[t], f'{where}.{t}')
        out[t] = v
        out[CONF[t]] = rec[CONF[t]] if v else NONE
    assert set(text) <= set(TEXT), where
    return out


buildings = []
count = dict(observed=0, placeholder=0)
for b, fb in zip(LOCAL['buildings'], FAC['buildings']):
    assert b['code'] == fb['code']
    code, W, faces = b['code'], walls(b), []
    for rec in fb['faces']:
        f, where = rec['face'], f'{code} {rec["face"]}'
        seen = rec['status'] == '관측'
        zones, used = [], {}
        for q in ZONES.get((code, f), []) if seen else []:
            w2 = f'{where} {q["zone_id"]}'
            notes = rec['note'] + '\n' + rec['floors_note']
            src = lambda k: notes if k in ('note', 'floors_note_or_note') else rec[k]
            if q['label']:
                literal(q['label'], src(q['label_from']), w2)
            blocks = [f'{code}#{n}' for n in q['blocks']]
            edges = []
            for n, e in q['edges']:
                m = next(w for w in W[f] if w['block_id'] == f'{code}#{n}' and w['edge'] == e)
                edges.append(dict(block_id=m['block_id'], edge=e, x0=m['x0'], z0=m['z0'], x1=m['x1'], z1=m['z1']))
                used.setdefault((m['block_id'], e), []).append(q['zone_id'])
            bands = []
            for i, p in enumerate(q['bands'], 1):
                literal(p['label'], src(p['label_from']), w2)
                bands.append(dict(order_from_bottom=i if len(q['bands']) > 1 else -1, label=p['label'], floor_from=p['lo'], floor_to=p['hi'], floors_conf=COUNTED if p['lo'] > 0 else NONE, **fields(p['text'], rec, w2)))
            zones.append(dict(zone_id=q['zone_id'], label=q['label'], order_from_left=q['order'], block_ids=blocks, edges=edges,
                              map_conf='추정' if edges else '추정 (블록만, 벽은 미확보)' if blocks else NONE, map_basis=q['basis'],
                              bays=rec['bays'] if q['bays'] else -1, bays_conf=rec['bays_conf'] if q['bays'] and rec['bays'] > 0 else NONE,
                              bays_note=rec['bays_note'] if q['bays'] else '', **fields(q['text'], rec, w2), bands=bands))
        for w in W[f]:
            ids = used.get((w['block_id'], w['edge']), [])
            w['status'], w['zone_ids'] = ('observed', ids) if ids else ('placeholder', [])
        assert not seen or zones, where
        count['observed' if seen else 'placeholder'] += 1
        faces.append(dict(face=f, status='observed' if seen else 'placeholder', face_conf=rec['face_conf'] if seen else NONE, source=rec['source'], source_note=rec['source_note'],
                          floors_visible=rec['floors_visible'], floors_visible_conf=rec['floors_visible_conf'], floors_note=rec['floors_note'], note=rec['note'], zones=zones, walls=W[f]))
    buildings.append(dict(code=code, name=fb['name'], faces=faces,
                          rooftops=[dict(block_id=k['block_id'], status='placeholder') for k in b.get('blocks', []) if k['supported_by'] and k['mass_status'] == 'include']))
allw = [w for b in buildings for f in b['faces'] for w in f['walls']]
meta = dict(version='draft-1', updated='2026-12-11', sources='facades.json(관측) + campus_local.json(blocks[] 외곽선의 변). 2026-12-11 사용자 제공 거리뷰 1~4로 흥학관 W, 호천관 S, 누리관 S·W, 배양관 N·W의 벽 연결을 더함',
            unknown='숫자 -1, 빈 문자열, conf "미확보"는 관측하지 못한 값. status "placeholder"인 면과 벽에는 관측값이 없으며 다른 면의 값을 복사하지 말 것',
            dimensions='창 크기, 간격, 깊이, 색상값은 사진에서 재지 않아 넣지 않음',
            edge='edge i = blocks[].footprint의 i번째 점에서 i+1번째 점까지(0부터). 좌표를 함께 적어 외곽선이 바뀌면 검사에서 걸리게 함. 원통은 edge -1',
            faces_observed=count['observed'], faces_placeholder=count['placeholder'],
            walls_observed=sum(w['status'] == 'observed' for w in allw), walls_placeholder=sum(w['status'] == 'placeholder' for w in allw))
json.dump(dict(meta=meta, buildings=buildings), open(f'{root}/facade_rules.json', 'w', encoding='utf-8', newline='\n'), ensure_ascii=False, indent=1)
print(meta['faces_observed'], 'observed faces,', meta['faces_placeholder'], 'placeholder;', meta['walls_observed'], 'observed walls,', meta['walls_placeholder'], 'placeholder walls')
