(집 Windows PC에서 실행) PROGRESS.md를 읽고 Unity 2.5D 화면을 만들어줘.

0. 사전 점검: git, python, uv, claude, Unity 버전과 최신 코드 pull 여부를 확인 명령으로 점검해서 표로 보여줘. docs/PC_SETUP_WINDOWS.md에서 빠진 단계가 있으면 하나씩 안내
1. Python 서버: `.venv` 활성화 → `uvicorn sim.app:app --port 8000` → `/presets` 응답 확인. 서버를 한 번에 켜는 `run_server.ps1`도 만들어줘
2. Unity: 내가 Unity Hub로 `unity/BatteryFactory` 프로젝트를 만들고 MCP for Unity를 설치하면 연결 상태를 확인해줘. 안 되면 PC_SETUP 10번 순서로 같이 해결
3. 화면 (MCP로 씬 구성)
   - 메인 메뉴: 난이도(초급·중급·고급) 선택, 이어하기
   - 공장 라인 씬: 정사영 아이소메트릭 카메라. 설비를 기본 도형으로 왼쪽 → 오른쪽 배치(믹서, 코터+건조로, 롤프레스, 슬리터, 노칭기, 스태커/AZS, 파우치 실링기, 주액기, 충방전기). 전극 롤·시트가 이동하는 애니메이션. 설비를 클릭하면 조건 패널
   - 조건 패널: 슬라이더 + 단위 + 추천 범위. 값을 바꾸면 `/preview`를 호출해서 영향 지표에 ↑↓→ 표시
   - 결과 대시보드: 방전 곡선(0.2C·1C·2C), 용량·에너지밀도·ICE·불량 리스크, confidence 배지, 이전 결과와 비교
   - 학습 패널: content의 카드·퀴즈를 난이도별로
4. C# 구조: ApiClient(UnityWebRequest, async), 데이터 모델(docs/api.md와 동일), ProcessStationView, ConditionPanel, ResultDashboard, LearningPanel. 서버가 꺼져 있으면 안내 화면
5. 플레이 테스트 후 스크린샷을 보여주고 PROGRESS.md 갱신 → 커밋·푸시
