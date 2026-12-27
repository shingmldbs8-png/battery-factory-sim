# 16. 코덱스 지시서: 공장 라인과 "지금 만드는 것" 창을 하나로

> 설계: `docs/design/20_line_zoom_unify.md` · 실행: `powershell -File tools/run_codex_cylinder.ps1 -Job unify -Batch 1`
> 아래 구분선 다음부터 코덱스에 그대로 넘긴다. 코덱스가 제작하고, Claude가 Unity 테스트·촬영·속도 측정·커밋을 맡는다.

---

너는 Unity 6(URP) C# 프로젝트에서 배터리 공장 라인의 설비 속을 "지금 만드는 것" 창(확대 장면)과 **같은 장면**으로 바꾼다. 코드 주석과 화면 글은 한국어, 이름은 영어로 쓴다.

지금은 창(`WorkpieceView`)과 라인(`FactoryLine`)이 서로 다른 모형을 서로 다른 시계로 움직인다. 그래서 창의 노즐이 한 번 내려오는 동안 라인의 노즐은 열한 번 오르내린다. 라인에 비슷한 도구를 또 만들지 말고, **창의 장면을 읽어서 설비 안에 한 번 더 그린다**.

## 먼저 읽고 볼 것

1. `CLAUDE.md`, `docs/design/20_line_zoom_unify.md` (전체)
2. `docs/screenshots/57_line_zoom_unify_trial.png`: 창 / 지금 설비 / 목표에 가까운 시험. 오른쪽 열처럼 보이되 장면이 설비 안을 더 꽉 채워야 한다
3. 코드 (`unity/BatteryFactory/Assets/Scripts/App/`): `View/WorkpieceView.cs`, `WorkpieceView.*Rigs.cs`, `StageLook.cs`, `MachineRig.cs`, `EquipmentNode.cs`, `EquipmentAnimator.cs`, `ItemMover.cs`, `FactoryLine*.cs`, `UI/FactoryController.cs`(`DrawWorkpiece`, `StopDirector`, `OnScene`, `AimScene`), `Core/ProductionTimeline.cs`
4. 테스트: `Tests/EditMode/App/`의 `PouchLineTests.cs`, `ProductionViewTests.cs`, `MachineMotionTests.cs`, `ElectrodeRealismTests.cs`, `CylinderRealismTests.cs`

## 고칠 수 있는 파일

`unity/BatteryFactory/Assets/` 기준. 이 목록 밖은 고치지 말고 마지막 보고에 이유를 적는다. `.meta` 파일은 만들지 않는다.

| 파일 | 내용 |
|---|---|
| `Scripts/App/View/LineMirror.cs` (새로) | 창의 장면을 설비 안에 비춘다 |
| `Scripts/App/View/LineSnapshot.cs` (새로, 2묶음) | 쉬는 설비의 속 |
| `Scripts/App/View/FactoryLine*.cs` | 겉틀과 속 나누기, 비추기 연결, 긴 외함 줄이기, 벨트 |
| `Scripts/App/View/EquipmentNode.cs`, `EquipmentAnimator.cs`, `ItemMover.cs` | 속 숨기기, 쉬는 도구 멈추기, 벨트 위 제품(2묶음) |
| `Scripts/App/View/WorkpieceView.cs` | 지금 켜진 묶음과 배경 틀을 읽을 수 있게 하는 창구만. 장면과 카메라는 그대로 |
| `Scripts/App/View/WorkpieceView.CylinderCellRigs.cs`, `WorkpieceView.PouchCellRigs.cs` | 품질검사 카메라의 `PingPong(… * 5, 1)` 두 줄만 |
| `Scripts/App/UI/FactoryController.cs` | 비추기 호출과 `AimScene`의 카메라 자리만 |
| (저장소 루트) `tools/blender/build_electrode_frames.py` → `Resources/Models/`의 전극 모델 | 코터·롤프레스·믹서의 속이 빈 외함을 더한다. 기존 모델은 1묶음에서 그대로 |
| `Tests/EditMode/App/LineMirrorTests.cs` (새로) | 아래 테스트 |

