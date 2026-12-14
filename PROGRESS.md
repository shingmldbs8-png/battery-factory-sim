# PROGRESS — 인수인계

## 현재 단계
V모델 설계 1~4단계 작성 완료 → **사용자 승인 대기** (승인 전 기능 코드 작성 금지)

## 완료
- 2026-12-14 설정 파일: CLAUDE.md, .claude/settings.json(자동 git pull), .gitignore, PC 세팅 문서, prompts/02~05
- 2026-12-14 설계: docs/design/01_requirements.md, 02_flow.md, 03_structure.md, 04_detail.md, docs/api.md (Mermaid 6개 렌더링 검사 통과)

## 다음 할 일
1. 설계 승인 받기 (수정 요청 있으면 반영 후 다시 커밋)
2. 승인 후 `prompts/02_engine.md` 진행: sim/core → 공정 모듈 → PyBaMM 성능 모델 → FastAPI

## 막힌 것·확인 필요
- 경향 시나리오 TS-10(포메이션 C-rate↑ → ICE↓)은 논문마다 결론이 달라 trend + "확인 필요"로 둠
- api.md의 조건 숫자는 자리 표시용. 실제 기본값·범위는 엔진 구현 때 공개 출처와 함께 확정
- PyBaMM 버전, SPMe 3개 C-rate 계산 시간(3초 이내 여부)은 구현 때 측정

## PC에서 확인할 것
- docs/PC_SETUP_WINDOWS.md 1~8번 (Unity는 엔진 완성 후)
- 6번 clone 주소: https://github.com/shingmldbs8-png/battery-factory-sim.git

## 다음 세션 시작 명령
- 승인 전: "PROGRESS.md 읽고 설계 검토 이어서 해줘"
- 승인 후: "prompts/02_engine.md 진행해줘"
