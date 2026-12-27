# 15. 코덱스 지시서: 원통형 활성화 확대 장면을 실제 설비처럼

> 설계: `docs/design/19_cylinder_finish_realism.md` · 실행: `powershell -File tools/run_codex_cylinder.ps1 -Job finish -Batch 1`
> 아래 구분선 다음부터 코덱스에 그대로 넘긴다. 코덱스가 제작하고, Claude가 Unity 테스트·촬영·커밋을 맡는다.

---

너는 Unity 6(URP) C# 프로젝트에서 원통형 배터리 **활성화 확대 장면**(함침~품질검사) 그래픽을 고친다. 코드 주석과 화면 글은 한국어, 이름은 영어로 쓴다.

파우치의 같은 공정은 이미 실제 설비처럼 바꿨다. 이번에는 원통형의 7개 공정, 9장면을 같은 수준으로 만든다. 조건 반영과 시간표는 그대로 두고 모습만 바꾼다. 아홉 장면을 한 번에 끝낸다.

## 먼저 읽고 볼 것

1. `CLAUDE.md`, `docs/design/19_cylinder_finish_realism.md` (공정별 모습, 화면용 규칙, 테스트 기준)
2. `docs/screenshots/55_cylinder_finish_before.png` (지금 모습)
3. **맞춰야 할 품질**: `docs/screenshots/54_pouch_zoom_batch2.png` (합격한 파우치의 같은 공정), `39_cylinder_batch3.png` (바로 앞 공정인 원통형 조립 장면)
4. `prompts/11_codex_cylinder_realism.md`의 "모든 장면의 공통 규칙" 전체와 `prompts/14_codex_pouch_zoom_realism.md`의 "공통 요구", "먼저 볼 것"의 다시 쓸 것 표, "원통형과 함께 쓰는 부품". 도구가 기계에 달려 있어야 한다는 규칙, 재질, 모델 만들기, 장면 코드 규칙을 **그대로 지킨다**. 묶음, 파일 목록, 하지 말 것은 이 문서의 것으로 바꿔 읽는다
5. 코드 (`unity/BatteryFactory/Assets/Scripts/App/`): `View/WorkpieceView.CylinderCell.cs`(고칠 곳), `WorkpieceView.PouchCellRigs.cs`, `WorkpieceView.PouchRigs.cs`(도우미), `WorkpieceView.CylinderSealRigs.cs`, `WorkpieceView.Cell.cs`, `WorkpieceView.Extra.cs`, `WorkpieceView.cs`(`Pose`, 등록), `CanView.cs`, `MachineRig.cs`, `StageLook.cs`, `FactoryLine.Cylinder.cs`의 `RoundAging`·`RoundFormation`·`RoundTester`, `Core/WorkpieceTimeline.cs`, `Tests/EditMode/App/PouchSceneTests.cs`

## 고칠 수 있는 파일

`unity/BatteryFactory/Assets/` 기준. 이 목록 밖은 고치지 말고 마지막 보고에 이유를 적는다. `.meta` 파일은 만들지 않는다.

| 파일 | 내용 |
|---|---|
| `Scripts/App/View/WorkpieceView.CylinderCellRigs.cs` (새로) | 이 묶음의 기계 틀 |
| `Scripts/App/View/WorkpieceView.CylinderCell.cs` | `BuildCylinderCell`, `DrawCylinder...`, `CylinderCellPose`. **완성품(`BuildCylinderFinished`, `ShowFinishedCylinder`)과 `DisposeCylinder`의 기존 줄은 그대로** |
| `Scripts/App/View/MachineRig.cs` | 부품을 **더하기만** 한다 |
| (저장소 루트) `tools/blender/build_cylinder_frames.py` → `Resources/Models/cylinder_frames.fbx` | 다시 쓸 모델로 안 될 때만 **더한다**. 이름은 `cyf_cz`로 시작. 기존 모델의 이름과 모양은 그대로. 늘어나는 크기는 1 MB 이하 |
| `Tests/EditMode/App/CylinderFinishTests.cs` (새로) | 아래 테스트 |

