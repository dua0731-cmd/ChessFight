# 최소 · 권장 사양 제안 (R1052 · 2026-12-09)

사용자 12-09: "최소 사양 넉넉하게 해서 제시해 봐". 12-09 빌드 시험 PC 11대의 측정값([빌드 시험 12-09](../Network/BUILD_TEST_2026-12-09.md) §2 · §5)을 바탕으로 한 **제안**이다. 아직 정한 것이 아니며, 사용자가 고르면 Steam 상점 페이지의 시스템 요구 사항 칸에 그대로 쓴다.

"넉넉하게" = 시험에서 **겨우 돌아간 PC가 아니라, 무거운 판에서도 편히 돈 PC보다 한 칸 위**를 최소로 둔다. 최소 사양 PC가 가장 무거운 판(폰 러쉬 10명 · 대연회장)에서 60 fps 안팎을 지키는 것이 목표.

## 1. 근거 — 12-09 시험 PC

폰 러쉬는 10명 판(1판 · 3판) 전체 평균 fps · 0.1초 넘은 프레임 수, 소드 파이트는 8명(4 대 4) 판. 메모리 · 스레드 · 그래픽 메모리는 각 PC의 Player.log(성능 점수 줄 · Direct3D 줄).

| 그래픽 카드 | 그래픽 메모리 | CPU 스레드 | 메모리 | 폰 러쉬 1판 · 3판 | 소드 파이트 | 판정 |
|---|---|---|---|---|---|---|
| RTX 4080 | 16 GB | 32 | 64 GB | 114 · 112 fps | 316 fps | 넉넉함 |
| RTX 5070 Ti (2대) | 16 GB | 8 · 32 | 64 GB | 156 · 137 / 101 · 90 fps | — | 넉넉함 |
| RX 9070 XT | 16 GB | 20 | 32 GB | — · 93 fps(물리 담당) | — | 넉넉함 |
| RTX 5060 Ti | 16 GB | 32 | 32 GB | 94 · 100 fps(물리 담당) | 117 fps(물리 담당) | 넉넉함 |
| RTX 3060 Ti | 8 GB | 20 | 32 GB | 108 · 99 fps | 243 fps | 넉넉함 |
| RTX 5060 | 8 GB | 12 | 16 GB | 95 · 86 fps | 321 fps | 넉넉함 |
| RTX 2070 SUPER | 8 GB | 8 | 32 GB | 80 · 73 fps | 207 fps | 편함 |
| RTX 3050 Ti 노트북 | 4 GB | 20 | 32 GB | 70 · 70 fps | 117 fps | 됨(60 위) |
| GTX 1650 | 4 GB | 12 | 16 GB | 70 · 62 fps | 193 fps | **겨우**(3판 62) |
| Intel Iris Xe(내장) | 공유 8 GB | 8 | 16 GB | **19 fps · 0.1초 넘음 160번** | 49 fps · 30번 | **못 함** |

- 모든 외장 그래픽 PC는 Direct3D 12로 돌았다. 내장 그래픽(Iris Xe) PC만 Direct3D 11(기능 수준 11.1)로 떨어졌다.
- 폰 러쉬가 소드 파이트보다 훨씬 무겁다(같은 GTX 1650이 70 대 193 fps). 사양은 **폰 러쉬 10명 판**으로 정한다.
- 물리 담당(물리 계산을 맡는 PC)은 방에서 성능 점수가 가장 높은 PC가 자동으로 맡는다. 그래서 물리 담당용 사양을 따로 두지 않는다. 다만 약한 PC끼리만 모인 방은 그중 하나가 맡는다(아래 §4).
- 메모리는 시험 PC가 모두 16 GB 이상이었다 — 8 GB는 측정한 적이 없다.

## 2. 제안 — 최소

| 항목 | 최소 |
|---|---|
| 운영체제 | Windows 10 64비트(21H1 이상) · Windows 11 |
| 프로세서 | 6코어 12스레드 — Intel Core i5-10400 / AMD Ryzen 5 3600 급 이상 |
| 메모리 | 16 GB RAM |
| 그래픽 | NVIDIA GeForce GTX 1660 SUPER / RTX 3050 · AMD Radeon RX 5600 XT · Intel Arc A580 급 이상, 그래픽 메모리 6 GB 이상 |
| DirectX | 12 |
| 네트워크 | 광대역 인터넷 연결(온라인 전용) |
| 저장 공간 | 빌드 크기 × 2(정할 때 실제 빌드로 잼), SSD 권장 |
| 참고 | 내장 그래픽은 지원하지 않습니다. 노트북은 외장 그래픽으로 실행해야 합니다. |

