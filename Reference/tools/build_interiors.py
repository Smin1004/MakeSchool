"""Write Reference/interiors.json and interiors.md: what public sources say about each building's floors (input for P6).

usage (from repo root): python -I -X utf8 Reference/tools/build_interiors.py Reference

Facts come from the school's own campus map (official_campus_map.json) and its public facility pages (read 2026-12-04, text only).
Floor heights and core positions derived from the exterior data are estimates and kept in separate fields. No sizes are made up.
"""
import sys, json, re

root = sys.argv[1]
MAP = json.load(open(f'{root}/official_campus_map.json', encoding='utf-8'))
LOCAL = {b['code']: b for b in json.load(open(f'{root}/campus_local.json', encoding='utf-8'))['buildings']}
CODE = {'흥학관': 'B01_Heunghak', '호천관': 'B02_Hocheon', '세종관': 'B03_Sejong', '서일관': 'B04_Seoil', '지덕관': 'B05_Jideok', '누리관': 'B06_Nuri',
        '도서관': 'B07_Library', '배양관': 'B08_Baeyang', '학생회관': 'B09_Club'}
DIR_SRC = '서일대학교 캠퍼스맵 층별 안내 (https://www.seoil.ac.kr/campusMap/seoil/4/view.do, official_campus_map.json)'
PAGE = 'https://www.seoil.ac.kr/seoil/{}/subview.do'
FACT = '확정 (학교 공개 페이지, 2026-12-04 확인)'

# Facts from the facility pages: (building, floor, name, note, page)
PAGES = [
    ('호천관', '4', '학생상담센터', '403호. 개인상담실, 집단상담실', 581), ('호천관', '2', '인권센터', '206B호. 개인상담실', 581), ('호천관', '2', '보건실', '203호', 582),
    ('호천관', '1', '학생지원서비스센터(DO 드림)', '상담, 데스크탑 학습공간, 태블릿 대여', 583), ('호천관', '1', '학생지원서비스센터(UP 드림)', '휴게 공간', 586),
    ('호천관', '7', '휴게 공간', '콘센트 있는 휴식·스터디 공간', 586), ('호천관', '8', '휴게 공간', '콘센트 있는 휴식·스터디 공간', 586),
    ('호천관', '9', '휴게 공간', '콘센트 있는 휴식·스터디 공간', 586), ('호천관', '10', '휴게 공간', '콘센트 있는 휴식·스터디 공간', 586),
    ('도서관', '1', '서일어울림라운지', '비교과 강의실, 오픈 상담실, 자율 스터디 공간', 583), ('도서관', '2', '서일어울림라운지 스터디룸', '', 583),
    ('도서관', '1', '도서자동반납기', '1층 로비, 24시간', 580), ('도서관', '1', '프린터', '데스크탑과 프린터', 587),
    ('도서관', '9', '자유열람실', '06:00~23:00, 시험기간 24시간', 580), ('도서관', '9', '정보검색실', '컴퓨터 검색', 580),
    ('도서관', '10', '도서자동대출반납기', '제1자료열람실 안', 580), ('도서관', '11', '대출반납카운터', '제2자료열람실 안', 580), ('도서관', '12', '영상정보실', 'DVD·비디오 상영', 580),
    ('흥학관', '1', '서일라운지(IT 라운지)', '데스크탑 12대, VR부스 5대', 584), ('흥학관', '1', '서일스퀘어', '기증도서 열람 가능한 휴게 공간', 586),
    ('흥학관', '2', 'CAFÉ ING', '야외 테이블과 의자', 585), ('흥학관', '2', 'ATM', '', 587),
    ('배양관', '1', '서일대학교 일자리 카페', '개인학습공간, 단체 테이블', 583), ('배양관', '1', '프린터', '데스크탑과 프린터', 587),
    ('배양관', 'B2', '편의점(이마트24)', '층별 안내에는 B2가 예다움홀(상층)만 적혀 있음', 585), ('배양관', '2', '배달존', '전자레인지', 586),
    ('배양관', '3', '휴게실', '', 586), ('배양관', '4', '여학생 휴게실', '', 586), ('배양관', '5', '휴게실', '', 586), ('배양관', '6', '휴게실', '', 586),
    ('누리관', '2', '학생 테라스 ATM', '', 587), ('세종관', 'B1', '서일피트니스센터', '운동기구, 탈의 시설', 588), ('학생회관', 'B2', '실내체육관', '샤워시설. 페이지 이름은 "동아리관 B2"', 588),
]
LOBBY = ['호천관', '흥학관', '세종관', '서일관', '지덕관', '배양관', '누리관', '도서관']   # page 587: phone chargers in each building's 1F lobby
OUTDOOR = {('호천관', '5'): '옥외정원', ('배양관', '7'): '하늘공원', ('배양관', '5'): '야외휴게실'}


def split_items(t):
    out, depth, cur = [], 0, ''
    for ch in t:
        depth += (ch == '(') - (ch == ')')
        if ch == ',' and depth == 0:
            out.append(cur.strip())
            cur = ''
        else:
            cur += ch
    return [x for x in out + [cur.strip()] if x]


