# VWorld 3D 측정 도구 (P0 보강 A1/A5)

> **기록용입니다. 다시 실행하지 마세요.** VWorld 약관을 고려해 자동 수집은 2026-12-02 한 번으로 끝냈습니다(브레인 지시). 필요한 수치는 이미 `Reference/vworld_measurements.json`에 있습니다. `grid_analyze.py`와 `assemble_vw.py`는 이미 받은 스크래치 결과를 오프라인으로 다시 정리할 때만 씁니다.

`map.vworld.kr` 공개 웹 3D 화면을 헤드리스 Edge로 열어, 화면의 Cesium 엔진으로 높이를 읽는 스크립트입니다. API 키는 쓰지 않습니다.

**출력 관리**
- 출력(밀집 격자)은 VWorld 약관 제19조 6항 때문에 **리포지토리 밖(스크래치)**에만 둡니다.
- 추출한 수치만 `assemble_vw.py`로 `Reference/vworld_measurements.json`에 기록합니다.

**실행 순서**: 아래 명령은 출력 폴더 안에서 실행합니다.

1. 건물별 통계(검증점 포함)를 뽑습니다.

```powershell
node vw_cdp2.mjs out_bld.json payload_bld.js
```

2. 캠퍼스 1.5 m 격자를 받습니다. 약 25분 걸립니다.

```powershell
node vw_cdp2.mjs vw_grid.json payload_grid.js
```

3. 블록 분할과 외곽선 추적을 합니다. `sel.json`은 코드별 블록 id 목록이며, 2단계 출력의 블록 id를 보고 고릅니다.

```powershell
python grid_analyze.py vw_grid.json ../../campus_local.json grid_stats.json sel.json
```

4. 추출한 수치를 리포지토리 파일로 정리합니다. `vw_full.json`은 2 m 지형 격자로, 단면용입니다.

```powershell
python assemble_vw.py grid_stats_outlines.json grid_stats.json vw_apt.json vw_full.json ../../vworld_measurements.json
```

5. **(2026-12-03 추가)** 옥탑 아래 매스를 채우고 `supported_by`를 넣고, `outlines.py`로 외곽선을 정리합니다(numpy 필요). 4단계를 다시 돌리면 이 단계도 반드시 다시 돌려야 합니다. 4단계 출력에는 결함과 정정 전 문구가 그대로 남아 있습니다.

```powershell
python rebuild_blocks.py vw_grid.json block_selection.json ../../vworld_measurements.json
```

- `outline_settings.json`은 건물별로 고른 축과 조정값입니다. 지우면 약 8.5분 동안 다시 고릅니다.
- `fit_shapes.py`와 `fit_pavilion.py`가 `outline_shapes.json`을 만듭니다(항공사진에서 확인한 곧은 벽과 파빌리온, 이미 받은 자료만 사용). 5단계는 이 파일을 읽습니다.
- `polish.py`가 지정한 블록의 짧은 변을 정리합니다. 이 때문에 5단계 전체가 약 2.5분 걸립니다.
- `outlines.py`를 같은 폴더에서 불러오므로 이 단계는 `python -I` 없이 실행합니다.
- `vw_grid.json`은 리포지토리 밖(스크래치)에만 있습니다. 없어지면 5단계를 재현할 수 없습니다. 결과는 `vworld_measurements.json`에 남아 있습니다.

**측정값 검증**
- 헤드리스 실행이 가끔 모든 점을 57~59 m 평면으로 잘못 반환합니다.
- 그래서 `vw_cdp2.mjs`가 정문 검증점이 45 m 미만인지 확인하고, 아니면 페이지를 다시 열어 최대 4회 재시도합니다.
