# 코덱스 작업 지시서: 원통형 제작 과정 장면

> **아직 실행하지 않는다.** `docs/design/14_cylindrical.md`가 승인되고, 14.5의 1·2번(엔진과 연결부)이 커밋된 뒤에 쓴다.
> 실행은 Claude가 한다. 아래 구분선 다음부터가 코덱스에 넘기는 내용이다.

---

너는 Unity 6(URP) C# 프로젝트에서 원통형 배터리 제작 과정의 3D 장면을 만든다. 코드 주석과 화면 글은 한국어, 이름은 영어로 쓴다.

## 먼저 읽을 것

1. `CLAUDE.md` — 프로젝트 규칙
2. `docs/design/14_cylindrical.md` — 14.4의 **장면표와 장면 규칙이 이 작업의 요구사항**이다
3. `docs/design/12_machine_motion.md` 12.3 — 도구와 제품이 같은 시간표를 읽는 방식
4. 본보기 코드 (`unity/BatteryFactory/Assets/Scripts/App/`)
   - `View/WorkpieceView.Slit.cs`, `View/RibbonMesh.cs`, `Core/WebPath.cs` — 휘는 띠와 재질
   - `View/WorkpieceView.Cell.cs` — 셀 장면을 그리는 방식
   - `Core/WorkpieceTimeline.cs`, `Core/MachineCycle.cs` — 상태와 사이클
   - `View/WorkModels.cs`, `tools/blender/build_slitter.py` — 설비 모델
   - `Assets/Tests/EditMode/App/SlitStageTests.cs` — 테스트 작성 방식

## 만들 파일

`unity/BatteryFactory/Assets/` 기준. **이 목록의 파일만 만들거나 고친다.**

| 파일 | 내용 |
|---|---|
| `Scripts/App/Core/CylinderPath.cs` | 나선 길이, 감은 수, 감기는 동안의 반지름과 회전각. Unity 화면과 무관한 순수 함수 |
| `Scripts/App/Core/CylinderTimeline.cs` | 장면표의 `공정 id/tag`와 진행률 → 0~1 상태 값, 원통형 도구 사이클 |
| `Scripts/App/View/SpiralMesh.cs` | 네 겹 나선 메시. 정점 배열을 재사용 |
| `Scripts/App/View/WorkpieceView.Cylinder.cs` | 장면 1~4 그리기와 카메라 자세 |
| `Scripts/App/View/WorkpieceView.CylinderSeal.cs` | 장면 5~9 그리기와 카메라 자세 |
| `Tests/EditMode/App/CylinderSceneTests.cs` | UT-90, UT-96, UT-97, IT-94, IT-95, IT-96 |
| (저장소 루트) `tools/blender/build_cylinder_line.py` | 설비 모델 스크립트. 결과는 `Resources/Models/cylinder_line.fbx` |

연결부(`WorkpieceView.cs`, `WorkpieceTimeline.cs`, `ProductionTimeline.cs`, `WorkpieceSpec`)는 이미 준비되어 있다. 고쳐야만 한다면 고치지 말고, 이유와 필요한 변경을 마지막 보고에 적는다.

## 꼭 지킬 것

- 도구가 제품에 **닿는 순간** 제품이 변한다. 도구와 제품이 각자 시간을 재지 않는다
- 앞 장면의 끝 모습과 다음 장면의 시작 모습이 같다
- 셀의 지름과 높이 비율은 `WorkpieceSpec`의 규격 값을 쓴다. 숫자를 장면 코드에 직접 적지 않는다
- 탭 방식과 탭리스 방식은 공정 순서가 다르다. 탭리스는 크림핑 뒤에 캡 구멍으로 주액한다
- 화면에는 최대 14바퀴만 그리고, 이름표에는 계산한 감은 수를 쓴다
- 모델 파일이 없으면 기본 도형으로 그린다
- 재질은 기존 `Resources/Materials`의 것을 쓴다. 외부 모델·그림·패키지를 내려받지 않는다
- 매 프레임 `new Mesh`, 배열 할당, LINQ를 쓰지 않는다
- 로고, 회사 이름, 영상 화면을 넣지 않는다
- 모르는 수치를 지어내지 않는다. 화면용으로 정한 값에는 "화면용 값"이라고 주석을 단다

## 하지 말 것

- 커밋, 푸시, 브랜치 만들기
- `sim/`, `docs/`, `content/`, `Assets/Resources/SimData/`, `ProjectSettings/` 수정
- 이미 있는 테스트의 기준을 낮추거나 지우기
- 파우치 장면 수정

## 순서

1. `CylinderPath`와 그 테스트
2. `CylinderTimeline`과 이어짐 테스트
3. `SpiralMesh`와 장면 2(와인딩). **가장 중요한 장면이다**
4. 장면 1, 3, 4
5. 장면 5~9
6. 블렌더 스크립트와 모델 연결

Unity 에디터는 이 환경에서 실행되지 않을 수 있다. 실행하지 못한 테스트는 통과했다고 쓰지 말고 "실행 못 함"이라고 적는다. Unity 테스트는 Claude가 따로 돌린다.

## 마지막 보고 (한국어)

- 만든 파일과 장면표에서 끝낸 단계, 남은 단계
- 실행한 검사와 결과, 실행하지 못한 검사
- 설계와 다르게 한 점과 이유
- 연결부에 필요한 변경