## 1묶음: 지금 공정의 설비에 비추기

**비추기 (`LineMirror`)**
- 창의 무대는 제자리(-500)에 두고 조명, 카메라, 배경도 그대로 둔다. 창의 모습은 한 픽셀도 달라지지 않아야 한다(품질검사 카메라의 움직임만 예외)
- 지금 켜진 묶음의 부품 나무를 그대로 본뜬 짝을 만들고, `WorkpieceView.Show`가 끝난 뒤 매 프레임 켜짐, 자리, 회전, 크기, 메시, 재질, `MaterialPropertyBlock`, `sortingOrder`, 그림자 설정, `probeAnchor`를 옮긴다. 부모의 크기가 축마다 다른 부품이 있으므로 월드 크기(`lossyScale`)로 옮기지 말고 **같은 부모 관계**를 유지한다. 메시와 재질은 복사하지 않고 같은 것을 가리킨다
- 짝은 묶음마다 처음 쓸 때 한 번만 만든다. 그 뒤에는 매 프레임 GameObject, Mesh, 배열을 새로 만들지 않는다. 창 쪽 부품이 나중에 늘거나 부모가 바뀌면 알아채고 맞춘다
- 조명, 화면 효과(`Volume`), 반사 상자, 충돌체는 본뜨지 않는다
- **배경 틀은 뺀다**: `cyf_station`, `cyf_wind`, `cyf_bead`, `cyf_pzbase` 묶음과 넓은 바닥판(`roundBase`, `cellBase`의 폭 10 넘는 `bar`). 한곳의 표로 관리한다. 배경 틀을 빼도 도구를 거는 기둥과 레일은 남아야 한다. 도구가 배경 틀에만 달려 있어 떠 보이면 보고한다
- 일시정지, 배속, 세 가지 보기 방식(전체 흐름, 공정 따라가기, 공정 상세), 작동 과정 보기에서 모두 같은 장면이 보인다. 완성품 화면과 제작이 끝난 뒤에는 비추지 않는다

**자리와 크기**
- 공정마다 `가운데 x·z, 폭, 높이, 깊이, 바닥 높이, 도는 각도(0 또는 90)`를 정하는 표나 함수를 둔다. 창의 `Pose`처럼 한눈에 보이게 적는다. 셀 크기에 따라 달라지는 공정은 `WorkpieceSpec`에서 계산한다
- 한 배율로 줄여 설비 안쪽 폭과 높이에 **꼭 맞게** 한다. 한 공정 안에서는 단계와 진행도가 달라도 배율과 자리가 같다. 움직이는 도구가 가장 높거나 넓을 때도 외함 밖으로 나가지 않는다(오차 0.05)
- 장면의 바닥이 설비의 작업대 위에 놓인다. 검은 받침대가 너무 커서 작게 보이면 받침대 아래쪽이 작업대 속으로 들어가도 된다
- 라인 카메라는 앞에서 30도 내려다본다. 라미네이션과 탭 용접은 90도 돌려 창과 같은 쪽이 앞에 오게 한다

**겉틀과 속 나누기**
- 설비의 부품을 겉틀(외함, 덮개, 유리, 신호등, 조작반)과 속(도구, 제품, 선반, 계기)으로 나눈다. 비추는 동안 그 설비의 속만 숨기고, 끝나면 되돌린다. `SetDimmed`, `SetSelected`, `SetOpened`, `LocalBox`(클릭 영역)는 지금처럼 동작한다
- 노칭기 앞에 나와 있는 둥근 건조통은 속으로 본다
- 전극 설비 셋(`emix`, `ecoat`, `ers`)은 외함 메시 안에 도구가 섞여 있다. 속이 빈 외함을 새로 만든다. 코터와 롤프레스는 장면이 폭을 채우도록 외함을 줄이고, 양옆 `Conveyor`를 늘려 빈틈을 메운다. 새 모델의 이름은 `cyf_line_mc_`, `cyf_line_cc_`, `cyf_line_rc_`로 시작한다
- 1묶음에서는 쉬는 전극 설비의 속도 새 외함 안에 들어가야 한다. 옛 도구가 좁아진 외함보다 넓으면 전체를 한 배율로 줄인다

