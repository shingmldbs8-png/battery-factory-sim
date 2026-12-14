# 3. 기능·구조 설계 (짝: 통합 테스트)

> 상태: 승인 대기 · 작성 2026-12-14 · 개정: 오프라인·멀티플랫폼 반영

## 3.0 핵심 구조 결정: 두 엔진, 한 스키마

| 구분 | Python `sim/` | Unity 내장 엔진 (C#) |
|---|---|---|
| 역할 | **기준 구현**, PyBaMM 계산표 생성, 테스트 기준값(골든 벡터) 생성, 개발용 FastAPI | **게임 실행 시 실제 계산** (Windows·Android·WebGL 공통, 오프라인) |
| 공정 모델 | 경험식 원본 (pytest로 방향표 검증) | 같은 경험식을 C#으로 이식 |
| 성능 모델 | PyBaMM DFN 직접 계산 (SPMe에서 변경, docs/models.md 5절) | 사전 계산표 보간 |
| 공유 데이터 | `sim/data/steps.json`(입력 범위·방향표·계수), `presets.json`, 계산표, `content/` | 빌드 전에 `Assets/Resources/SimData/`로 복사해 그대로 읽음 |
| 일치 보장 | 골든 벡터 JSON 내보내기 | EditMode 테스트로 골든 벡터와 비교 (허용 오차 1%) |

이유: 지인에게 압축 폴더·APK·WebGL 링크로 줄 때 Python 설치를 요구할 수 없고, WebGL은 로컬 서버를 띄울 수 없다.
`docs/api.md` 스키마는 그대로 두고 **Unity 안의 `ISimBackend` 인터페이스 계약**으로도 쓴다. `LocalSimBackend`(기본)와 `HttpSimBackend`(에디터 개발용, Python 결과 대조)가 같은 계약을 따른다.

## 3.1 기능 목록

우선순위: P1 = 첫 완주에 꼭 필요 / P2 = 인수 기준에 필요 / P3 = 있으면 좋음. 단계: W = Windows, M = 모바일(Android·WebGL)

| ID | 기능 | 위치 | 구분 | 우선 | 단계 |
|---|---|---|---|---|---|
| F-01 | `ProcessStep` 인터페이스 · 레지스트리 · `ProcessChain` (형식별 체인) | sim | 필수 | P1 | W |
| F-02 | 전극 공정 3종(믹싱, 코팅·건조, RS) × 극성 | sim | 필수 | P1 | W |
| F-03 | 파우치 조립(N·D, 라미·스택, AZS, PKG) | sim | 필수 | P1 | W |
| F-04 | 활성화(주액, 포메이션, 에이징·디개싱) | sim | 필수 | P1 | W |
| F-05 | `PerformanceModel`: PyBaMM DFN 0.2C·1C·2C | sim | 필수 | P1 | W |
| F-06 | 에너지밀도 추정(형식별 질량·부피 구성표) | sim | 필수 | P1 | W |
| F-07 | 모든 결과에 `Metric`(값·단위·confidence·sources) | sim | 필수 | P1 | W |
| F-08 | 추천 프리셋 3종 × 형식 | sim | 필수 | P1 | W |
| F-09 | Preview: 방향표 기반 빠른 미리보기 | sim | 필수 | P1 | W |
| F-10 | **PyBaMM 사전 계산표 생성기** `tools/build_tables.py` | sim | 필수 | P1 | W |
| F-11 | **골든 벡터 내보내기** `tools/export_golden.py` | sim | 필수 | P1 | W |
| F-12 | 수명 경향(사이클-용량유지율, trend) | sim | 필수 | P2 | W |
| F-13 | Compare: 두 세트 비교 | sim | 필수 | P2 | W |
| F-14 | 개발용 FastAPI 서버 (`docs/api.md`) | sim | 필수 | P2 | W |
| F-15 | 각형 조립 모듈(와인딩·스택, 핫프레스, 캔·캡 용접, 밀봉 핀) | sim | 필수 | P2 | W |
| F-16 | 원통형 조립 모듈(와인딩, 캔·탭 용접, 비딩, 크림핑) | sim | 필수 | P2 | W |
| F-17 | 출처 목록 `sources.json` | content | 필수 | P1 | W |
| F-18 | 학습 카드 3단계 + "이걸 바꾸면?" 카드 (형식별 공정 포함) | content | 필수 | P2 | W |
| F-19 | 퀴즈(단계별 3문항 이상, 해설) | content | 필수 | P2 | W |
| F-20 | 용어집(한·영) | content | 선택 | P3 | W |
| F-21 | **`LocalSimBackend`**: C# 공정 체인 + 계산표 보간 | Unity | 필수 | P1 | W |
| F-22 | `HttpSimBackend` (에디터 전용, Python 대조) | Unity | 선택 | P3 | W |
| F-23 | 메인 메뉴 · 난이도 · 셀 형식 선택 | Unity | 필수 | P1 | W |
| F-24 | 공장 라인 씬(아이소메트릭, 형식별 설비 배치) | Unity | 필수 | P1 | W |
| F-25 | 조건 패널(슬라이더, 추천 범위, 미리보기 화살표) | Unity | 필수 | P1 | W |
| F-26 | 결과 대시보드(곡선, 지표, 리스크, 신뢰도 배지) | Unity | 필수 | P1 | W |
| F-27 | 비교 화면(표 + 곡선 겹치기) | Unity | 필수 | P2 | W |
| F-28 | 학습 패널(카드·퀴즈) | Unity | 필수 | P2 | W |
| F-29 | 수식·출처 보기(고급) | Unity | 필수 | P2 | W |
| F-30 | **`LayoutController`**: 가로/세로 배치 전환 (UI Toolkit USS 클래스) | Unity | 필수 | P1 구조 / P2 세로 | W 구조, M 세로 완성 |
| F-31 | **`InputRouter` + `CameraController`**: 마우스·터치 통합 (줌·이동·선택) | Unity | 필수 | P1 마우스 / P2 터치 | W 마우스, M 터치 |
| F-32 | **URP 품질 프로필** PC·Mobile 분리 | Unity | 필수 | P2 | W 생성, M 조정 |
| F-33 | 기기 방향 규칙(태블릿 가로 고정, 폰 세로 고정) | Unity | 필수 | P2 | M |
| F-34 | 설비 애니메이션(롤·시트 이동) | Unity | 선택 | P2 | W |
| F-35 | 이어하기 저장 | Unity | 선택 | P3 | W |
| F-36 | 고급 미션(목표 스펙 맞추기) | Unity+sim | 선택 | P3 | W |
| F-37 | 빌드 3종(Windows zip, Android APK, WebGL) + `docs/INSTALL_GUIDE.md` | 전체 | 필수 | P2 | W → M |

## 3.2 모듈 구조

```mermaid
flowchart LR
  subgraph P["Python sim · 개발 도구 · sim/"]
    direction TB
    PSteps["process/*<br/>공정 모듈 · 형식별"]
    PChain["core/ProcessChain"]
    PPerf["perf/PerformanceModel"]
    PBM["PyBaMM DFN<br/>Chen2020"]
    PData["data/steps.json<br/>presets.json"]
    PTab["tools/build_tables.py"]
    PGold["tools/export_golden.py"]
    PApp["app.py FastAPI<br/>개발용"]
  end
  subgraph CT["content · content/"]
    direction TB
    CCards["공정별 카드·퀴즈 JSON"]
    CSrc["sources.json"]
    CGl["glossary.json"]
  end
  subgraph BD["빌드 전 동기화 · tools/sync_unity_data"]
    SYNC["SimData 복사"]
  end
  subgraph U["Unity 6 · unity/BatteryFactory"]
    direction TB
    subgraph UUI["UI · UI Toolkit"]
      UMenu["MainMenu"]
      UCond["ConditionPanel"]
      URes["ResultDashboard"]
      UCmp["CompareView"]
      ULearn["LearningPanel"]
      ULay["LayoutController<br/>가로 · 세로"]
    end
    subgraph UWorld["월드 · 입력"]
      ULine["FactoryLine<br/>ProcessStationView"]
      UIn["InputRouter<br/>마우스 · 터치"]
      UCam["CameraController<br/>정사영 줌 · 이동"]
      UQ["QualityProfile<br/>URP_PC · URP_Mobile"]
    end
    subgraph USim["시뮬레이션"]
      UIf["ISimBackend<br/>= docs/api.md"]
      ULocal["LocalSimBackend"]
      UChain["ProcessChainCs<br/>C# 공정 모델"]
      UInterp["PerfTableInterpolator"]
      UHttp["HttpSimBackend<br/>에디터 전용"]
    end
    URes2[("Resources/SimData<br/>steps · presets · 계산표 · content")]
    USess["GameSession · SaveSystem"]
  end
  PSteps --> PChain --> PPerf --> PBM
  PData --> PSteps
  PTab --> PPerf
  PGold --> PChain
  PApp --> PChain
  PSteps -.->|"출처 id"| CSrc
  CCards -.->|"방향 일치 검사"| PData
  PTab -->|"계산표"| SYNC
  PGold -->|"골든 벡터"| SYNC
  PData --> SYNC
  CCards --> SYNC
  SYNC --> URes2
  UMenu --> USess
  ULay --> UCond
  ULay --> URes
  UIn --> UCam
  UIn --> ULine
  ULine --> UCond
  ULine --> ULearn
  UCond --> UIf
  URes --> UIf
  UCmp --> UIf
  ULearn --> UIf
  UIf --> ULocal
  UIf -.-> UHttp
  UHttp -.->|"HTTP :8000"| PApp
  ULocal --> UChain
  ULocal --> UInterp
  UChain --> URes2
  UInterp --> URes2
```

### 공정 모듈 목록 (`sim/process/`, C#도 같은 이름)

| step id | 형식 | 주요 출력 |
|---|---|---|
| `cathode/anode.mixing` | 공통 | 점도 경향, 분산도 지수, 응집 리스크 |
| `cathode/anode.coating` | 공통 | 로딩·두께, 편차, 바인더 마이그레이션·크랙 리스크 |
| `cathode/anode.rs` | 공통 | 두께, 공극률, 밀도, 입자 깨짐·버 리스크 |
| `nd` | 파우치 (각형은 노칭만) | 버·분진 리스크, 잔류 수분 |
| `lami_stack` / `azs` | 파우치 (각형 스택형도 재사용) | 오버행 마진, 정렬·단락 리스크, 접착력 |
| `pkg` | 파우치 | 실링 강도, 누액 리스크, 외형 치수 |
| `winding` | 각형·원통형 | 젤리롤 정렬(텔레스코핑) 리스크, 권취 장력 → 주름 리스크, 지름·두께 |
| `can_assembly` | 각형·원통형 | 탭 용접 저항 경향, 비딩·캡 용접 불량 리스크 |
| `cell_drying` | 각형·원통형 | 잔류 수분 (캔 상태 진공 건조) |
| `filling` | 공통 | 전해액량, 함침도 (원통형·각형은 함침 시간 더 김) |
| `formation` | 공통 | ICE, SEI 품질, 가스량 |
| `aging_degassing` | 공통 (각형·원통형은 디개싱 대신 밀봉) | 함침 보정, 가스, OCV 선별 경향 |

## 3.3 통합 테스트 기준

| ID | 연결 | 합격 조건 | 단계 |
|---|---|---|---|
| IT-1 | 프리셋 → `ProcessChain` (형식별) | 모든 단계 실행, `CellDesign` 필드 누락 0 | W |
| IT-2 | `ProcessChain` → `PerformanceModel` → PyBaMM | 3개 C-rate 결과, 용량 0.2C ≥ 1C ≥ 2C, 곡선 단조 감소 | W |
| IT-3 | FastAPI ↔ 엔진 | 모든 응답이 `docs/api.md` 스키마 통과, 모든 Metric에 confidence·sources | W |
| IT-4 | Preview ↔ Simulate | 경향 시나리오 14개에서 미리보기 방향 = 실제 결과 차이 방향 | W |
| IT-5 | content ↔ sim | "이걸 바꾸면?" 카드 방향 = `steps.json` 방향표 | W |
| IT-6 | 캐시 (Python) | 같은 요청 두 번 → 두 번째 `cached: true`, 0.1초 이하 | W |
| IT-7 | 적층·형식 전환 | 파우치 `lami_stack`/`azs`, 각형, 원통형 체인 모두 완주 | W |
| IT-8 | **계산표 ↔ PyBaMM** | 격자 사이 검증점 30개에서 NFR-9 기준(용량 2%, 전압 평균 20mV) 이내 | W |
| IT-9 | **C# 엔진 ↔ Python 엔진** | 골든 벡터 50세트 이상에서 모든 출력 1% 이내, 방향표 100% 일치 | W |
| IT-10 | **동기화** | `Resources/SimData`의 파일 해시 = `sim/data`·계산표·`content` 원본 해시 | W |
| IT-11 | `HttpSimBackend` ↔ 서버 (에디터) | C# 모델 역직렬화 성공, 서버 꺼짐 시 `LocalSimBackend`로 전환 | W |
| IT-12 | `LayoutController` ↔ 모든 패널 | 가로·세로 전환 후 모든 패널 접근 가능, 입력 값 유지 | W 구조, M |
| IT-13 | `InputRouter` ↔ 카메라·설비 | 마우스와 터치 시뮬레이션 입력이 같은 동작 이벤트 발생 | W 마우스, M 터치 |
