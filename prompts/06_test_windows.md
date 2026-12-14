(집 Windows PC) **Windows 최종본**을 설계 기준으로 단위 → 통합 → 시스템 → 인수 순서로 테스트하고 기준 대비 결과를 표로 보여줘. 모바일은 아직 하지 않아.

- 단위: pytest 전체 + Unity EditMode 테스트 전체
- 통합: IT-1~11 (특히 IT-8 계산표 오차, IT-9 C#↔Python 골든 벡터, IT-10 동기화 해시), `HttpSimBackend` 대조, 서버 없이 동작
- 시스템: ST-1~9 (초급 프리셋 완주, 고급 전체 조건 변경, 형식 전환 파우치 → 각형 → 원통형, 인터넷 끊고 실행)
- 인수: `docs/design/01_requirements.md`의 AT-1~6. 경향 방향은 시나리오 14개 이상, 형식별로 확인
- 성능: 60fps, Simulate 0.5초 이하 측정 표
- 실패 항목은 고친 뒤 다시 확인
- Windows 빌드: `unity/BatteryFactory/Builds/Windows/` → zip 압축(`BatteryFactory_Windows_v버전.zip`), 다른 폴더에 풀어 실행 확인(Python 없는 상태 가정)
- README에 PC 실행 방법 정리, PROGRESS.md의 빌드 로드맵에서 1단계 완료 표시 → 커밋·푸시
