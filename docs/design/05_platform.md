# 5. 플랫폼·반응형·배포 설계

> 상태: 승인 대기 · 작성 2026-12-14
> 원칙: **Windows 최종본(파우치·각형·원통형)을 먼저 완성**한다. 모바일은 지금 구조만 대비하고, 실제 작업은 Windows 완성 뒤에 한다.

## 5.1 빌드 로드맵

```mermaid
flowchart LR
  subgraph W["1단계 · Windows 최종본"]
    direction TB
    W1["파우치<br/>엔진 · 콘텐츠 · Unity"] --> W2["각형"] --> W3["원통형"] --> W4["Windows 테스트<br/>AT-1~6"] --> W5["압축 폴더 빌드"]
  end
  subgraph A["2단계 · Android"]
    direction TB
    A1["세로 레이아웃 완성"] --> A2["터치 입력"] --> A3["URP_Mobile 조정"] --> A4["APK 빌드<br/>폰 · 갤럭시탭 실기기"]
  end
  subgraph G["3단계 · WebGL"]
    direction TB
    G1["WebGL 빌드 설정"] --> G2["아이폰 Safari 확인"] --> G3["링크 공유"]
  end
  W --> A --> G --> R(["최종 테스트<br/>docs/INSTALL_GUIDE.md<br/>AT-7 · AT-8"])
```

## 5.2 지금(1단계)부터 대비하는 구조 vs 나중에 할 일

| 항목 | 1단계 Windows에서 할 것 | 2·3단계 모바일에서 할 것 |
|---|---|---|
| 계산 | `LocalSimBackend` 완성 (지인용 Windows 압축 폴더도 서버 없이 돌아야 하므로) | 모바일 성능 측정만 |
| UI | UI Toolkit으로 작성, 패널은 독립 컴포넌트, `LayoutController`가 USS 클래스(`landscape`/`portrait`)만 바꿈. 가로 배치 완성 | 세로 배치 USS 완성, 하단 시트 접기 동작 |
| 입력 | 모든 입력을 `InputRouter` 이벤트(Tap·Drag·Zoom)로만 받음. 마우스 구현 | 터치(EnhancedTouch) 구현 |
| 렌더링 | `URP_PC`, `URP_Mobile` 에셋과 Quality 레벨 2개 생성 | `URP_Mobile` 수치 조정, 프레임 측정 |
| 데이터 | `Resources/SimData` 로딩 (파일 경로 대신 Resources라 WebGL에서도 그대로 동작) | 없음 |
| 글자·버튼 | 최소 터치 영역 44px 기준으로 스타일 정의 | 실기기에서 크기 확인 |

## 5.3 화면 방향 규칙

```mermaid
flowchart TD
  S(["앱 시작 · 화면 크기 변경"]) --> P{"플랫폼?"}
  P -->|"Windows"| WIN["창 모드 가로 기본<br/>창 크기 바뀌면 비율로 판단"]
  P -->|"Android"| D{"화면 대각선 7인치 이상?<br/>Screen.dpi로 계산"}
  D -->|"예 · 갤럭시탭"| TAB["가로 고정<br/>LandscapeLeft · Right 자동 회전"]
  D -->|"아니오 · 폰"| PHONE["세로 고정<br/>Portrait"]
  P -->|"WebGL"| WEB["방향 고정 불가<br/>브라우저 화면 비율로 판단"]
  WIN --> R{"폭 > 높이?"}
  TAB --> R
  PHONE --> R
  WEB --> R
  R -->|"예"| L["가로 배치"]
  R -->|"아니오"| V["세로 배치"]
```

- `Screen.dpi`가 0을 주는 기기는 짧은 변 해상도로 대신 판단 (확인 필요)
- 아이폰 WebGL은 세로로 들고 쓰는 것을 기본으로 안내

## 5.4 반응형 배치

```mermaid
flowchart TB
  subgraph LAND["가로 · PC · 태블릿"]
    direction LR
    L1["상단 바<br/>난이도 · 형식 · 제작 버튼"]
    L2["공정 라인 뷰<br/>폭 약 62%"]
    L3["사이드 패널 약 38%<br/>탭: 조건 · 결과 · 비교 · 학습"]
    L1 --- L2 --- L3
  end
  subgraph PORT["세로 · 폰"]
    direction TB
    P1["상단 바<br/>형식 · 제작 버튼"]
    P2["공정 라인 뷰<br/>높이 약 45%"]
    P3["하단 시트<br/>탭: 조건 · 결과 · 비교 · 학습<br/>위로 끌어 펼치기 · 아래로 접기"]
    P1 --- P2 --- P3
  end
```