`WorkpieceView.cs`, `PouchRigs`, `PouchCellRigs`, `Cell`, `Extra`, `CanView`는 읽기만 한다. `private` 클래스와 함수는 같은 `partial class`라 바로 쓸 수 있다.

## 공통 요구

**그대로 둘 것**
- `WorkpieceTimeline`, `DetailCatalog`, `Ce`·`Cy` 값, 셀의 모양과 색(`CanView`, `SleeveColor`), 이름표의 글과 뜻
- 조건 반영: `v.HotHeat`, `w.HotDays`, `w.Grade`, `w.GradeName`, `w.Qc`, `w.Discharge`, `w.Tabless`, `w.Defect(...)`(`DryCore`), 셀 크기

**규격 다섯**
- 18650, 21700(탭 방식, 파란 튜브), 4680, 4695, 46120(탭리스, 은빛 캔). 셀 높이는 늘 `CanStageHeight` 1.5이고 **지름만** 달라진다: 무대에서 약 0.42, 0.45, 0.86, 0.73, 0.58. 트레이 구멍, 받침, 잡는 머리는 지름에 맞춘다. 모델은 늘리지 않고 자리로 맞춘다. 지름에 맞춰야 하는 둥근 구멍과 받침은 `LatheMesh`처럼 규격이 바뀔 때만 다시 만든다
- 셀은 세워 둔다. 21700 계열은 위가 ＋(캡), 아래가 －(캔 바닥). 46시리즈는 위가 －(캡·캔), 바닥 단자가 ＋

**기계 틀**
- 도구 끝 → 몸통 → 축이나 실린더 막대 → 안내 블록 → 뒤판이나 기둥 틀 → 받침대가 모든 단계에서 이어진다. **떠 있는 도구 0개**. 위아래로 움직이는 도구는 `Lift`(막대 이름 `piston`)를 쓰고, 막대가 안내 블록에서 빠지지 않는다 (오차 0.01)
- 바탕은 `Table` 상자 대신 `pzbase`(바닥 윗면 `DeckY` -0.85, 뒤판 z 3.3, 옆벽 x ±5.2). 셀이 놓이는 높이까지는 검은 받침대로 채운다. 셀이 크게 나오는 장면은 뒤판이 멀어 비어 보이기 쉬우므로 셀 바로 뒤에 낮은 설비(판, 배관, 전원함)를 둔다
- `Monitor`, `CellRail`, `CellArm`, `RollEnds`, `Lift`, `Picker` 등 도우미를 먼저 쓴다. `Storage`, `Charger`, `ExitStation`은 납작한 파우치에 맞춘 치수라 그대로는 안 맞을 수 있다. 파우치 코드를 고치지 말고 원통형용 클래스를 새로 만들되 구성과 색은 같게 한다
- 유리는 아주 옅게(`CellGlass` 수준), `sortingOrder` 12. 방 전체를 붉게 덮지 않는다
- 스티커와 검사등처럼 뜻이 있는 색은 그대로. 그 밖의 `Warn`, `ToolBlue` 큰 덩어리는 없앤다

**함께 쓰는 부품 (파우치 화면이 달라지면 안 된다)**
- `microRoot`, `extrasRoot`의 부품(`mAl` 등, `curveBoard`, `curveDots`, `sticker`, `scanner`, `qcLamps`, `vacBubbles`)은 파우치와 하나를 같이 쓴다. `Rot`을 쓰지 않는다. `curveBoard`, 축, `scanner`에 `Paint`를 쓰지 않는다. 새 부품을 그 아래에 달지 않는다. `DrawMicro`, `DrawCurve`의 내용은 바꾸지 않는다
- 셀과 함께 도는 스티커가 필요하므로 원통형은 함께 쓰는 `sticker`와 `scanner`를 크기 0으로 감추고, `cylCell` 묶음에 **자기 스티커**를 따로 만든다

