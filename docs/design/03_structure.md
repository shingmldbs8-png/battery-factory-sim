# 3. 기능·구조 설계 (짝: 통합 테스트)

> 상태: 승인 대기 · 작성 2026-12-14

## 3.1 기능 목록

우선순위: P1 = 첫 완주에 꼭 필요 / P2 = 인수 기준에 필요 / P3 = 있으면 좋음

| ID | 기능 | 위치 | 구분 | 우선순위 |
|---|---|---|---|---|
| F-01 | `ProcessStep` 인터페이스 · 레지스트리 · `ProcessChain` | sim | 필수 | P1 |
| F-02 | 전극 공정 3종(믹싱, 코팅·건조, RS) × 극성(양극·음극) | sim | 필수 | P1 |
| F-03 | 조립 공정(N·D, 라미·스택, AZS, PKG) | sim | 필수 | P1 |
| F-04 | 활성화 공정(주액, 포메이션, 에이징·디개싱) | sim | 필수 | P1 |
| F-05 | `PerformanceModel`: PyBaMM SPMe 0.2C·1C·2C | sim | 필수 | P1 |
| F-06 | 에너지밀도 추정(질량·부피 구성표) | sim | 필수 | P1 |
| F-07 | 모든 결과에 `Metric`(값·단위·confidence·sources) | sim | 필수 | P1 |
| F-08 | 추천 프리셋 3종(균형형·고에너지형·고출력형) | sim | 필수 | P1 |
| F-09 | `/preview` 방향표 기반 빠른 미리보기 | sim | 필수 | P1 |
| F-10 | PyBaMM 결과 캐시 (+필요 시 사전 계산 표) | sim | 필수 | P2 |
| F-11 | 수명 경향(사이클-용량유지율, trend) | sim | 필수 | P2 |
| F-12 | `/compare` 두 세트 비교 | sim | 필수 | P2 |
| F-13 | 출처 목록 `sources.json` | content | 필수 | P1 |
| F-14 | 학습 카드 3단계 + "이걸 바꾸면?" 카드 | content | 필수 | P2 |
| F-15 | 퀴즈(단계별 3문항 이상, 해설) | content | 필수 | P2 |
| F-16 | 용어집(한·영) | content | 선택 | P3 |
| F-17 | 메인 메뉴 · 난이도 선택 | Unity | 필수 | P1 |
| F-18 | 공장 라인 씬(아이소메트릭, 기본 도형 설비 12개) | Unity | 필수 | P1 |
| F-19 | 조건 패널(슬라이더, 추천 범위, 미리보기 화살표) | Unity | 필수 | P1 |
| F-20 | 결과 대시보드(곡선, 지표, 리스크, 신뢰도 배지) | Unity | 필수 | P1 |
| F-21 | 서버 꺼짐·지연 안내 | Unity | 필수 | P1 |
| F-22 | 비교 화면(표 + 곡선 겹치기) | Unity | 필수 | P2 |
| F-23 | 학습 패널(카드·퀴즈) | Unity | 필수 | P2 |
| F-24 | 수식·출처 보기(고급) | Unity | 필수 | P2 |
| F-25 | 설비 애니메이션(롤·시트 이동) | Unity | 선택 | P2 |
| F-26 | 이어하기 저장 | Unity | 선택 | P3 |
| F-27 | 고급 미션(목표 스펙 맞추기) | Unity+sim | 선택 | P3 |

## 3.2 모듈 구조