| 요소 | 가로 | 세로 |
|---|---|---|
| 조건 패널 | 사이드 패널 안 세로 목록 | 하단 시트, 기본 반쯤 펼침 |
| 결과 대시보드 | 곡선 + 지표 2열 | 곡선 위, 지표 1열 스크롤 |
| 비교 화면 | A·B 표 나란히 + 곡선 겹치기 | 표 1개(A, B, 차이 열) + 곡선 겹치기 |
| 학습 카드 | 사이드 패널 | 하단 시트 전체 펼침 |
| 미리보기 화살표 | 라인 뷰 위 해당 설비 옆에 표시 | 같음 + 시트 상단 요약 1줄 |

## 5.5 입력 대응

| 동작 | 마우스 (Windows) | 터치 (Android·WebGL) | `InputRouter` 이벤트 |
|---|---|---|---|
| 설비 선택 | 왼쪽 클릭 | 탭 | `OnTap(screenPos)` → 레이캐스트 |
| 화면 이동 | 오른쪽·가운데 버튼 드래그, 또는 빈 곳 왼쪽 드래그 | 한 손가락 드래그 | `OnDrag(delta)` |
| 확대·축소 | 휠 | 두 손가락 핀치 | `OnZoom(factor, pivot)` |
| 슬라이더 | 드래그 | 드래그 (UI가 먼저 입력을 가져감) | UI Toolkit 기본 |
| 시점 초기화 | 더블클릭 빈 곳 | 두 번 탭 빈 곳 | `OnResetView` |

- UI 위 입력은 월드로 넘기지 않는다 (패널 위 드래그가 카메라를 움직이지 않게)
- 이동 거리 10px 이하 + 0.3초 이하 → Tap, 그 외 → Drag (기기 dpi로 보정)

## 5.6 URP 품질 프로필

| 항목 | `URP_PC` | `URP_Mobile` (2단계에서 조정) |
|---|---|---|
| Quality 레벨 기본 | Windows | Android, WebGL |
| MSAA | 4x | 끔 또는 2x |
| 그림자 | 소프트, 해상도 2048 | 하드, 해상도 512, 거리 짧게 |
| HDR · 후처리 | 켬 (블룸 약하게) | 끔 |
| Render Scale | 1.0 | 0.8~1.0 (기기 측정 후) |
| 목표 프레임 | 60fps | 30fps (`Application.targetFrameRate`) |
| 설비 모델 | 기본 도형 → 나중에 Blender 모델 | 같은 모델, 폴리곤 적은 LOD 사용 |

## 5.7 배포 (스토어 없음, 지인 공유)

| 대상 | 빌드 결과 | 공유 방법 | 주의 |
|---|---|---|---|
| Windows PC | `Builds/Windows/` 폴더를 zip으로 압축 | 클라우드 드라이브·메신저로 zip 전달 | 서명 없는 exe라 Windows SmartScreen 경고 → "추가 정보 → 실행" 안내 |
| Android 폰·태블릿 | `Builds/Android/BatteryFactory.apk` (IL2CPP, ARM64) | APK 파일 전달 | "출처를 알 수 없는 앱 설치" 허용 안내. 서명 키(keystore)는 저장소에 올리지 않고 PC에만 보관 |
| 아이폰 | `Builds/WebGL/` 폴더 | 웹 호스팅 링크 공유 | 호스팅 위치는 3단계에서 결정 (확인 필요: GitHub Pages·itch.io 등). 압축 형식은 호스팅이 지원하는 방식으로 (Decompression Fallback) |

- 빌드 결과(`Builds/`)는 git에 올리지 않는다 (`.gitignore`)
- 모든 빌드에 버전 번호 표시 (메인 메뉴 구석), 지인 피드백 받을 때 버전 확인용
- 설치·실행 방법은 최종 테스트 단계에서 `docs/INSTALL_GUIDE.md`로 정리 (기기별 화면 순서, 경고 대처, 문제 해결)

## 5.8 플랫폼 테스트 기준 (요약)

| 수준 | ID | 내용 |
|---|---|---|
| 인수 | AT-7, AT-8 | [01_requirements.md](01_requirements.md) |
| 시스템 | ST-4, ST-10~12 | [02_flow.md](02_flow.md) |
| 통합 | IT-12, IT-13 | [03_structure.md](03_structure.md) |
| 단위 | UT-13~15 | [04_detail.md](04_detail.md) |
| 성능 | — | PC 60fps / 모바일 30fps 이상, Simulate 0.5초 이하 (기기별 측정 표) |