**수량**
- 무대 삼각형 120,000 이하. 그리는 중에 GameObject, Mesh, 배열을 새로 만들지 않는다
- 지금 값 (21700 / 4680): 함침 38천 / 30천, 물리기 37천 / 30천, 충전 99천 / 92천, 고온 37천 / 29천, 상온 68천 / 60천, **충방전 130천 / 122천으로 이미 한도를 넘는다**, 등급·검사 37천 / 29천
- 셀 하나가 약 36,000개이고 대부분 닫힌 캔 속의 젤리롤이다. **앞을 자르지 않는 장면에서는 보이지 않는 속(젤리롤, 집전판)을 그리지 않게** `CanLook`을 정해 줄인다(`Roll = false` 등). 밖에서 보이는 모습(캡, 단자, 홈, 튜브, 말린 끝)은 달라지지 않아야 한다. `CanView`를 읽어 어떤 부품이 함께 꺼지는지 확인한다. 함침은 속이 보이므로 그대로 그린다
- 함께 쓰는 구를 다른 모델로 바꿔 줄이지 않는다

**카메라**
- 게임 속 창은 992×944와 494×559이고, 촬영은 960×600도 쓴다. 세 비율에서 셀, 도구의 닿는 곳, 모니터, 검사등이 잘리지 않는다. 옆으로 긴 장면은 `Pose.Wide`를 쓴다(기본 1.2, 파우치 충방전은 1.45)
- 빈 배경(`StageLook`의 배경색이 보이는 넓이)은 평균 15% 이하, 최대 30% 이하. 셀이 지금보다 작아 보이지 않게 거리를 정한다. 먼 쪽 한계는 18이다
- 전 → 후 그림은 한 단계의 카메라로 같은 공정의 다른 단계를 찍는다(`poseTag`). `load`를 `charge` 자세로, `discharge`를 `recharge` 자세로 봐도 어색하지 않게 한다

## 장면마다

**함침 `wetting/wet`**
- 보관 선반 한 칸: 검은 받침, 낮은 테두리, 뒤판, 양옆 기둥, 뒤쪽 온풍기, 온도 표시. 앞 유리와 지붕은 두지 않는다. 셀은 낮은 둥근 받침에 꽂혀 있고 받침이 젖는 자리를 가리지 않는다. 옆에 자르지 않은 이웃 셀 한두 개를 뒤쪽에 둔다
- 주인공: 잘린 앞면, 위아래에서 젖어 드는 곳, 가운데 마른 곳

**포메이션 물리기 `formation/load`** — 움직임이 바뀐다
- 셀이 서 있는 트레이(테두리, 셀마다 구멍)가 양옆 레일을 타고 **앞(-z)에서 뒤로** 들어온다. 이웃 셀도 트레이와 함께 움직인다. `Ce.Tray` 0 ~ 0.5에 들어오고 멈춘다. 셀이 위에서 내려오던 `lift`는 없앤다
- 멈춘 뒤 0.55 ~ 1에 위아래 접촉판이 닫힌다. 위 판: 셀마다 스프링 핀, 절연판, 안내 축 두 개, 실린더, 위 틀. 아래 판: 트레이 구멍으로 올라오는 핀, 안내, 받침. 핀 끝은 1에서 캡과 바닥에 정확히 닿고, 그 전에는 닿지 않는다. 46시리즈의 위 핀은 가운데와 말린 끝 둘 다 눌러도 된다(둘 다 －)
- 트레이가 들어올 때 핀, 레일, 앞 기둥과 부딪히지 않는다. 뒤에는 전원함(팬, 방열 구멍)과 배선 덕트. 배선의 빨강(＋), 검정(－)은 작은 단자와 전선에만
- 이름표 두 개(＋, － 접촉)는 닿는 곳 옆. 아래 핀이 보이도록 트레이 앞 테두리를 낮추거나 트레이를 조금 띄운다
- 주인공: 가운데 셀의 캡과 핀, 바닥 접촉