```mermaid
flowchart LR
  subgraph U["Unity 6 · unity/BatteryFactory"]
    direction TB
    UMenu["MainMenu 씬<br/>난이도 · 이어하기"]
    ULine["FactoryLine 씬<br/>ProcessStationView × 12"]
    UCond["ConditionPanel"]
    URes["ResultDashboard"]
    UCmp["CompareView"]
    ULearn["LearningPanel"]
    USess["GameSession · SaveSystem"]
    UApi["ApiClient<br/>UnityWebRequest async"]
    UModel["Api Models<br/>= docs/api.md"]
  end
  subgraph P["Python sim · sim/"]
    direction TB
    PApp["app.py FastAPI"]
    PSch["api/schemas.py<br/>Pydantic"]
    PChain["core/chain.py<br/>ProcessChain"]
    PReg["process/registry.py"]
    PSteps["process/*<br/>12개 공정 모듈"]
    PPrev["preview.py"]
    PCmp["compare.py"]
    PPerf["perf/PerformanceModel"]
    PCache["perf/cache.py"]
    PBM["PyBaMM SPMe<br/>Chen2020"]
    PPre["data/presets.json"]
  end
  subgraph CT["content · content/"]
    direction TB
    CCards["공정별 카드·퀴즈 JSON"]
    CGl["glossary.json"]
    CSrc["sources.json"]
  end
  UMenu --> USess
  ULine --> UCond
  ULine --> ULearn
  UCond --> UApi
  URes --> UApi
  UCmp --> UApi
  ULearn --> UApi
  USess --> UApi
  UApi --> UModel
  UApi -->|"HTTP JSON :8000"| PApp
  PApp --> PSch
  PApp --> PChain
  PApp --> PPrev
  PApp --> PCmp
  PApp --> PPre
  PApp --> CCards
  PChain --> PReg --> PSteps
  PPrev --> PReg
  PCmp --> PChain
  PChain -->|"CellDesign"| PPerf
  PPerf --> PCache
  PPerf --> PBM
  PSteps -.->|"출처 id"| CSrc
  CCards -.->|"방향 일치 검사"| PSteps
  CCards -.-> CGl
```

### 공정 모듈 목록 (`sim/process/`)

| step id | 모듈 | 극성 재사용 | 주요 출력 |
|---|---|---|---|
| `cathode.mixing` / `anode.mixing` | mixing.py | 예 | 점도 경향, 분산도 지수, 응집 리스크 |
| `cathode.coating` / `anode.coating` | coating.py | 예 | 로딩·두께, 편차, 바인더 마이그레이션·크랙 리스크 |
| `cathode.rs` / `anode.rs` | roll_slit.py | 예 | 두께, 공극률, 밀도, 입자 깨짐·버 리스크 |
| `nd` | notching_drying.py | 양극·음극 함께 | 버·분진 리스크, 잔류 수분 |
| `lami_stack` 또는 `azs` | lami_stack.py / azs.py | — | 오버행 마진, 정렬·단락 리스크, 접착력 |
| `pkg` | packaging.py | — | 실링 강도, 누액 리스크, 외형 치수 |
| `filling` | filling.py | — | 전해액량, 함침도 |
| `formation` | formation.py | — | ICE, SEI 품질, 가스량 |
| `aging_degassing` | aging_degassing.py | — | 함침도 보정, 가스 제거, OCV 선별 경향 |

## 3.3 통합 테스트 기준

| ID | 연결 | 합격 조건 |
|---|---|---|
| IT-1 | 프리셋 → `ProcessChain` 12단계 | 모든 단계 실행, `CellDesign` 필드 누락 0, 단위·범위 정상 |
| IT-2 | `ProcessChain` → `PerformanceModel` → PyBaMM | 3개 C-rate 결과, 용량 0.2C ≥ 1C ≥ 2C, 전압 곡선 단조 감소 |
| IT-3 | FastAPI ↔ 엔진 | 모든 응답이 `docs/api.md` 스키마(Pydantic) 통과, 모든 Metric에 confidence·sources |
| IT-4 | `/preview` ↔ `/simulate` | 경향 시나리오 14개에서 미리보기 방향 = 두 번 실행한 실제 결과 차이 방향 |
| IT-5 | content ↔ sim | "이걸 바꾸면?" 카드 방향 = `trends()` 방향, 출처 id가 sources.json에 존재 |
| IT-6 | 캐시 | 같은 요청 두 번 → 두 번째 `cached: true`, 0.1초 이하 |
| IT-7 | 적층 방식 전환 | `lami_stack`/`azs` 중 하나만 체인에 포함, 둘 다 완주 |
| IT-8 | Unity `ApiClient` ↔ 서버 (PC) | C# 모델 역직렬화 성공, 10초 시간 초과, 서버 꺼짐 시 안내 화면 |