def kind(n):
    for k, w in (('주차', ('주차장',)), ('강의', ('강의실', '어학실', '세미나실', '시청각실')), ('실습', ('실습', '컴퓨터실')), ('학과', ('학과', '과(', '과,')),
                 ('도서관', ('열람실', '정보검색', '대출', '반납')), ('홀', ('홀',)), ('편의·휴게', ('카페', 'CAFÉ', '라운지', '스퀘어', '휴게', '식당', 'ATM', '프린터', '편의점', '배달', '스터디', '테라스', '정원', '공원', '마당')),
                 ('체육', ('체육', '헬스', '피트니스'))):
        if any(x in n for x in w):
            return k
    return '행정·기타'


def floor_key(f):
    return -int(f[1:]) if f.startswith('B') else int(f)


def levels(b):
    """Floor bottoms: 1F from the exterior data, others by dividing the observed heights evenly (estimate)."""
    if not b.get('blocks'):
        return {}
    main = next(k for k in b['blocks'] if k['kind'] == 'main')
    g, fh, bh = main['ground_floor_y'], main['floor_height_m'], b['basement_floor_height_m']
    return {**{str(n): round(g + (n - 1) * fh, 1) for n in range(1, b['floors_above'] + 1)}, **{f'B{n}': round(g - n * bh, 1) for n in range(1, b['floors_below'] + 1)}}


def cores(b):
    out = []
    for k in b.get('blocks', []):
        if k['mass_status'] != 'include':
            continue
        if k['shape'] == 'cylinder' and not k['supported_by']:
            out.append(dict(kind='계단 타워', x=k['center']['x'], z=k['center']['z'], conf=k['kind_conf'], note='지면에서 지붕까지 이어진 원통'))
        elif (k['kind'] == 'stair_core' or (k['kind'] == 'rooftop' and k['supported_by'])) and k['shape'] != 'ring' and not k.get('roof'):
            c = k.get('center') or {}
            out.append(dict(kind='옥탑(계단실·승강기 기계실·설비 중 미확인)', x=c.get('x', -1), z=c.get('z', -1),
                            conf='추정 (외관의 옥탑 블록 ' + k['block_id'] + '. 아래로 계단·승강기 코어가 이어진다는 것은 추정)', note=k.get('note', '')))
    return out


GRADE = {}
REQ_COMMON = ['각 층 피난안내도 사진(층마다 1장)', '1층 로비와 주출입구 안쪽 사진', '계단과 승강기 위치(피난안내도로 대신 가능)']
REQ_EXTRA = {'B01_Heunghak': ['B2 다목적홀·박물관과 서쪽 차량 출구의 관계(층 레벨)', '2층과 운동장 잔디마당 연결 부분'],
             'B02_Hocheon': ['아고라홀(7~8층) 내부', 'B1 지하주차장 램프 쪽'], 'B07_Library': ['원통 계단 타워 안쪽', '열람실 층(9~12층) 하나', '북측 원통 출입구층이 1층인지, 서쪽 광장 출입구가 몇 층인지(층 안내판이나 승강기 표시)'],
             'B08_Baeyang': ['예다움홀(B3~B2) 내부', '중앙 파빌리온 7층 가람실·하늘공원'], 'B09_Club': ['B2 실내체육관과 1층 주차장 출입 레벨'],
             'B11_Kindergarten': ['어린이집 외부인 출입이 제한될 수 있어 촬영 가능 여부부터 확인']}
buildings, md = [], []
for name, code in list(CODE.items()) + [('부설어린이집', 'B11_Kindergarten')]:
    m = MAP['buildings'].get(name, {})
    b = LOCAL[code]
    lv = levels(b)
    floors = {}
    for f, t in (m.get('directory') or {}).items():
        floors[f] = dict(floor=f, level_y=lv.get(f, -1), level_conf='추정 (관측 높이를 층수로 균등 분할)' if f in lv else '미확보',
                         facilities=[dict(name=x, kind=kind(x), room='', source=DIR_SRC, conf='확정 (학교 층별 안내 원문)') for x in split_items(t)],
                         outdoor=OUTDOOR.get((name, f), ''), lobby=name in LOBBY and f == '1')
    for bn, f, n, note, pg in PAGES:
        if bn != name:
            continue
        fl = floors.setdefault(f, dict(floor=f, level_y=lv.get(f, -1), level_conf='추정 (관측 높이를 층수로 균등 분할)' if f in lv else '미확보', facilities=[], outdoor='', lobby=False))
        room = re.match(r'(\w+호)', note)
        fl['facilities'].append(dict(name=n, kind=kind(n), room=room.group(1) if room else '', note=note, source=PAGE.format(pg), conf=FACT))
    fls = [floors[f] for f in sorted(floors, key=floor_key)]
    for fl in fls:
        fl.setdefault('note', '1층 로비 확정(각 건물 1층 로비에 무인 충전기, 학교 편의시설 페이지)' if fl['lobby'] else '')
    ent = [dict(x=e['x'], z=e['z'], ground_y=e.get('ground_y', -1), level_note=e.get('note', ''), status=e.get('status', ''), source=e['source'], conf=e['conf']) for e in b.get('entrances', [])]
    known = len(fls)
    total = (b['floors_above'] or 0) + (b['floors_below'] or 0)
    grade = 'B' if known and known >= total else 'C'
    basis = (f'층별 안내로 {known}/{total}개 층 구성을 앎. 평면도·사진이 없어 A는 불가' if grade == 'B' else '층별 안내가 없음. 1층 로비와 출입구만')
    buildings.append(dict(code=code, name=name, floors_above=b['floors_above'], floors_below=b['floors_below'], floors_known=known, floors=fls,
                          entrances=ent, cores=cores(b), elevators=[], elevators_conf='미확보 (공개 자료에 승강기 위치 없음)',
                          corridor_width_m=-1, room_size_conf='미확보 (치수 자료 없음, 지어내지 않음)',
                          grade=grade, grade_basis=basis, user_requests=REQ_COMMON + REQ_EXTRA.get(code, [])))