**포메이션 충전 `formation/charge`, 충방전 `cycling/*`**
- 왼쪽: 셀 하나를 위아래로 문 충방전기 한 칸(받침, 위아래 접촉 머리, 뒤 기둥, 배선, 충전 등 6개). 오른쪽: 이온 그림을 두르는 `Monitor`. 충방전은 위쪽 방전 곡선까지 묶은 두 화면. 왼쪽 위 빈 곳은 뒤쪽 충방전기 선반으로 채운다. 파우치의 `Charger`가 같은 자리의 모니터를 어떻게 둘렀는지 그대로 따른다
- 이 단계는 셀이 0.8배로 작아진다(`size`). 기계 틀의 배율은 1로 두고 자리만 맞춘다
- 충방전의 카메라 거리 11.4를 줄여 두 화면과 셀이 칸에 꽉 차게 한다. 등의 색(방전 파랑, 충전 초록)과 켜지는 순서는 그대로
- 주인공: 이온 그림, 방전 곡선, 충전 등, 핀에 물린 셀

**고온 에이징 `hot_aging/hot`**
- 보관실: 문틀, 옆으로 열리는 문과 손잡이, 어두운 선반, 뒤 벽의 열선 판, 온풍기, 온도 막대. 셀은 트레이째 들어 있다. `v.HotHeat` 색은 열선 판과 온도 막대에만. `w.HotDays`가 0이면 켜지지 않는다. 데워지는 순간(0 ~ 0.3)은 그대로
- 끝(0.94 ~ 1)에 상자가 납작해지던 것은 문이 열리는 것으로 바꾼다. "따뜻한 방" 이름표는 문틀 옆
- 주인공: 셀들과 켜진 열선

**상온 에이징 `rt_aging/age`**
- 같은 방에서 열선을 끈 모습. 온도 막대는 푸른 쪽. 옆에 셀이 담긴 보관 선반 한 칸(이웃 셀은 단순한 원통). 전압 그래프는 방 위 틀에 달린 `Monitor` 속. 방의 틀과 지붕이 그래프를 가리지 않는다
- 주인공: 셀, 전압 그래프

**등급 `grading/grade`**
- 짧은 검은 컨베이어(양끝 롤, 옆틀, 모터) 위의 셀 받침에 셀이 서 있다. 위에서 **자석 머리**가 내려와 윗면에 닿고(가운데 핀과 둘레 고리), 앞쪽에서 **스티커 머리**가 다가와 붙인다. 46시리즈는 ＋가 바닥이므로 받침 구멍으로 올라오는 아래 핀을 함께 둔다(대표 구성)
- 스티커 머리는 옆 기둥에서 뻗은 팔에 달아 카메라와 셀 사이를 막지 않게 한다. 자리와 순간은 지금 식(`Phase(g, 0.1, 0.6)`)을 따르고, 붙인 뒤 옆으로 빠져 스티커가 보인다. 스티커는 셀 곡면을 따라 휜 얇은 조각이면 좋다. 색은 지금 식 그대로
- 주인공: 셀, 등급 스티커

**품질검사 `inspection/check`** — 움직임이 바뀐다
- 같은 컨베이어. 셀 윗부분을 세 갈래 척이 잡고 **제자리에서 돌린다**. `Ce.Check` 0.05 ~ 0.95에 정확히 한 바퀴, 시작과 끝에는 스티커가 앞을 본다. 스티커는 셀과 함께 돈다. 척은 모터와 위 틀로 이어지고 홈과 스티커를 가리지 않는다
- **왼쪽**에 카메라가 달린 세로 축. 카메라 높이는 지금 `scanner`의 식(`PingPong(check * 5, 1)`)을 따른다. 카메라 옆에 비스듬한 띠 조명 두 개. 유리판(`scanner`)은 원통형에서 감춘다
- 오른쪽 검사등 다섯 개는 자리, 색, 차례 그대로. 뒤에 검은 표시등 기둥을 따로 만들어 받친다. 이름표 다섯 개가 도구와 겹치지 않는다
- 주인공: 셀, 등급 스티커, 검사등 다섯 개

다른 장면으로 넘어갔다 돌아왔을 때 셀의 회전과 자리가 남아 있지 않게 매번 정한다.

## 더할 테스트

`PouchSceneTests`의 방식을 따르고, 도우미가 `private`이면 새 파일에 옮겨 쓴다. 규격은 `CylinderSceneTests`의 `Use(method, size)`처럼 `CellType = "cylindrical"`과 `can_size`로 정한다.

