(집 Windows PC) PROGRESS.md를 읽고 **Android 빌드**(폰·갤럭시탭)를 만들어줘. Windows 최종본이 완료된 뒤에만 진행해. 설계는 docs/design/05_platform.md를 따른다.

0. 사전 점검: Unity Hub에 Android Build Support(OpenJDK, SDK & NDK) 모듈 설치 여부, 폰 USB 디버깅 연결(`adb devices`) 확인. 없으면 하나씩 안내
1. 세로 레이아웃 완성: 공정 라인 위 + 하단 시트(탭: 조건·결과·비교·학습, 끌어 펼치기·접기). 가로(태블릿)는 Windows 배치 재사용. Device Simulator로 폰·태블릿 화면 확인(ST-10, IT-12)
2. 방향 규칙: 대각선 7인치 이상 → 가로 고정, 미만 → 세로 고정 (5.3). `Screen.dpi`가 0이면 대체 규칙
3. 터치 입력: EnhancedTouch로 탭·드래그·핀치 줌을 `InputRouter`에 연결(UT-14, IT-13). UI 위 입력은 월드로 넘기지 않기
4. `URP_Mobile` 조정: 실기기에서 30fps 이상 나오도록 그림자·MSAA·Render Scale 조정, 측정 표
5. 빌드: IL2CPP, ARM64, 최소 API 레벨은 Unity 6 기본값 확인 후 결정, 서명 키는 PC에만 보관(git 제외). `Builds/Android/BatteryFactory_v버전.apk`
6. 실기기 테스트: 폰 세로·갤럭시탭 가로로 AT-1 완주, 비행기 모드(ST-4), 터치만으로 완주(ST-11). 결과 표 → PROGRESS.md 갱신 → 커밋·푸시
