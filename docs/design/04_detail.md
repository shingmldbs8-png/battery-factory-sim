# 4. 상세 설계 (짝: 단위 테스트)

> 상태: 최종 승인 대기 · 작성 2026-12-14 · 개정: 오프라인·멀티플랫폼 · API 스키마는 [`docs/api.md`](../api.md) · 플랫폼은 [05_platform.md](05_platform.md)

## 4.1 시퀀스

### 4.1.1 빌드 전: 계산표·골든 벡터 생성 (클라우드 또는 PC, Python)

```mermaid
sequenceDiagram
  autonumber
  actor Dev as 개발자 · Claude
  participant T as tools/build_tables.py
  participant P as PerformanceModel
  participant B as PyBaMM DFN
  participant G as tools/export_golden.py
  participant C as ProcessChain
  participant S as tools/sync_unity_data
  participant R as Unity Resources/SimData

  Dev->>T: 계산표 생성 실행
  loop 격자점 × C-rate (0.2C, 1C, 2C)
    T->>P: 단위 면적 CellDesign
    P->>B: solve
    B-->>P: 전압-용량 곡선
  end
  T-->>Dev: perf_table + 검증점 오차 보고 (IT-8)
  Dev->>G: 골든 벡터 생성
  G->>C: 무작위 조건 50세트 이상 run
  C-->>G: 공정 출력 + CellDesign
  G-->>Dev: golden_vectors.json
  Dev->>S: 동기화
  S->>R: steps · presets · 계산표 · 골든 벡터 · content 복사 + 해시 기록
```

### 4.1.2 게임 실행 중: 미리보기와 제작 (오프라인, 모든 플랫폼)

```mermaid
sequenceDiagram
  autonumber
  actor Player as 플레이어
  participant UI as ConditionPanel · ResultDashboard
  participant BE as ISimBackend<br/>LocalSimBackend
  participant CH as ProcessChainCs<br/>C# 공정 모델
  participant IP as PerfTableInterpolator
  participant RS as Resources/SimData

  Player->>UI: 앱 시작
  UI->>BE: Initialize()
  BE->>RS: steps · presets · 계산표 로드
  alt 로드 실패
    BE-->>UI: 데이터 손상 오류
    UI-->>Player: 다시 설치 안내
  else 성공
    BE-->>UI: 준비 완료
  end

  Player->>UI: 슬라이더 변경 (드래그 · 탭)
  UI->>BE: Preview(base, change)
  BE->>CH: 방향표 조회 + 경험식 1회 계산
  CH-->>BE: 영향 지표 · 방향 · 크기
  BE-->>UI: effects ↑↓→ (0.3초 이하)

  Player->>UI: 제작 버튼
  UI->>BE: Simulate(request)
  BE->>BE: 입력 검증 (하드 한계)
  alt 하드 한계 밖
    BE-->>UI: out_of_range 오류
  else 정상
    loop 형식별 공정 순서대로
      BE->>CH: step.Run(state)
      CH-->>BE: state + outputs + risks
    end
    BE->>IP: Evaluate(CellDesign)
    IP->>IP: 단위 면적 곡선 다선형 보간<br/>× 전극 면적 × 적층 수
    alt 격자 범위 밖
      IP-->>BE: 가장 가까운 격자 + 경고
    end
    IP-->>BE: 용량 · 곡선 · C-rate 표
    BE->>BE: 에너지밀도 · ICE · 수명 경향 · 리스크 합산
    BE-->>UI: SimulateResponse (docs/api.md 형식)
    UI-->>Player: 결과 대시보드 + 신뢰도 배지
  end
```

개발 중에는 `HttpSimBackend`로 바꿔 같은 요청을 Python 서버(`POST /simulate`)에 보내 결과를 대조할 수 있다 (에디터 전용).

## 4.2 데이터 모델