**움직임**
- 지금 공정이 아닌 설비, 그리고 제작 중이 아닐 때의 모든 설비에서 `Stroke`, `Cycle`, `Slide`, `Spin`은 멈춘다. 도구는 위로 올라간 처음 자세다. `Blink`(표시등)와 벨트(`ItemMover`)만 계속 움직인다
- 품질검사 카메라(원통형, 파우치)는 검사하는 동안 한쪽 끝에서 다른 쪽 끝까지 **한 번만** 간다. 방향을 바꾸지 않는다. 검사등 다섯 개가 켜지는 차례와 시간은 그대로

**카메라**
- 공정 상세와 공정 따라가기에서 라인 카메라는 비춘 장면의 가운데를 본다. 설비 전체와 이름표가 창과 아래 막대에 가리지 않는 넓이로 잡는다. 지금은 `DetailStage.Focus`와 `Size`(옛 도구 자리)를 쓴다. 단계가 바뀌어도 카메라가 움직이지 않는다

## 2묶음: 쉬는 설비와 벨트 위 제품

- `LineSnapshot`: 설비마다 첫 공정의 시작 자세(`t` = 0, 도구가 올라간 모습)를 창의 장면에서 한 번 읽어 재질·색·투명 여부별로 합친 메시로 만든다. 1묶음의 자리와 크기를 그대로 써서, 쉬다가 자기 차례가 되어도 자리와 크기가 튀지 않는다
- 설비 한 대당 삼각형 40,000 이하, 합친 부품 24개 이하. 볼트처럼 작은 부품은 빼도 된다. 닫힌 캔 속의 젤리롤은 뺀다
- 창에 지금 보이는 장면을 건드리지 않는다. 제작 중에는 만들지 않는다. 여러 프레임에 나눠 한 프레임에 설비 하나씩 만들고, 준비될 때까지는 속이 빈 외함을 보여 준다
- 형식, 적층 방식, 캔 규격이 바뀔 때만 다시 만들고 옛 메시는 지운다. 같은 조건이면 다시 쓰고, 다른 조건값이 바뀌는 것으로는 다시 만들지 않는다
- 합친 부품도 `EquipmentNode.Register`를 거쳐 흐리게·선택 표시가 된다
- 벨트 위 제품: 조립 구간은 그때의 제품으로 바꾼다. 원통형은 젤리롤 → 열린 캔 → 홈 판 캔 → 완성 셀(21700 계열은 파란 튜브), 파우치는 스택 → 탭 달린 스택 → 가스 주머니가 달린 파우치 → 접은 완성 셀. 창과 같은 색과 비율, 하나당 삼각형 3,000 이하. 전극 구간의 시트는 그대로
- 라인 전용 도구, `Stroke`·`Cycle`로 움직이던 부품, 쓰이지 않게 된 `Pass`, `Hook`, 라인 전용 모델 이름을 지운다. 모델 파일과 블렌더 스크립트에서 쓰이지 않게 된 것은 지우지 말고 목록으로 보고한다

## 공통 규칙

- 모델이 없을 때(`WorkModels.ForcePrimitives`)도 같은 구성으로 그려진다
- 휴대 기기 품질(`URP_Mobile`)에서도 오류가 없게 한다
- 속도 기준: 1600×1000에서 30초 평균 60 fps 이상. 가장 무거운 충방전은 창에서만 삼각형이 약 118,000개다. 매 프레임 바뀌지 않은 값은 다시 넣지 않는 등 옮기는 비용을 줄인다
- 화면용으로 정한 값에는 "화면용 값"이라고 주석을 단다. 관리 표에 없는 숫자를 여기저기 흩어 두지 않는다

## 더할 테스트

형식 고르기는 `CylinderSceneTests`의 `Use(method, size)`처럼 `CellType`과 `can_size`로 정한다. 방식 다섯은 `lami_stack`, `stack_fold`, `azs`, `winding`(21700), `winding_tabless`(4680)이다. 18650, 4695, 46120은 자리 검사(UT-151)에 더한다.

