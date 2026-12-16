# PROGRESS — 인수인계

## 현재 단계
**1-3 Unity 파우치 완료** (C# 내장 엔진 + 화면 4~6번, EditMode 25개 통과, 오프라인 플레이 확인). 다음은 1-2 학습 콘텐츠(클라우드) 또는 1-4 각형·원통형

## 빌드 로드맵 (Windows → Android → WebGL)

| 단계 | 내용 | 프롬프트 | 환경 | 상태 |
|---|---|---|---|---|
| 0 | 설계 (V모델 1~4 + 플랫폼) | — | 클라우드 | 완료 |
| 1-1 | Python 엔진(파우치) + 계산표 + 골든 벡터 | 02_engine | 클라우드 | 완료 (IT-8 2C 미달, 아래 참고) |
| 1-2 | 학습 콘텐츠 | 03_content | 클라우드 | 대기 |
| 1-3 | Unity 파우치 (오프라인 엔진, 가로 UI, 마우스, 모바일 구조 대비) | 04_unity_pc | 집 PC | 완료 (스크린샷 `docs/screenshots/`) |
| 1-4 | 각형 → 원통형 | 05_formats | 클라우드 → PC | 대기 |
| 1-5 | **Windows 최종 테스트 + zip 빌드** | 06_test_windows | 집 PC | 대기 |
| 2 | **Android APK** (세로 UI, 터치, URP_Mobile) | 07_android | 집 PC | 대기 |
| 3 | **WebGL** (아이폰 지인용, 호스팅) | 08_webgl | 집 PC | 대기 |
| 4 | 기기별 최종 테스트 + `docs/INSTALL_GUIDE.md` | 09_release | 집 PC | 대기 |

## 완료
- 2026-12-14 설정 파일: CLAUDE.md, .claude/settings.json(자동 git pull), .gitignore, PC 세팅 문서, prompts
- 2026-12-14 설계 1~4: docs/design/01~04, docs/api.md
- 2026-12-14 모바일 대응 반영: 오프라인 내장 엔진 구조(Python = 기준 구현·계산표 생성, Unity = C# 이식 + 계산표 보간), 05_platform.md(반응형·입력·URP 프로필·배포), 세 형식 범위, prompts 05~09 추가 (05_test → 06_test_windows로 이름 변경)

- 2026-12-14 Python 엔진(파우치): `sim/`(core·process 12공정·perf·api·tools), 계산표 `sim/data/tables/perf_table_v1`(DFN, 18,000점, 8.9 MB, 생성 53분), 골든 벡터 62세트, `docs/models.md`, `content/sources.json`(15개)

- 2026-12-14 집 PC 세팅: git 연결(main 추적), Unity 6000.7.0f1로 `unity/BatteryFactory` 생성(명령줄, 빈 프로젝트), 패키지 추가(URP 17.7.0, Input System 6.7.0 + 새 입력 방식만 사용, Newtonsoft Json 3.2.1, Test Framework 1.9.0, MCP for Unity), `sync_unity_data`를 Python 3.15로 실행해 SimData 6개 동기화

- 2026-12-14 MCP for Unity 10.3.0 연결: uv 설치, `.mcp.json`(HTTP `127.0.0.1:8080/mcp`), 에디터 열 때 서버 자동 시작 켬
- 2026-12-14 C# 내장 엔진 (`Assets/Scripts/Sim/`, 어셈블리 `BatteryFactory.Sim`): `ISimBackend`·`LocalSimBackend`(Resources/SimData)·`HttpSimBackend`(에디터 전용), `ProcessChainCs`(파우치 12공정, steps.json 사양·상수), `PerfTableInterpolator`(6축 다선형), `PerformanceModel`, `SimEngine`(Simulate·Preview·Compare·Steps), api.md DTO. `run_server.ps1` 추가

- 2026-12-14 Unity 화면 (`Assets/Scripts/App/`, 어셈블리 `BatteryFactory.App`)
  - 메인 메뉴: 난이도 3단계, 셀 형식(파우치만 활성, 각형·원통형 "준비 중"), 새로 시작·이어하기(PlayerPrefs 저장), 끝내기, 버전 `v0.1.0 · API · 계산표 · 오프라인`
  - 공장 라인 씬: 정사영 아이소메트릭 카메라(30°, 45°). **U자 배치** — 양극 라인(위)·음극 라인(아래) → 조립(노칭·라미스택/AZS·실링) → 활성화(아래 줄, 주액·포메이션·에이징). 기본 도형 설비 12개, 전극 시트·셀 이동 애니메이션, 믹서 회전. 설비 클릭 또는 이름표 클릭 → 조건 패널
  - 조건 패널: 슬라이더 + 단위 + 추천 범위 띠(벗어나면 노란 테두리), 초급은 추천 조건 세트 버튼. 값 변경 120 ms 뒤 `Preview` → ↑↓ + 한 줄 이유 + 신뢰도 배지, 라인 위 설비 옆에도 상위 3개 표시
  - 결과 대시보드: 방전 곡선 3개(Painter2D, 직전 결과는 점선), 성능 지표 8개(직전 대비 ↑↓%, 좋고 나쁨 색), C-rate 표, 불량 리스크 막대, 셀 설계값(중급↑), 경고, 모든 값에 신뢰도 배지 + 출처
  - 비교 탭: A(직전 제작 또는 고정) vs B(지금) 표 + 곡선 겹치기 + 바뀐 조건. 학습 탭: 콘텐츠 없으면 공정 설명 + 방향표(고급은 출처)
  - 모바일 대비: `LayoutController`(landscape/portrait USS 클래스, 세로 USS는 빈 틀), `InputRouter`(Tap·Drag·Zoom·ResetView, 마우스 구현, 터치는 `ITouchSource` 인터페이스만), `CameraController`(줌·이동 클램프, 패널 폭 빼고 라인 전체가 보이게 자동 맞춤), 버튼·슬라이더 44px
  - 렌더링: `URP_PC`(MSAA 4x, 소프트 그림자 2048, HDR, 블룸 약하게)·`URP_Mobile`(MSAA 끔, 하드 그림자 512, HDR 끔) + Quality 레벨 PC·Mobile (Standalone=PC, Android·WebGL·iPhone=Mobile). Mobile에선 후처리 끔
  - 한글: OS 글꼴(맑은 고딕)로 동적 FontAsset 생성 (글꼴 파일 배포 안 함)
  - 씬·설정은 메뉴 **BatteryFactory > 프로젝트 설정** (`Assets/Editor/ProjectSetup.cs`)로 다시 만들 수 있음

- 2026-12-14 버그 수정: 초급에서 추천 세트 버튼을 눌러도 안 보이는 조건(도전재·바인더 등)이 지워져 변화가 없던 문제 → 난이도별 조건 삭제 제거(엔진은 모든 조건을 받음), 세트 적용 시 선택 표시 + 바뀐 결과 ↑↓ 목록(성능 먼저). 화면 좌표 클릭으로 확인, EditMode 26개 통과
- 2026-12-14 **제작 과정 보기** (`docs/design/07_production_view.md` 승인·구현): 설비 12대 동작(회전·왕복·깜빡임, 조건에 따라 속도·두께·색·롤 간격·적층 수·어긋남 변화), 설비 탭 → 확대·나머지 흐리게·[전체 보기], [제작] → 연출 후 결과 공개(일시정지·1/2/4배속·건너뛰기), 보기 방식 3가지(전체 흐름 20초·공정 따라가기 36초·공정 상세), 조건 패널 [작동 과정 보기](세부 단계 반복)·"제작 때 자세히 보기" 체크, 단면 확대 그림(코팅 두께·압착 공극·적층 어긋남·함침·SEI 등), 리스크 보통 이상이면 결함 표시와 이름표 경고. 화면 속 크기·속도는 과장 표현임을 자막에 표시
- 2026-12-14 버그 수정: AZS를 고른 뒤 추천 세트를 누르면 라미·스택으로 되돌아가던 문제 → 세트 적용 시 사용자가 고른 적층 방식 유지, 공통 입력(적층 수·정렬 공차)만 옮김. EditMode 27개 통과
- 2026-12-14 05_formats 설계안 `docs/design/06_formats.md` 작성 (**승인 대기**): 각형 13공정·원통형 12공정, 새 모듈 winding·can_assembly·cell_drying, % 기반 입력, 18650·21700·VDA PHEV1·2

- 2026-12-15 **셀이 만들어지는 과정 보기** (`docs/design/08_cell_build_view.md` 승인·구현)
  - 작업물 3D 화면(`WorkpieceView`·`WorkpiecePanel`): 가루 → 슬러리 → 젖은 코팅 → 마른 전극 → 압착 → 낱장 → 스택 → 파우치 → 주액 → 충전 → 가스 빼기 → 완성 셀이 이어지며 변함. 크기·두께·적층 수·공차·결함은 제작 조건의 계산값에서 옴
  - 공정 상세 기본값 = 12공정 전부(라미 47단계 131초, AZS 48단계 133.5초, 배속 가능). 조건 패널 체크를 끈 공정만 짧게
  - 진행 막대 = 공정 칸 버튼. 전체 흐름에서 눌러도 그 공정의 상세로 이동. 설비 덮개는 반투명해지고 소재가 통과
  - 완성품 보기: 드래그 회전·휠 확대·분해·사양표(신뢰도 배지). [결과 보기]를 눌러야 결과 공개, 결과 탭에서 다시 열기 가능

### 08 셀 제작 과정 보기 테스트 결과 (EditMode 47개 통과)

| ID | 기준 | 결과 |
|---|---|---|
| UT-23 | 앞 단계 끝 = 다음 단계 시작 (라미·AZS) | 통과 |
| UT-24 | 모든 단계에서 작업물 값이 0.2 이상 변함 | 통과 |
| UT-25 | 상세 기본 = 12공정 전부, 길이 | 통과 |
| UT-26 | 분해 층 순서·겹침 없음 | 통과 |
| IT-20 | 로딩·적층·크기·공차 → 작업물, 모든 단계 그리기, 덮개·소재 통과 | 통과 |
| IT-21 | 완성품 사양표 = 결과 값, 가로세로 비율 1% | 통과 |
| IT-22 | 완성품 화면을 닫기 전 결과 숨김 | 통과 + 플레이 확인 |
| ST-14~16 | AZS 48단계 4배속 완주, 라미 47단계 화면 캡처, 12칸 이동, 콘솔 오류 0 | 플레이 확인 (스크린샷 11~17) |
| 프레임 | 55fps 이상 | 평균 60fps (에디터). 4배속 완주 1,990프레임 중 8프레임이 20ms 초과, 최대 101ms |
| AT-9 | 셀이 만들어지는 변화가 느껴지는지 | **PC에서 사용자 확인 필요** |

- 2026-12-15 버그 수정: 에디터에서 플레이를 껐다 켜면 AZS 등 영문·숫자·기호가 사라지던 문제 → 실행 중 만든 글꼴이 파괴됐으면 다시 만든다(`UiKit.ApplyKoreanFont`). 껐다 켜서 화면 확인, EditMode 48개 통과

- 2026-12-15 **천천히 보기 + 양방향 셀** (사용자 요청)
  - 배속 0.25×·0.5×·1×·2×·4×. 설비 움직임도 배속을 따르고, 고른 배속은 다음 제작에도 유지
  - 파우치 셀을 양방향 탭으로 변경: 노칭부터 완성품까지 양극 탭·음극 탭이 반대쪽 끝. 상수 `tab_ends`=2 추가(Python·C# 공통), steps.json·골든 벡터 재생성
  - 기본 조건 변화: 셀 길이 224 → 234 mm, 부피에너지밀도 578.8 → 554.1 Wh/L, 무게에너지밀도 284.6 → 284.2 Wh/kg. 용량·수명은 그대로
  - 테스트: EditMode 49개 통과, pytest 190개 통과 (PyBaMM이 필요한 `test_health` 1개와 slow 6개는 이 PC에 PyBaMM이 없어 못 돌림 → 클라우드에서 확인)
  - 골든 벡터는 PC에서 `uv run --no-project --with numpy==2.5.5 python -m sim.tools.export_golden`으로 만들 수 있음 (변경 전 재생성 결과가 기존 파일과 오차 0)

- 2026-12-15 **양극재 선택(NMC811 ↔ LFP)** 구현 완료 (`docs/design/09_cathode_material.md`, 결과 9.9)
  - 양극 믹싱 패널 맨 위에서 고름(모든 난이도). 바꾸면 ↑↓·한 줄 이유·신뢰도와 함께 바뀐 조건을 보여줌. 비교 곡선 범례·완성 셀 제목·제작 화면에 재료 이름 표시
  - `constants.cathodes` 재료 묶음(Python·C# 공통), LFP 전용 계산표 `perf_table_lfp_v1`(18,000점, 79분, 보간 오차 용량 0.10%·전압 1.9 mV), 새 지표 `mean_voltage_v`(평균 전압)
  - 설계와 달라진 점: 재료별 입력 3개 → **4개**. 전해액량(g/Ah)이 같으면 LFP 기공이 69%만 차서 수명이 거꾸로 나옴 → LFP 기본 2.5 g/Ah
  - 기존 NMC811 값 12,927개 변경 없음. 예전 저장 데이터는 NMC811로 열림
  - 테스트: pytest 230개, EditMode 57개 전부 통과. 골든 벡터 104세트(NMC811 62 + LFP 42)
  - 이 PC에서 PyBaMM 실행: `uv run --no-project --python 3.15 --with-requirements sim/requirements.txt python -m pytest -q`

### 07 제작 과정 보기 테스트 결과 (EditMode 38개 통과)

| ID | 기준 | 결과 |
|---|---|---|
| UT-19 | 배속·일시정지·건너뛰기·반복 | 통과 |
| UT-20 | 같은 위상 같은 자세, 속도 0 정지, 단계 강조 | 통과 |
| UT-21 | 0.6초 뒤 목표 도달, 직접 조작 시 취소 | 통과 |
| UT-22 | 따라가기 12장면 36초, 전체 흐름 20초, 상세 단계 순서 | 통과 |
| IT-15 | 모든 설비 확대 시 가운데 30% 안, 잘림 없음 (라미·AZS) | 통과 |
| IT-16 | 연출 중 결과 숨김, 끝나면 표시 | 통과 |
| IT-17 | 값 카드 = 공정 결과값·신뢰도 | 통과 |
| IT-18 | 조건 20개 → 화면 변수 방향, 적층 수만큼 전극 표시 | 통과 |
| IT-19 | 리스크 0.33 이상만 결함 표시 | 통과 |
| ST-11·13 | 세 방식 끝까지 재생, 건너뛰기 → 결과 탭, 작동 과정 보기 반복·닫기 | 플레이 확인 (스크린샷 06~10) |
| ST-12 | 연출 중 PC 품질 프레임 | 60fps (에디터 측정) |
| AT-8 | 초급 사용자가 설명 없이 제작 → 결과 | **PC에서 사용자 확인 필요** |

### 04_unity_pc 화면 테스트 결과 (EditMode 25개 전부 통과 = 엔진 11 + 화면 14)

| 구분 | ID | 기준 | 결과 |
|---|---|---|---|
| 단위 | UT-13 LayoutController | 폭>높이 → 가로, 전환 시 이벤트 1회 | 통과 |
| 단위 | UT-14 InputRouter | 10px·0.3초 이하 = Tap, 넘으면 Drag, 더블탭, dpi 보정 | 통과 |
| 단위 | UT-15 CameraController | 줌 범위·이동 범위 클램프, 처음 시점 복귀 | 통과 |
| 통합 | IT-12 배치 전환 | 가로↔세로 후 패널 4개 유지, 입력 값 유지 | 통과 |
| 통합 | IT-13 입력 | 휠 한 칸 = 핀치 10% → 같은 Zoom 이벤트 / 설비 12개 모두 화면 클릭 레이캐스트로 선택 (라미스택·AZS 둘 다) | 통과 |
| 시스템 | 플레이 (에디터, 서버 없음) | 메뉴 → 새로 시작 → 설비 클릭 → 슬라이더 → 미리보기 → 제작 → 결과·비교·학습 → 메뉴 → 이어하기 복원 | 통과. 제작 23 ms, 콘솔 오류 0 |

### 04_unity_pc 엔진 테스트 결과 (EditMode 11개 전부 통과)

| 구분 | ID | 기준 | 결과 |
|---|---|---|---|
| 통합 | IT-9 골든 벡터 | 50세트 이상, 모든 출력 1% 이내 | 62세트·12,927개 값 비교, 불일치 0 |
| 단위 | UT-11 보간 | 격자점 일치, 두께↑ → 용량↑, 범위 밖 클램프+경고 | 통과 (격자점 50곳 오차 1e-6 이내) |
| 단위 | UT-9 시간 | C# Simulate ≤ 0.5초 | 통과 |
| 단위 | 계약·오류 | api.md 오류 코드, Preview 방향, Compare 변경 입력, 난이도별 입력, 프리셋 | 통과 |

### 02_engine 테스트 결과 (pytest 197개 전부 통과)

| 구분 | ID | 결과 |
|---|---|---|
| 단위 | UT-1 입력 사양·UT-2 방향표 전체·UT-3·UT-4·UT-5·UT-6·UT-9·UT-11 | 통과 |
| 통합 | IT-1·IT-2·IT-4(미리보기=실제)·IT-6(캐시)·IT-7·IT-8 기록 | 통과 |
| 시나리오 | TS-01~TS-16 | 통과 |
| 시간 | /preview 8 ms · /simulate(table) 8 ms · direct 캐시 미스 0.5 s / 히트 6 ms | 기준(0.3 s·0.5 s·3 s·0.1 s) 통과 |
| IT-8 보간 오차 (추천 영역 40점) | 0.2C 용량 0.005%·전압 1.2 mV / 1C 0.14%·2.5 mV / **2C 6.1%(평균 1.7%)·7.3 mV** | **2C 용량만 기준 2% 미달** → 성능 신뢰도 medium |

- 2026-12-16 **공정 구분(22공정)과 공정별 설명** (`docs/design/10_process_map.md` 승인·구현)
  - 구간 탭 [전극 4] [조립 9] [활성화 9]: 그 구간 설비로 확대, 공정 목록, [이 구간만 재생]
  - 공정 카드: 무엇을·왜·셀 변화·잘못되면 네 줄(난이도별) + 전 → 후 그림 두 장 + 값(신뢰도 배지). 글은 `sim/data/process_map.json`
  - 새 공정: 탭 용접, 진공 실링, 고온 에이징, 충방전, 그레이딩, 품질검사. 적층은 라미·스택 / 라미·폴딩 / Z폴딩(AZS) 세 가지
  - 엔진: `tab_weld`·`grading`·`stack_fold`·고온 에이징 추가 (API 0.3, 엔진 공정 14개, 골든 143세트)
  - 테스트: pytest 274개, EditMode 66개 모두 통과. 구간 재생 9회 완주·오류 0, 카드 켠 채 60 fps
  - 기본 조건에 고온 에이징 1일이 들어가 기본 셀 용량이 30.50 → 30.32 Ah로 바뀜 (0일이면 예전과 같음)

- 2026-12-16 **Windows 실행 파일 (파우치 시험판)**: 메뉴 BatteryFactory > Windows 빌드(`Assets/Editor/BuildTool.cs`) → `Builds/Windows/`(git 제외, 약 120 MB). 폴더째로 옮겨야 실행됨
  - 실행 파일에서만 공장 설비가 분홍색이 되던 문제 수정 (도형 기본 재질 → `WorkSolid`), 확인 테스트 추가 (EditMode 67개 통과)
  - 빌드하면 URP 설정 파일 몇 개가 자동으로 바뀜 → 커밋하지 않고 되돌림. 각형·원통형까지 넣은 최종 빌드와 zip은 1-5 단계에서

- 2026-12-16 **실행 파일에서 글자가 깨지던 문제 대응**: OS 글꼴로 실행 중에 글자를 만들던 방식을 없애고, Noto Sans KR(SIL OFL)로 미리 그린 글꼴 에셋(`Resources/Fonts/KoreanUI`)을 넣음
  - 원인은 확정 못 함: 사용자 PC 창에서 1번 관찰(ㄱ~ㄷ 뒤 글자가 사라지거나 거대해짐), 반복 실행 50여 번에서는 재현 안 됨
  - **새 글자를 쓰면** 메뉴 BatteryFactory > 한글 글꼴 만들기를 다시 실행 (빠진 글자는 `FontTests`가 잡음). 원본 글꼴은 `sim/tools/build_font.py`로 만듦
  - EditMode 68개 통과. 글꼴이 에셋이 되어 WebGL 글꼴 문제도 함께 해결될 것으로 보임 (3단계에서 확인 필요)

- 2026-12-16 **갤럭시탭용 앱 준비 (파우치, 사용자 결정으로 각형·원통형보다 먼저)**: 첫 APK 빌드 성공 (52 MB, 버전 코드 2, Android 8.0 이상, ARM64, 첫 빌드 약 18분). **실기기 실행은 아직 확인 못 함**
  - 터치: `TouchSource`(한 손가락 누르기·끌기, 두 손가락 확대). 휴대 기기에서만 켜짐
  - `DeviceProfile`: 7인치 이상은 가로 고정 + 글자·버튼 1.2배, 폰은 세로 고정(세로 화면은 아직 기본 틀), 조작 안내 문구 전환
  - 휴대용 화질: 조명을 낮춰 바닥이 하얗게 날아가던 것 수정, 그림자 거리 80·해상도 1024
  - 한글 줄바꿈을 띄어쓰기 기준으로 (`KoreanTextSettings`, PC에도 적용)
  - 메뉴 BatteryFactory > Android 빌드 → `Builds/Android/BatteryFactory.apk` (IL2CPP, ARM64, `com.batteryfactory.sim`). 빌드할 때마다 버전 코드가 1씩 올라감 → `ProjectSettings.asset`도 커밋
  - EditMode 72개 통과. Windows에서 1600x1000 + 가상 손가락/마우스로 메뉴 → 조건 → 제작 → 완성품 → 결과 → 메뉴까지 확인. 실기기는 미확인

## 다음 할 일
- **갤럭시탭 앱**: 태블릿에 설치해 확인 (켜지는지, 조건·결과가 나오는지(JSON 코드 제거 문제), 터치 감각, 글자 크기, S펜, 프레임, 저장 유지)
- 앱에 인터넷 권한이 들어 있음 (Unity가 넣음, 게임은 오프라인 동작) — 뺄 수 있는지 확인 필요
- Android 서명 키: 지금은 이 PC의 디버그 키(사용자 폴더 `.android/debug.keystore`)로 서명됨. 키가 바뀌면 위에 덮어 설치할 수 없으니, 여러 사람에게 나눠 주기 전에 전용 키를 정하기 (키는 git에 올리지 않음)
- `docs/design/06_formats.md` (각형·원통형) 승인 여부 결정 → 승인되면 구현. 새 공정표(`process_map.json`) 구조에 맞춰 와인딩·캔 공정을 넣는다
0. 집 PC: 아래 "PC에서 확인할 것"의 화면 직접 확인 (마우스로 실제 조작)
1. (선택) 계산표 2C 오차 개선: 입자 반경 축을 5 → 8점으로 늘려 재생성 (약 1.5시간, 클라우드). 남은 오차는 반경 축 사이 과소평가가 원인
2. `prompts/03_content.md` (학습 콘텐츠, 클라우드) — `/content/{process}`는 지금 404 `content_not_ready`
3. `prompts/05_formats.md` (각형 → 원통형)
4. 양극재 선택의 학습 카드(재료 차이, 안전성)는 `prompts/03_content.md` 때 함께 작성

## 막힌 것·확인 필요
- 폴딩의 세부 순서·간격, 탭 용접 에너지 ↔ 저항 관계는 논문 초록만 확인함 (경향 표시). 등급·합격 경계는 학습용으로 정한 값
- 공정 카드의 값은 지금 조건으로 바로 계산하므로 [제작] 전에도 충방전 카드에 용량이 보임 (결과 탭은 그대로 제작 뒤 공개). 숨기고 싶으면 말해주기
- TS-10(포메이션 C-rate↑ → ICE↓)은 논문마다 결론이 달라 trend + "확인 필요"
- 설계와 달라진 점: ① 성능 모델 SPMe → **DFN** (SPMe는 고율·두꺼운 전극에서 전해액 농도가 음수가 돼 용량이 계단처럼 무너짐) ② 계산표 축 1을 두께 → **수송 지표** (L/100µm)²(1−ε)share^1.6/ε^1.5 (2C 급감 위치 정렬, 오차 11.6% → 6.1%) ③ 음극 코팅 입력을 로딩 → **목표 N/P** ④ 수명은 PyBaMM SEI 대신 **√사이클 경험식** (오프라인 즉시 계산) ⑤ 도전재 망 보정(경험식)을 1C·2C 이용률에 추가 (DFN은 전자 전도도 고정)
- DFN 기본 솔버(IDAKLU)가 일부 점에서 수렴 실패 → 허용오차 바꿔 재시도·Casadi 순으로 처리 (최종 표에 0 이용률 점 없음)
- `content/sources.json`의 `verified: false` 출처는 원문 확인 필요
- LFP: 밀도 3.6 g/cm³, 완방 화학량론 1.0, 초기 효율 0.88, 수명 계수 0.7, 전해액량 2.5 g/Ah는 가정·대표값
- 파우치 두께·실링 폭, 실링 강도 식은 대표값 (확인 필요)
- Newtonsoft Json의 IL2CPP 코드 제거 문제(`Assets/link.xml` 추가함) — Android 실기기에서 확인 필요
- WebGL 호스팅 위치(GitHub Pages·itch.io 등) — 08_webgl에서 결정
- 각형·원통형 세부 공정 순서 — 05_formats에서 공개 자료로 확정
- 라인은 카메라(45°)에 맞춰 45° 돌려 놓아 화면에서 가로로 곧게 보임. 대각선 아이소메트릭 느낌을 원하면 `FactoryLine.LineYaw`만 바꾸면 됨 (취향, 확인 필요)
- 계산표 2C 오차 때문에 용량·에너지 배지는 "보통(medium)"으로 표시됨 (설계대로)
- 플레이 테스트는 MCP로 버튼 이벤트를 보내 확인함. 실제 마우스 드래그·휠 감각은 PC에서 직접 확인 필요

## PC에서 확인할 것
- 공정 구분 (AT-11): 구간 탭 3개를 차례로 눌러 설명을 읽고, 순서·설명이 아는 것과 맞는지, 빠진 공정이 없는지. [이 구간만 재생]과 라미·폴딩도 한 번씩
- 양극재 선택 (AT-10): 초급에서 NMC811로 [제작] → 양극 믹싱에서 LFP 선택 → [제작] → 비교 탭. "에너지는 줄고 수명은 는다"가 화면만 보고 읽히는지. 완성 셀 카드 제목이 넘치지 않는지
- 셀 제작 과정 보기 (AT-9): [제작] → 공정 상세를 보며 변화가 느껴지는지, 진행 막대 칸 누르기, 완성품 화면에서 **실제 마우스로** 드래그 회전·휠 확대(코드로만 확인함), [분해해서 보기], [결과 보기]
- 제작 과정 보기: [제작] 후 연출을 끝까지 보고 결과가 열리는지, 설비 클릭 → 확대 → [전체 보기], 조건 패널 [작동 과정 보기] (AT-8)
- Unity Hub → Add project from disk → `unity\BatteryFactory` 열기 → Window > MCP for Unity > Configure All Detected Clients → MCP 연결 확인
- Unity 6000.7.0f1이 LTS인지 확인 필요 (Hub Installs 화면의 LTS 표시)
- PC Python 명령은 `py -3.15` (`python`은 스토어 바로가기). 엔진 테스트는 Python 3.12 필요
- 명령줄 Unity는 `-nographics`를 빼야 개인 라이선스로 실행됨 (headless 권한 없음)
- MCP 서버가 안 붙으면: Unity에서 `Ctrl+Shift+M` → Connect 탭 → Start Server / Connect. Claude Code는 새 세션에서 `.mcp.json`의 UnityMCP를 허용
- UT-12 "방향표 행 100% 일치"(C# 쪽)는 아직 테스트 없음 — 06_test_windows 전에 추가
- 화면 직접 확인: `Assets/Scenes/MainMenu.unity` 열고 Play → 마우스 휠 확대, 오른쪽 드래그 이동, 빈 곳 더블클릭 복귀, 설비 클릭, 슬라이더 끌기, 창 크기 바꾸기(세로로 좁히면 세로 배치 빈 틀)
- 글자 크기·색·배치가 마음에 안 들면 `Assets/UI/Common.uss`만 고치면 됨
- docs/PC_SETUP_WINDOWS.md 1~8번 (Unity는 엔진 완성 후, 모듈은 Windows Build Support만 먼저)
- 6번 clone 주소: https://github.com/shingmldbs8-png/battery-factory-sim.git

## 다음 세션 시작 명령
- 클라우드: "prompts/03_content.md 진행해줘"
- 05_formats: `docs/design/06_formats.md` 승인 후 구현 시작 ("06_formats 설계 승인, 구현 진행해줘"). PC에서 하려면 Python 3.12 + numpy 환경 필요
- 집 PC에서 PyBaMM 실행: `uv run --no-project --python 3.15 --with-requirements sim/requirements.txt python -m ...` (2026-12-15 확인, 사용 통계는 `PYBAMM_DISABLE_TELEMETRY=true`)
- 집 PC: 화면 확인 뒤 고칠 점을 말해주면 이어서 수정
- 엔진 확인(PC 선택): `python -m venv .venv` → `pip install -r sim/requirements.txt` → `pytest -q -m "not slow"` / 개발 서버 `uvicorn sim.app:app --reload`