meta = dict(updated='2026-12-04', purpose='P6 내부 B·C 등급 구현용. 공개 자료로 확인된 사실만',
            sources=[DIR_SRC] + [PAGE.format(p) + ' (텍스트만 기록, 사진 저장 안 함)' for p in (580, 581, 582, 583, 584, 585, 586, 587, 588)],
            unknown='숫자 -1, 빈 문자열 = 미확보. level_y는 추정. cores는 외관 옥탑에서 본 추정',
            grades='A: 평면도나 사진이 있는 층 / B: 층 구성만 아는 층(복도·계단·로비 구조, 실은 닫힌 문) / C: 1층 로비와 출입구만 (Docs/PLAN.md P6)',
            kind_note='kind는 실 이름의 낱말로 나눈 분류(학과, 강의, 실습, 행정·기타 등). 학과 이름 뒤 "(학과사무실)"이 앞의 여러 학과에 걸리는지는 원문만으로 알 수 없어 원문 그대로 둠')
json.dump(dict(meta=meta, buildings=buildings), open(f'{root}/interiors.json', 'w', encoding='utf-8', newline='\n'), ensure_ascii=False, indent=1)

md += ['# 내부 공개 자료 (P6)', '', '`interiors.json`과 같은 내용입니다. `tools/build_interiors.py`가 만듭니다. 층 구성은 학교 캠퍼스맵 층별 안내, 실 번호·편의시설은 학교 공개 페이지(2026-12-04, 텍스트만)에서 왔습니다. 층 높이(Y)와 코어 위치는 외관 데이터에서 본 **추정**입니다. 복도 폭과 실 크기는 자료가 없어 **미확보**입니다.', '',
       '## 건물별 요약', '', '| 건물 | 확보 층 / 전체 | 제안 등급 | 근거 |', '|---|---|---|---|']
for b in buildings:
    md.append(f"| {b['name']} | {b['floors_known']} / {(b['floors_above'] or 0) + (b['floors_below'] or 0)} | **{b['grade']}** | {b['grade_basis']} |")
md += ['', '## 사용자 요청 목록 (현장 촬영, 브레인이 판단)', '', '공통: ' + ', '.join(REQ_COMMON) + '.', '']
for code, r in REQ_EXTRA.items():
    md.append(f"- {next(b['name'] for b in buildings if b['code'] == code)}: " + ', '.join(r))
for b in buildings:
    md += ['', f"## {b['name']} (`{b['code']}`)", '', '| 층 | 바닥 Y (추정) | 시설 (원문) | 공개 페이지 |', '|---|---|---|---|']
    for fl in reversed(b['floors']):
        d = ', '.join(f['name'] for f in fl['facilities'] if f['source'] == DIR_SRC)
        p = ', '.join(f['name'] + (f" {f['room']}" if f['room'] else '') for f in fl['facilities'] if f['source'] != DIR_SRC)
        extra = ' · '.join(x for x in ('로비' if fl['lobby'] else '', f"옥외: {fl['outdoor']}" if fl['outdoor'] else '') if x)
        md.append(f"| {fl['floor']} | {fl['level_y'] if fl['level_y'] != -1 else '–'} | {d}{' (' + extra + ')' if extra else ''} | {p} |")
    if b['entrances']:
        md += ['', '출입구: ' + '; '.join(f"({e['x']}, {e['z']}) {e['level_note'] or e['status']} [{e['conf']}]" for e in b['entrances'])]
    if b['cores']:
        md += ['', '코어 단서(추정): ' + '; '.join(f"{c['kind']} ({c['x']}, {c['z']})" for c in b['cores'])]
open(f'{root}/interiors.md', 'w', encoding='utf-8', newline='\n').write('\n'.join(md) + '\n')
for b in buildings:
    print(b['code'], b['floors_known'], b['grade'], len(b['cores']))