```mermaid
classDiagram
  class InputSpec {
    +str name
    +str label
    +str unit
    +float min
    +float max
    +float rec_min
    +float rec_max
    +float default
    +str[] levels
  }
  class TrendRow {
    +str input
    +str metric
    +str direction
    +float strength
    +str reason
    +str[] sources
  }
  class Metric {
    +float value
    +str unit
    +str confidence
    +str[] sources
    +str note
  }
  class Risk {
    +str id
    +str label
    +float score
    +str level
    +str cause
    +str confidence
  }
  class ProcessStep {
    <<interface>>
    +str id
    +str name
    +str stage
    +InputSpec[] inputs
    +run(state, params) CellState
    +trends() TrendRow[]
    +explain(level) str
    +risks(state) Risk[]
  }
  class ElectrodeState {
    +str polarity
    +Metric viscosity_idx
    +Metric dispersion_idx
    +Metric loading_mg_cm2
    +Metric thickness_um
    +Metric porosity
    +Metric density_g_cc
    +float active_frac
    +float conductive_frac
    +float binder_frac
    +float particle_radius_um
  }
  class CellState {
    +ElectrodeState cathode
    +ElectrodeState anode
    +dict assembly
    +dict activation
    +StepResult[] steps
    +Risk[] risks
  }
  class StepResult {
    +str step_id
    +dict outputs
    +Risk[] risks
  }
  class CellDesign {
    +float pos_thickness_m
    +float pos_porosity
    +float pos_active_vol_frac
    +float pos_particle_radius_m
    +float neg_thickness_m
    +float neg_porosity
    +float neg_active_vol_frac
    +float neg_particle_radius_m
    +float electrode_height_m
    +float electrode_width_m
    +int n_layers
    +float ice_frac
    +float electrolyte_g
    +float cell_mass_g
    +float cell_volume_cm3
  }
  class ProcessChain {
    +ProcessStep[] steps
    +run(request) CellState
    +to_design(state) CellDesign
  }
  class PerformanceModel {
    +evaluate(design) Performance
  }
  class Performance {
    +Metric capacity_ah
    +Metric energy_wh
    +Metric wh_per_kg
    +Metric wh_per_l
    +Metric ice_pct
    +Metric retention_2c_pct
    +Metric dcir_trend
    +Curve[] curves
    +Curve cycle_trend
  }
  class Curve {
    +float c_rate
    +float[] x
    +float[] y
    +str confidence
  }
  ProcessStep --> InputSpec
  ProcessStep --> TrendRow
  ProcessStep ..> CellState : run
  CellState --> ElectrodeState
  CellState --> StepResult
  StepResult --> Risk
  ProcessChain --> ProcessStep
  ProcessChain ..> CellDesign : to_design
  PerformanceModel ..> CellDesign
  PerformanceModel --> Performance
  Performance --> Metric
  Performance --> Curve
```

### Unity 쪽 주요 클래스

```mermaid
classDiagram
  class ISimBackend {
    <<interface>>
    +Initialize() Awaitable
    +GetSteps(level, cellType) StepsResponse
    +GetPresets(cellType) PresetsResponse
    +Simulate(req) SimulateResponse
    +Preview(req) PreviewResponse
    +Compare(a, b) CompareResponse
    +GetContent(process, level) ContentResponse
  }
  class LocalSimBackend {
    -ProcessChainCs chain
    -PerfTableInterpolator interp
  }
  class HttpSimBackend {
    -string baseUrl
    -float timeoutSec
  }
  class ProcessChainCs {
    +Run(req) CellStateCs
    +ToDesign(state) CellDesignCs
  }
  class PerfTableInterpolator {
    +Evaluate(design) PerfResult
    -float[] axes
    -Clamp(design) bool
  }
  class LayoutController {
    +LayoutMode Current
    +event OnLayoutChanged
    -Evaluate(width, height)
  }
  class InputRouter {
    +event OnTap
    +event OnDrag
    +event OnZoom
  }
  class CameraController {
    +float minSize
    +float maxSize
    +Pan(delta)
    +Zoom(factor, pivot)
  }
  class QualityProfile {
    +ApplyForPlatform()
  }
  class GameSession {
    +string level
    +string cellType
    +SimulateRequest current
    +SimulateResponse last
  }
  ISimBackend <|.. LocalSimBackend
  ISimBackend <|.. HttpSimBackend
  LocalSimBackend --> ProcessChainCs
  LocalSimBackend --> PerfTableInterpolator
  InputRouter --> CameraController
  GameSession --> ISimBackend
```

