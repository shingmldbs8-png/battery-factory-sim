# 4. 상세 설계 (짝: 단위 테스트)

> 상태: 최종 승인 대기 · 작성 2026-12-14 · API 스키마는 [`docs/api.md`](../api.md)

## 4.1 시퀀스: 미리보기와 제작

```mermaid
sequenceDiagram
  autonumber
  actor Player as 플레이어
  participant U as Unity<br/>ConditionPanel · ResultDashboard
  participant A as FastAPI<br/>app.py
  participant C as ProcessChain<br/>공정 모델
  participant P as PerformanceModel
  participant K as Cache
  participant B as PyBaMM SPMe

  Player->>U: 게임 시작
  U->>A: GET /health
  alt 서버 응답 없음
    U-->>Player: 서버 꺼짐 안내
  else 정상
    A-->>U: status ok
  end

  Player->>U: 슬라이더 변경 (양극 압연 압력)
  U->>A: POST /preview {base, change}
  A->>C: step.trends() 조회 + 경험식 1회 계산
  C-->>A: 영향 지표, 방향, 크기
  A-->>U: effects ↑↓→ 순위 (0.3초 이하)
  U-->>Player: 영향 지표에 화살표 표시

  Player->>U: 제작 버튼
  U->>A: POST /simulate {conditions}
  A->>A: Pydantic 검증
  alt 하드 한계 밖
    A-->>U: 422 out_of_range
  else 정상
    loop 12개 공정 순서대로
      A->>C: step.run(state)
      C-->>A: state + outputs + risks
    end
    A->>P: evaluate(CellDesign)
    P->>K: get(design_hash)
    alt 캐시 있음
      K-->>P: Performance
    else 캐시 없음
      loop 0.2C, 1C, 2C
        P->>B: 파라미터 매핑 후 solve
        B-->>P: 전압-용량 곡선
      end
      P->>K: put(design_hash)
    end
    P-->>A: Performance + 수명 경향
    A-->>U: SimulateResponse
    U-->>Player: 결과 대시보드 + 신뢰도 배지
  end
```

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
| UT-9 | 응답 시간 | `/preview` ≤ 0.3초, `/simulate` 캐시 미스 ≤ 3초(측정 보고), 히트 ≤ 0.1초 |
| UT-10 | C# `ApiClient` (PC) | Unity EditMode 테스트로 샘플 JSON 역직렬화 |

## 4.5 기술 스택 (확정)

| 영역 | 선택 | 메모 |
|---|---|---|
| 시뮬레이션 | Python 3.11+, PyBaMM, NumPy | SPMe, `Chen2020`. 버전은 설치 시 고정 |
| 서버 | FastAPI + Uvicorn + Pydantic v2 | localhost:8000 |
| 테스트 | pytest, httpx(TestClient) | |
| 게임 | Unity 6 LTS, URP, C#, Newtonsoft Json(com.unity.nuget.newtonsoft-json) | JsonUtility는 dict 미지원이라 Newtonsoft 사용 |
| 차트 | Unity UI LineRenderer 기반 자체 구현 | 외부 에셋 없이 시작 |

## 4.6 개발 순서

| 순서 | 작업 | 환경 | 프롬프트 |
|---|---|---|---|
| 1 | `sim/core`: Metric, CellState, CellDesign, ProcessStep, ProcessChain + UT-1·7 | 클라우드 | 02_engine |
| 2 | 전극 공정 3종 → 조립 4종 → 활성화 3종 + UT-2~5 | 클라우드 | 02_engine |
| 3 | PerformanceModel(PyBaMM) + 캐시 + 응답 시간 측정 + UT-6·9 | 클라우드 | 02_engine |
| 4 | FastAPI 엔드포인트 + 프리셋 + UT-8, IT-1~4·6·7 | 클라우드 | 02_engine |
| 5 | `docs/models.md`, `content/sources.json` | 클라우드 | 02_engine |
| 6 | 학습 콘텐츠 + IT-5 | 클라우드 | 03_content |
| 7 | Unity 화면 + IT-8, UT-10 | 집 PC | 04_unity_pc |
| 8 | 시스템·인수 테스트, 빌드 | 집 PC | 05_test |
