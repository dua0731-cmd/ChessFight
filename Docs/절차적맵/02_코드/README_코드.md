# 코드 안내

Blender 5.3의 파이썬 스크립트입니다. **참고 구현**으로 보세요. JY의 PC에서 그림을 만드는 데 쓴 것이고, 게임(Unity)에 들어간 코드는 없습니다.

- 원래 자리는 `C:\cf-art\blender\…` 와 `C:\cf-art\tools\…` 입니다. 이 폴더의 `blender`를 그 자리에 두면 스크립트끼리 부르는 경로는 그대로 맞습니다.
- 몇 줄은 `C:\cf-art\…` 절대 경로를 씁니다(모델 폴더, 기준 그림, 무료 재질, 칠 텍스처). 모델과 텍스처 파일은 이 묶음에 없으므로, 그대로 돌리면 "파일 없음"에서 멈춥니다. 읽고 구조를 가져다 쓰는 용도입니다.
- 실행 방식: `blender.exe -b --factory-startup --python <스크립트> -- <인자>` (창 없이).

## blender/rampart: 룩 성벽길

| 파일 | 하는 일 | 상태 |
|---|---|---|
| `rr_layout.py` | **맵의 숫자 한 곳.** 빌더 C#의 숫자를 옮긴 것: 성벽 선, 높이, 탑, 문, 사다리, 간격. `shapes()`가 회색 상자 목록을 돌려주고, 상자마다 종류(`wall`, `ground`, `device`, `way`, `figure`)가 붙어 있음. Blender 없이도 불러올 수 있음 | 씀. 새 맵에서 가장 먼저 흉내 낼 것 |
| `rr_blockout.py` | 그 숫자로 Blender에 회색 상자를 세우고 정해진 카메라로 찍음 (정밀 컨셉의 밑그림) | 씀 |
| `rr_scene.py` | **씬 조립 규칙.** 모델 폴더를 받아 방향·크기·색을 맞추고(`prepare`, `tone`, `thin`), 숫자대로 성벽·탑·문·사다리·기중기·식물·바닥·깃발을 놓음. 모델이 없으면 규칙으로 대신 지음 | 씀. 성벽 부분은 `--walls stone`(6번)이 최신, `--walls tex`는 5번(퇴짜) |
| `rr_stonewall.py` | **6번: 돌 배열을 식으로.** 띠·칸·돌을 성벽 전체에 한 번에 깔고(`bands`, `joints`, `pattern`), 돌 하나의 굴곡과 마스크를 식으로 계산(`field`). `mesh`는 실제 굴곡이 있는 면, `flat_mesh`는 평평한 면 + 노멀·마스크 그림(게임 방식). `material`은 돌별 밝기, 모서리, 틈, 밝기 조각과 칠 레이어 | 최신. JY 판정 전 |
| `rr_stonewall_test.py` | 벽 시험 씬에서 Tripo 칸 양옆에 6번 벽을 세워 같은 빛으로 비교. `flat=1`이면 오른쪽을 평평한 면으로 | 씀 |
| `rr_texwall.py` | 성벽 면: 재질의 높이 맵을 읽어 돌 줄과 돌을 알아내고(`analyse`), 타일을 실제 굴곡이 있는 조각으로 만들고(`tile_mesh`), 우리 돌색과 돌별 밝기를 주고(`material`), 구간을 세움(`build`). 성가퀴 놓기(`parapet_run`) | 5번 시도. 굴곡·그늘·칠을 내는 법은 쓸 만함. 타일 재질 자체는 퇴짜 |
| `rr_texwall_test.py`, `rr_modwall_test.py` | 벽 시험 씬을 그대로 열어 같은 빛에서 새 벽을 찍는 비교용 | 씀 |
| `rr_models_preview.py` | 모델 폴더의 크기, 삼각형 수, 다섯 방향 미리보기 | 씀 |
| `concept_same_sheet.py`, `concept_assets2.py` | 정밀 컨셉과 애셋 기준 그림을 뽑는 문구와 참조 구성 | 씀 |
| `match_tone.py`, `style_stats.py`, `shade_tint.py`, `edge_check.py` | 그림의 색을 기준 시트에 맞추고, 밝기·채도·그늘 색·윤곽 일치를 숫자로 잼 | 씀 |
| `버린-방식/rr_masonry.py` | 3번: 돌을 하나씩 떼어 쌓기. 줄 높이와 엇갈림을 정하는 규칙은 참고할 만함 | 버림 |
| `버린-방식/rr_walltex.py`, `rr_wallform.py` | 4번: 코드로 직접 그린 텍스처와 단면을 밀어 만든 형태 | 버림 ("끔찍하게 구려") |

## blender (최상위): 11-26 벽 시험

| 파일 | 하는 일 |
|---|---|
| `modkit.py` | **AI 모듈을 치수에 맞춰 잇는 규칙.** Tripo 모듈 4종의 방향을 모양에서 찾고, 공통 격자로 크기를 맞추고(축마다 12%까지만), 끝을 평면으로 자르고 막고, 이음마다 기둥을 세워 벽으로 이음. 잔 구멍 메우기, 처마 하나를 모든 칸에 돌리기, 색을 한 톤으로 맞추기 |
| `study/modules_corner.py` | 벽 시험 씬 (목표 그림을 만든 것). 최종 설정은 `--paint <칠 폴더> --paint_n 0.85 --paint_r 0.4` |
| `paintlayer.py`, `paintmesh.py`, `paintdabs.py`, `paint_presets.py` | 붓 자국 레이어: 자국 하나의 배열에서 색·노멀·거칠기를 함께 만들고, 메시의 면을 자국 단위로 평평하게 묶음 |
| `common.py`, `kit2_greens.py` | 씬 초기화, 카메라, 해, 렌더 / 게임의 폰을 불러오는 함수 |
| `walls/modules.md`, `assembly_report.md`, `generation_report.md` | 모듈 설계(높이·깊이 표), 조립 보고, 생성 보고 |

## blender/proc: 사양 하나로 방 짓기

`build_room.py -- --spec specs/banquet.json …` 로 방 하나가 5초에 나옵니다. `pg_room.py`가 문법(홀 → 벽 칸 = 기둥 + 개구부 → 먼 벽 → 바닥 → 탁자 → 조명), `pg_arch.py`가 벽 조각, `pg_core.py`가 기본 형태입니다. **형태를 코드로 직접 빚은 것이라 결과물로는 퇴짜를 맞았습니다.** 숫자만 바꿔 다른 방이 나오는 구조만 참고하세요. `pg_render.py`, `pg_mats.py`는 다른 스크립트가 렌더와 하늘에 씁니다.

## tools

`sheet.ps1`(그림 여러 장을 설명과 함께 한 장으로), `measure.py`(그림 통계), `codeximg.py`(Codex의 그림 기능을 불러 그림을 뽑음: ChatGPT 구독 로그인을 쓰고 키는 들어 있지 않음).