- **UT-140**: 새 모델을 더했다면 이름이 다른 묶음과 겹치지 않고 모두 쓰임. 안 더했다면 이 묶음이 쓰는 모델이 모두 있음
- **UT-141**: 규격 다섯 × 9장면 × 진행도 여러 곳 × 모델 있음·없음에서 삼각형 120,000 이하
- **IT-140**: 같은 조합에서 오류 없음, 도구 막대(`piston`)의 위 끝이 안내 블록에 닿아 있음(0.01)
- **IT-141**: 주인공(셀, 닿는 핀 끝, 젖은 면, 스티커, 검사등)이 불투명한 부품에 가리지 않음. 창 992×944와 494×559에서 셀, 모니터 그림, 검사등이 화면 안. 카메라가 바로 자리로 가게 다른 묶음 장면을 먼저 띄운다
- **IT-142**: `Ce.Tray`가 0.55보다 작으면 어느 핀도 셀에 닿지 않고, 1이면 닿음(0.01). 트레이가 움직이는 동안 셀과 트레이의 간격이 그대로. `HotDays` 0과 아닐 때, `HotHeat` 차이가 열선 색을 바꿈. 등급 색, `DryCore`, 검사 주의가 화면을 바꿈. 검사 시작과 끝의 스티커 방향이 같고 중간에는 다름
- **IT-143**: 모든 장면을 그린 뒤 100번 더 그려도 GameObject와 Mesh 수가 같음. 파우치 활성화 장면을 (가) 파우치만 그렸을 때와 (나) 원통형을 모두 그린 뒤 그렸을 때 자리, 회전, 크기, 메시, 재질, 색, 이름표가 같음
- 재질에서 꺼낸 색은 성분마다 0.001까지 허용한다
- 기존 테스트의 기준은 바꾸지 않는다. 맞지 않는 것이 있으면 고치지 말고 파일과 줄을 보고한다

## 하지 말 것

- 커밋, 푸시, 브랜치 만들기. 유니티 실행
- `sim/`, `docs/`, `content/`, `prompts/`, `Assets/Resources/SimData/`, `Assets/Resources/Materials/`, `Assets/UI/`, `ProjectSettings/` 수정
- 파우치·전극·원통형 조립 장면, 완성품, 공장 라인, SEI 화면의 모습 바꾸기
- 외부 모델·그림·패키지 내려받기. 로고, 회사 이름, 실제 제품 이름 넣기
- 모르는 수치 지어내기. 화면용으로 정한 값에는 "화면용 값", 대표 모습에는 "대표 구성"이라고 주석을 단다

## 확인 방법

1. 컴파일 검사 (오류 0개). `py -3.15`가 안 되면 Blender에 든 Python으로 돌린다

```
py -3.15 tools/make_codex_check.py
dotnet build .codex_check/BatteryFactory.App.Tests.csproj -v q -nologo
```

2. 모델을 더했을 때만 만들기. 만든 뒤 기존 모델의 이름과 꼭짓점 수가 그대로인지 대조한다

```
& "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --factory-startup --python tools/blender/build_cylinder_frames.py
```

3. 블렌더 미리보기를 `.codex_check/preview/`에 그려 **직접 열어 보고** 떠 있는 도구, 겹침, 빈 배경을 고친다. 장면의 카메라 자세와 21700, 4680의 지름을 그대로 써서 본다
4. 코드(주석 포함)에는 `Assets/Resources/Fonts/KoreanUI.asset`의 `m_Unicode`에 있는 글자만 쓴다. 마지막에 한 번 대조한다

## 마지막 보고 (한국어)

- 만든 파일과 고친 파일, 장면별로 바꾼 것 한 줄씩
- 실행한 검사와 결과, 실행하지 못한 검사. 돌리지 않은 테스트를 통과했다고 쓰지 않는다
- 지시와 다르게 한 점과 이유, 대표 구성으로 그린 부분, 목록 밖 파일에 필요한 변경