왜 이 칸인가:
- 그래픽 — 시험의 바닥 GTX 1650(4 GB)은 3판에서 62 fps로 60에 붙어 있었다. 넉넉하게 그보다 한 칸 위(대략 1.5배 빠른 급)를 최소로 둔다. 노트북 RTX 3050 Ti(4 GB)가 70 fps였으니 데스크톱 RTX 3050(8 GB)은 여유가 있다고 본다(추정, 측정 안 함).
- 프로세서 — 시험 PC는 모두 8스레드 이상이었고, 가장 약한 쪽(노트북 8스레드)도 프로세서 몫의 성능 점수는 크게 처지지 않았다. 물리 담당을 맡을 수도 있으니 6코어로 넉넉하게.
- 메모리 — 16 GB에서 문제가 없었다. 8 GB는 재 본 적이 없으니 넣지 않는다.
- 저장 공간 — 빌드 크기를 이번에 재지 않았다. 정할 때 실제 빌드 폴더 크기로 채운다.

## 3. 제안 — 권장

| 항목 | 권장 |
|---|---|
| 운영체제 | Windows 10 · 11 64비트 |
| 프로세서 | 8코어 16스레드 — Intel Core i7-10700 / AMD Ryzen 7 3700X 급 이상 |
| 메모리 | 16 GB RAM 이상(32 GB면 넉넉함) |
| 그래픽 | NVIDIA GeForce RTX 3060 / RTX 2070 SUPER · AMD Radeon RX 6600 XT 급 이상, 그래픽 메모리 8 GB 이상 |
| DirectX | 12 |
| 네트워크 | 광대역 인터넷 연결 |
| 저장 공간 | 최소와 같음, SSD |

- RTX 2070 SUPER(80 · 73 fps)와 RTX 3060 Ti(108 · 99 fps) 사이 — 대연회장 같은 무거운 곳에서도 60 아래로 안 떨어지는 칸.

## 4. 아직 모르는 것 · 더 재 볼 것

- 8 GB 메모리 PC, 4코어 프로세서, GTX 1050 Ti 같은 더 낮은 외장 그래픽 — 시험에 없었다.
- AMD 내장 그래픽(Radeon 780M 등) — Iris Xe보다 빠르지만 재 본 적 없다.
- 하드디스크(HDD)에서의 불러오기 시간.
- 폰 러쉬 6 대 6(12명) 판 — 12-09는 10명이 가장 많았다.
- 약한 PC끼리만 모인 방의 물리 담당 몫 — 12-09에서는 물리 담당 몫이 fps로 드러나지 않았다(mao 94 ↔ 같은 급 jiseong0923 95).

## 5. Steam 상점에 넣을 글(영문 초안)

Minimum: OS Windows 10 64-bit (21H1 or later) / Windows 11 · Processor 6-core / 12-thread, Intel Core i5-10400 / AMD Ryzen 5 3600 or better · Memory 16 GB RAM · Graphics NVIDIA GeForce GTX 1660 SUPER / RTX 3050, AMD Radeon RX 5600 XT, Intel Arc A580 or better, 6 GB VRAM · DirectX Version 12 · Network Broadband Internet connection · Storage (build size × 2), SSD recommended · Additional Notes: Integrated graphics are not supported; laptops must run the game on their dedicated GPU.

Recommended: Processor 8-core / 16-thread, Intel Core i7-10700 / AMD Ryzen 7 3700X or better · Memory 16 GB RAM · Graphics NVIDIA GeForce RTX 3060 / RTX 2070 SUPER, AMD Radeon RX 6600 XT or better, 8 GB VRAM · DirectX Version 12 · Storage SSD.

## 6. 사용자가 정할 것

1. 이 최소 · 권장 칸으로 갈지(더 낮추면 GTX 1650 4 GB가 최소 — 시험에서 겨우 60).
2. 내장 그래픽을 막을지, 아니면 품질을 자동으로 낮춰 받아 줄지(빌드 시험 12-09 §5-4) — 지금 제안은 "지원 안 함".

**사용자 답(12-10):** "이거보다 더 낮춰서 가능하게 한 번 최적화를 할거야 작업은 ㄴ" — 최적화한 뒤 최소 사양을 더 낮춰 다시 잰다(지금은 작업 안 함). 위 칸은 최적화 전 기준이고, 내장 그래픽을 막을지(2)는 최적화 뒤에 다시 본다.