## 4.3 `CellDesign` → PyBaMM 매핑 (요약, 상세는 구현 때 `docs/models.md`)

| CellDesign | PyBaMM `Chen2020` 파라미터 | 비고 |
|---|---|---|
| pos/neg_thickness_m | `Positive/Negative electrode thickness [m]` | RS 후 두께 (집전체 제외, 한 면) |
| pos/neg_porosity | `Positive/Negative electrode porosity` | 범위 클램프 0.2~0.5 |
| pos/neg_active_vol_frac | `... active material volume fraction` | 조성 질량비 → 부피비 환산 |
| pos/neg_particle_radius_m | `Positive/Negative particle radius [m]` | 믹싱 분산도로 소폭 보정(trend) |
| electrode_height/width_m | `Electrode height [m]`, `Electrode width [m]` | 파우치 1장 크기 |
| n_layers | `Number of electrodes connected in parallel to make a cell` | 양면 코팅 → 2 × 양극 매수 |
| ice_frac | `Initial concentration in negative electrode [mol.m-3]` 감소 | 포메이션 리튬 손실 반영 |

### 사전 계산표 설계 (02_engine에서 확정)

| 항목 | 내용 |
|---|---|
| 정규화 | 단위 전극 면적 1쌍 기준. **이용률(방전 용량/공칭 용량)**로 저장 → 앱에서 × 공칭 용량 × 면적 × 전극쌍 수 × ICE 보정. 세 형식이 같은 표를 공유 |
| 격자 축 (6차원) | **수송 지표** 20 × 양극 공극률 5 × 양극 활물질 부피비 3 × N/P 4 × 음극 공극률 3 × 양극 입자 반경 5 = 18,000점. 수송 지표 = (L/100µm)²(1−ε)share^1.6/ε^1.5 — 고율 용량 급감 위치가 이 값으로 정렬돼, 두께 축보다 보간 오차가 작다 (docs/models.md 5.2) |
| C-rate | 0.2C, 1C, 2C |
| 곡선 | 용량 균등 40점 |
| 모델 | PyBaMM **DFN** (SPMe는 전해액 고갈 구간에서 용량이 계단처럼 무너져 보간 불가) |
| 보간 | 다선형. 격자 밖은 경계로 클램프 + 경고 |
| 검증 | 추천 영역(추천 범위 안 무작위 공정 조건이 만드는 설계점)에서 NFR-9 합격 기준, 전체 범위는 참고 기록 |
| 신뢰도 | 추천 범위 밖 조건·격자 밖·검증 미달 중 하나라도 있으면 high → medium |

## 4.4 단위 테스트 기준

