# PROGRESS — 인수인계

## 현재 단계
1-1 Python 엔진 완료 → **1-3 Unity: C# 내장 엔진 이식 완료 (IT-9 통과)**. 다음은 1-3 화면(04_unity_pc 4~6번)

## 빌드 로드맵 (Windows → Android → WebGL)

| 단계 | 내용 | 프롬프트 | 환경 | 상태 |
|---|---|---|---|---|
| 0 | 설계 (V모델 1~4 + 플랫폼) | — | 클라우드 | 완료 |
| 1-1 | Python 엔진(파우치) + 계산표 + 골든 벡터 | 02_engine | 클라우드 | 완료 (IT-8 2C 미달, 아래 참고) |
| 1-2 | 학습 콘텐츠 | 03_content | 클라우드 | 대기 |
| 1-3 | Unity 파우치 (오프라인 엔진, 가로 UI, 마우스, 모바일 구조 대비) | 04_unity_pc | 집 PC | 진행 중 (엔진 완료, 화면 대기) |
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

## 다음 할 일
0. 집 PC: `prompts/04_unity_pc.md` 4~6번 이어서 — 메인 메뉴·공장 라인 씬·조건 패널·결과 대시보드·학습 패널(UI Toolkit), `LayoutController`·`InputRouter`·`CameraController`, URP_PC·URP_Mobile 프로필, 플레이 테스트
1. (선택) 계산표 2C 오차 개선: 입자 반경 축을 5 → 8점으로 늘려 재생성 (약 1.5시간, 클라우드). 남은 오차는 반경 축 사이 과소평가가 원인
2. `prompts/03_content.md` (학습 콘텐츠, 클라우드) — `/content/{process}`는 지금 404 `content_not_ready`
3. 집 PC: `prompts/04_unity_pc.md` (계산표·steps.json·골든 벡터는 저장소에 있음, PC에 PyBaMM 불필요)

## 막힌 것·확인 필요
- TS-10(포메이션 C-rate↑ → ICE↓)은 논문마다 결론이 달라 trend + "확인 필요"
- 설계와 달라진 점: ① 성능 모델 SPMe → **DFN** (SPMe는 고율·두꺼운 전극에서 전해액 농도가 음수가 돼 용량이 계단처럼 무너짐) ② 계산표 축 1을 두께 → **수송 지표** (L/100µm)²(1−ε)share^1.6/ε^1.5 (2C 급감 위치 정렬, 오차 11.6% → 6.1%) ③ 음극 코팅 입력을 로딩 → **목표 N/P** ④ 수명은 PyBaMM SEI 대신 **√사이클 경험식** (오프라인 즉시 계산) ⑤ 도전재 망 보정(경험식)을 1C·2C 이용률에 추가 (DFN은 전자 전도도 고정)
- DFN 기본 솔버(IDAKLU)가 일부 점에서 수렴 실패 → 허용오차 바꿔 재시도·Casadi 순으로 처리 (최종 표에 0 이용률 점 없음)
- `content/sources.json`의 `verified: false` 출처는 원문 확인 필요
- 파우치 두께·실링 폭, 실링 강도 식은 대표값 (확인 필요)
- Newtonsoft Json의 IL2CPP 코드 제거 문제(`link.xml`) — Android·WebGL 단계에서 확인
- WebGL 호스팅 위치(GitHub Pages·itch.io 등) — 08_webgl에서 결정
- 각형·원통형 세부 공정 순서 — 05_formats에서 공개 자료로 확정

## PC에서 확인할 것
- Unity Hub → Add project from disk → `unity\BatteryFactory` 열기 → Window > MCP for Unity > Configure All Detected Clients → MCP 연결 확인
- Unity 6000.7.0f1이 LTS인지 확인 필요 (Hub Installs 화면의 LTS 표시)
- PC Python 명령은 `py -3.15` (`python`은 스토어 바로가기). 엔진 테스트는 Python 3.12 필요
- 명령줄 Unity는 `-nographics`를 빼야 개인 라이선스로 실행됨 (headless 권한 없음)
- MCP 서버가 안 붙으면: Unity에서 `Ctrl+Shift+M` → Connect 탭 → Start Server / Connect. Claude Code는 새 세션에서 `.mcp.json`의 UnityMCP를 허용
- UT-12 "방향표 행 100% 일치"(C# 쪽)는 아직 테스트 없음 — 화면 작업 전에 추가 검토
- docs/PC_SETUP_WINDOWS.md 1~8번 (Unity는 엔진 완성 후, 모듈은 Windows Build Support만 먼저)
- 6번 clone 주소: https://github.com/shingmldbs8-png/battery-factory-sim.git

## 다음 세션 시작 명령
- 클라우드: "prompts/03_content.md 진행해줘"
- 집 PC: "prompts/04_unity_pc.md 4번(화면)부터 진행해줘"
- 엔진 확인(PC 선택): `python -m venv .venv` → `pip install -r sim/requirements.txt` → `pytest -q -m "not slow"` / 개발 서버 `uvicorn sim.app:app --reload`