- **UT-150**: 모든 장면에서 폭이나 깊이가 6.4 이상인 켜진 부품은 배경 틀 표에 있거나, 이유를 적은 허용 목록에 있다
- **UT-151**: 모든 공정 × 단계 × 진행도 여러 곳에서 비춘 부품이 외함 안쪽(폭, 높이, 뒤)을 0.05 넘게 벗어나지 않는다. 한 공정 안에서 배율과 자리가 같다. 비춘 장면의 폭이나 높이 가운데 하나는 안쪽의 85% 이상을 채운다
- **IT-150**: 방식 다섯 × 모든 단계: 비춘 부품의 수, 메시, 재질, 색이 창의 켜진 부품(배경 틀 제외)과 같고, `짝의 자리 = 설비 안 변환 × 창의 자리`가 0.001 안에서 맞는다
- **IT-151**: 원통형 주액, 크림핑, 파우치 1차 실링, 노칭 옮김에서 진행도를 촘촘히 훑을 때 도구가 내려온 횟수가 창과 같다. 진행도를 멈추면 라인도 멈춘다
- **IT-152**: 쉬는 설비의 표시등이 아닌 부품은 `Advance`를 10초 돌려도 움직이지 않는다. 품질검사 카메라의 방향 전환 0번
- **IT-153**: 모든 장면을 그린 뒤 100번 더 그려도 GameObject와 Mesh 수가 같다. 파우치와 원통형을 오간 뒤 앞의 모습이 남지 않는다. 모델이 없어도 IT-150이 성립한다
- 2묶음에서 더한다: 설비 한 대당 삼각형과 부품 수, 제작 중에는 만들지 않음, 형식을 열 번 바꿔도 메시 수가 늘지 않음, 쉬는 모습과 비춘 첫 순간의 자리가 0.01 안에서 같음
- 기존 테스트가 없어진 라인 도구나 계속 도는 움직임을 확인하고 있으면, **뜻이 같은 새 기준**으로 바꾸고 `파일 · 테스트 이름 · 전 → 후 · 이유`를 모두 보고한다. 그 밖의 기준은 낮추지 않는다

## 하지 말 것

- 커밋, 푸시, 브랜치 만들기. 유니티 실행
- `sim/`, `docs/`, `content/`, `prompts/`, `Assets/Resources/SimData/`, `Assets/Resources/Materials/`, `Assets/UI/`, `ProjectSettings/` 수정
- 확대 장면의 모습, 카메라, 조명, 공정별 재생 시간 바꾸기
- 렌더 텍스처를 설비에 붙이는 것처럼 평면 그림으로 흉내 내기
- 외부 모델·그림·패키지 내려받기. 로고, 회사 이름, 실제 제품 이름 넣기

## 확인 방법

1. 컴파일 검사 (오류 0개). `py -3.15`가 안 되면 Blender에 든 Python으로 돌린다

```
py -3.15 tools/make_codex_check.py
dotnet build .codex_check/BatteryFactory.App.Tests.csproj -v q -nologo
```

2. 모델을 더했을 때만 만들고, 기존 모델의 이름과 꼭짓점 수가 그대로인지 대조한다

```
& "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --factory-startup --python tools/blender/build_electrode_frames.py
```

3. 코드(주석 포함)에는 `Assets/Resources/Fonts/KoreanUI.asset`의 `m_Unicode`에 있는 글자만 쓴다. 마지막에 한 번 대조한다

## 마지막 보고 (한국어)

- 만든 파일과 고친 파일, 바꾼 것 한 줄씩
- 비추기를 부르는 함수 이름과 쓰는 법 (Claude가 촬영 도구에 연결한다)
- 실행한 검사와 결과, 실행하지 못한 검사. 돌리지 않은 테스트를 통과했다고 쓰지 않는다
- 바꾼 기존 테스트 목록, 지시와 다르게 한 점과 이유, 목록 밖 파일에 필요한 변경
