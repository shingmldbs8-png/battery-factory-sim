# PROGRESS — 인수인계

## 현재 단계
V모델 설계 1~5단계 작성 완료 (모바일 대응 반영) → **사용자 승인 대기** (승인 전 기능 코드 작성 금지)

## 빌드 로드맵 (Windows → Android → WebGL)

| 단계 | 내용 | 프롬프트 | 환경 | 상태 |
|---|---|---|---|---|
| 0 | 설계 (V모델 1~4 + 플랫폼) | — | 클라우드 | 승인 대기 |
| 1-1 | Python 엔진(파우치) + 계산표 + 골든 벡터 | 02_engine | 클라우드 | 대기 |
| 1-2 | 학습 콘텐츠 | 03_content | 클라우드 | 대기 |
| 1-3 | Unity 파우치 (오프라인 엔진, 가로 UI, 마우스, 모바일 구조 대비) | 04_unity_pc | 집 PC | 대기 |
| 1-4 | 각형 → 원통형 | 05_formats | 클라우드 → PC | 대기 |
| 1-5 | **Windows 최종 테스트 + zip 빌드** | 06_test_windows | 집 PC | 대기 |
| 2 | **Android APK** (세로 UI, 터치, URP_Mobile) | 07_android | 집 PC | 대기 |
| 3 | **WebGL** (아이폰 지인용, 호스팅) | 08_webgl | 집 PC | 대기 |
| 4 | 기기별 최종 테스트 + `docs/INSTALL_GUIDE.md` | 09_release | 집 PC | 대기 |

## 완료
- 2026-12-14 설정 파일: CLAUDE.md, .claude/settings.json(자동 git pull), .gitignore, PC 세팅 문서, prompts
- 2026-12-14 설계 1~4: docs/design/01~04, docs/api.md
- 2026-12-14 모바일 대응 반영: 오프라인 내장 엔진 구조(Python = 기준 구현·계산표 생성, Unity = C# 이식 + 계산표 보간), 05_platform.md(반응형·입력·URP 프로필·배포), 세 형식 범위, prompts 05~09 추가 (05_test → 06_test_windows로 이름 변경)

## 다음 할 일
1. 설계 승인 받기 (수정 요청 있으면 반영 후 다시 커밋)
2. 승인 후 `prompts/02_engine.md` 진행

## 막힌 것·확인 필요
- TS-10(포메이션 C-rate↑ → ICE↓)은 논문마다 결론이 달라 trend + "확인 필요"
- api.md의 조건 숫자·계산표 축 값은 자리 표시용. 구현 때 공개 출처와 계산 시간 보고 확정
- 계산표 생성 시간(약 15~30분 예상)과 보간 오차는 02_engine에서 측정
- Newtonsoft Json의 IL2CPP 코드 제거 문제(`link.xml`) — Android·WebGL 단계에서 확인
- WebGL 호스팅 위치(GitHub Pages·itch.io 등) — 08_webgl에서 결정
- 각형·원통형 세부 공정 순서 — 05_formats에서 공개 자료로 확정

## PC에서 확인할 것
- docs/PC_SETUP_WINDOWS.md 1~8번 (Unity는 엔진 완성 후, 모듈은 Windows Build Support만 먼저)
- 6번 clone 주소: https://github.com/shingmldbs8-png/battery-factory-sim.git

## 다음 세션 시작 명령
- 승인 전: "PROGRESS.md 읽고 설계 검토 이어서 해줘"
- 승인 후: "prompts/02_engine.md 진행해줘"