| ID | 대상 | 합격 조건 |
|---|---|---|
| UT-1 | 모든 `ProcessStep.inputs` | min ≤ rec_min ≤ default ≤ rec_max ≤ max, 단위·라벨 있음, levels 유효 |
| UT-2 | 모든 `trends()` 행 | 입력을 rec_min → rec_max로 바꿔 `run()` 결과 방향이 표와 일치 (자동 파라미터화) |
| UT-3 | 지정 시나리오 | 압연 압력↑ → 공극률↓·Wh/L↑·2C↓ / 로딩↑ → 용량↑·고율↓ / 정렬 공차↑ → 단락↑ / 진공 건조 시간↑ → 수분↓ |
| UT-4 | `risks()` | score 0~1, level(low·medium·high) 매핑 일관 |
| UT-5 | `explain(level)` | 3단계 모두 비어 있지 않음 |
| UT-6 | PyBaMM 매핑 | 두께↑ → 용량↑, 범위 밖 값 클램프, solve 실패 시 명확한 오류 |
| UT-7 | `Metric` | confidence ∈ {high, medium, trend}, sources ⊂ sources.json id |
| UT-8 | API 검증 | 하드 한계 밖 입력 → 422 + 필드 이름 |
| UT-9 | 응답 시간 | Python: `/preview` ≤ 0.3초, `/simulate` 캐시 미스 ≤ 3초. C#: Simulate ≤ 0.5초 (PC 측정, 모바일은 M단계) |
| UT-10 | C# DTO (PC) | Unity EditMode 테스트로 샘플 JSON 역직렬화 (`docs/api.md` 예시) |
| UT-11 | `PerfTableInterpolator` (C#·Python 공통) | 격자점에서 표 값과 정확히 일치, 두께↑ → 용량↑ 단조, 범위 밖 클램프 + 경고 플래그 |
| UT-12 | C# 공정 모듈 | 공정마다 골든 벡터와 1% 이내, 방향표 행 100% 일치 |
| UT-13 | `LayoutController` | 가로(폭 > 높이) → Landscape, 세로 → Portrait, 전환 시 이벤트 1회 |
| UT-14 | `InputRouter` | 마우스 휠·터치 핀치 → 같은 Zoom 이벤트, 드래그 임계값 이하 이동은 Tap으로 처리 |
| UT-15 | `CameraController` | 줌 범위 클램프, 이동 범위가 라인 경계 밖으로 나가지 않음 |

## 4.5 기술 스택 (확정)

| 영역 | 선택 | 메모 |
|---|---|---|
| 기준 시뮬레이션 | Python 3.11+, PyBaMM 26.12, NumPy | DFN, `Chen2020` (구현 중 SPMe에서 변경: 고율 구간 비물리적 붕괴). 버전 고정 |
| 개발 서버 | FastAPI + Uvicorn + Pydantic v2 | localhost:8000, 에디터 대조용 |
| Python 테스트 | pytest, httpx(TestClient) | |
| 게임 엔진 | Unity 6 LTS, URP, C# | |
| UI | **UI Toolkit** (UXML + USS) | flexbox로 가로/세로 반응형, WebGL·모바일 지원. 곡선은 `Painter2D`로 직접 그림 |
| 입력 | **Input System** + EnhancedTouch | 마우스·터치 통합, 핀치 줌 |
| JSON | Newtonsoft Json (`com.unity.nuget.newtonsoft-json`) | IL2CPP(Android·WebGL) 호환판. 코드 제거 방지 `link.xml` 필요 (확인 필요) |
| 렌더링 | URP 에셋 2개: `URP_PC`, `URP_Mobile` | Quality 레벨 PC·Mobile, 플랫폼별 기본값 지정 ([05_platform.md](05_platform.md)) |
| C# 테스트 | Unity Test Framework (EditMode·PlayMode) | |

## 4.6 개발 순서 (빌드 로드맵: Windows → Android → WebGL)

| 순서 | 작업 | 환경 | 프롬프트 |
|---|---|---|---|
| 1 | `sim/core` + 공통 스키마 `steps.json` + UT-1·7 | 클라우드 | 02_engine |
| 2 | 파우치 공정 12단계 + 방향표 UT-2~5 | 클라우드 | 02_engine |
| 3 | PyBaMM 성능 모델 + 계산표 생성기 + 보간기(Python) + IT-8, UT-6·9·11 | 클라우드 | 02_engine |
| 4 | 개발용 FastAPI + 프리셋 + 골든 벡터 + IT-1~4·6·7 | 클라우드 | 02_engine |
| 5 | 학습 콘텐츠 + IT-5 | 클라우드 | 03_content |
| 6 | Unity 파우치: C# 엔진 이식(IT-9), 가로 UI(구조는 반응형), 마우스 입력, URP_PC | 집 PC | 04_unity_pc |
| 7 | 각형·원통형: sim 모듈·계산 → content → Unity 설비 | 클라우드 → PC | 05_formats |
| 8 | **Windows 최종 테스트 + 압축 폴더 빌드** (AT-1~6) | 집 PC | 06_test_windows |
| 9 | Android: 세로 레이아웃 완성, 터치, URP_Mobile, 방향 규칙, APK | 집 PC | 07_android |
| 10 | WebGL: 아이폰 Safari 대응, 압축·호스팅 | 집 PC | 08_webgl |
| 11 | 기기별 최종 테스트 + `docs/INSTALL_GUIDE.md` (AT-7·8) | 집 PC | 09_release |
