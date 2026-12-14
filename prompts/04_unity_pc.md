(집 Windows PC에서 실행) PROGRESS.md를 읽고 Unity 2.5D 화면을 **파우치 형식**으로 만들어줘. 게임은 서버 없이 오프라인으로 돌아가야 하고, 모바일은 아직 만들지 않지만 구조는 대비해줘 (docs/design/05_platform.md 5.2 표).

0. 사전 점검: git, python, uv, claude, Unity 버전과 최신 코드 pull 여부를 확인 명령으로 점검해서 표로 보여줘. docs/PC_SETUP_WINDOWS.md에서 빠진 단계가 있으면 하나씩 안내
1. Python(개발 도구): `.venv` 활성화 → `python -m sim.tools.sync_unity_data`로 `Assets/Resources/SimData/` 동기화. 대조용 서버를 한 번에 켜는 `run_server.ps1`도 만들어줘 (`uvicorn sim.app:app --port 8000`)
2. Unity: 내가 Unity Hub로 `unity/BatteryFactory` 프로젝트를 만들고 MCP for Unity를 설치하면 연결 상태를 확인해줘. 안 되면 PC_SETUP 10번 순서로 같이 해결. 패키지: Input System, Newtonsoft Json, Unity Test Framework
3. 내장 엔진 (C#): `ISimBackend`(docs/api.md 계약), `LocalSimBackend`, `ProcessChainCs`(파우치 공정 12단계, `steps.json` 계수 사용), `PerfTableInterpolator`. EditMode 테스트로 골든 벡터와 1% 이내(IT-9), 보간 단위 테스트(UT-11). `HttpSimBackend`는 에디터 전용으로 Python 결과 대조
4. 화면 (MCP로 씬 구성, UI는 UI Toolkit)
   - 메인 메뉴: 난이도(초급·중급·고급), 셀 형식(지금은 파우치만 활성, 각형·원통형은 "준비 중"), 이어하기, 버전 표시
   - 공장 라인 씬: 정사영 아이소메트릭 카메라. 양극 라인(위)·음극 라인(아래) → 조립 → 활성화 순으로 설비를 기본 도형으로 배치(믹서, 코터+건조로, 롤프레스, 슬리터, 노칭기, 스태커/AZS, 파우치 실링기, 주액기, 충방전기). 전극 롤·시트 이동 애니메이션. 설비를 클릭하면 조건 패널
   - 조건 패널: 슬라이더 + 단위 + 추천 범위. 값을 바꾸면 `Preview`로 영향 지표에 ↑↓→ 표시
   - 결과 대시보드: 방전 곡선(0.2C·1C·2C, Painter2D), 용량·에너지밀도·ICE·불량 리스크, confidence 배지, 이전 결과와 비교
   - 학습 패널: content의 카드·퀴즈를 난이도별로
5. 모바일 대비 구조 (지금은 가로·마우스만 완성)
   - `LayoutController`: 화면 비율로 `landscape`/`portrait` USS 클래스 전환. 가로 배치 완성, 세로 USS는 빈 틀만
   - `InputRouter` + `CameraController`: Tap·Drag·Zoom 이벤트로만 입력 처리. 마우스(클릭, 드래그, 휠) 구현, 터치는 인터페이스만
   - URP 에셋 `URP_PC`, `URP_Mobile`과 Quality 레벨 2개 생성, 플랫폼별 기본값 지정 (Mobile 수치는 05_platform 5.6 초안대로만)
   - 버튼·슬라이더 최소 크기 44px
6. 플레이 테스트(오프라인 확인 포함) 후 스크린샷을 보여주고 PROGRESS.md 갱신 → 커밋·푸시
