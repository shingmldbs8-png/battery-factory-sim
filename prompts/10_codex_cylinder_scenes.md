# 코덱스 작업 지시서: 원통형 제작 과정 장면

> 14.5의 1·2번(엔진과 연결부)이 끝나 실행할 수 있다. 실행은 Claude가 한다.
> 아래 구분선 다음부터가 코덱스에 넘기는 내용이다.

---

너는 Unity 6(URP) C# 프로젝트에서 원통형 배터리 제작 과정의 3D 장면을 만든다. 코드 주석과 화면 글은 한국어, 이름은 영어로 쓴다.
목표는 **기계가 진짜로 일하는 것처럼 보이는** 장면이다. 보는 사람이 "무엇이 닿아서 무엇이 변했는지" 바로 알아야 한다.

## 먼저 읽을 것

1. `CLAUDE.md` — 프로젝트 규칙
2. `docs/design/14_cylindrical.md` — 14.4의 **장면표, 장면 규칙, 조건 → 화면 변화 표가 이 작업의 요구사항**이다
3. `docs/design/12_machine_motion.md` 12.3 — 도구와 제품이 같은 시간표를 읽는 방식
4. 본보기 코드 (`unity/BatteryFactory/Assets/Scripts/App/`)
   - `View/WorkpieceView.Slit.cs`, `View/RibbonMesh.cs`, `Core/WebPath.cs` — 휘는 띠, 재질, 블렌더 모델 쓰는 법(`Model`)
   - `View/CanView.cs`, `View/LatheMesh.cs`, `Core/CanProfile.cs` — **이미 만들어 둔 셀 부품. 반드시 이것으로 셀을 그린다**
   - `View/WorkpieceView.CylinderCell.cs` — 같은 셀로 만든 활성화 장면 (완성 예시)
   - `Core/CylinderTimeline.cs`, `Core/WorkpieceTimeline.cs`(`WorkpieceState`, `WorkpieceSpec`), `Core/MachineCycle.cs`
   - `View/WorkModels.cs`, `tools/blender/build_slitter.py` — 설비 모델
   - `Assets/Tests/EditMode/App/SlitStageTests.cs`, `CylinderViewTests.cs` — 테스트 작성 방식

## 만들거나 고칠 파일

`unity/BatteryFactory/Assets/` 기준. **이 목록의 파일만 만들거나 고친다.**

| 파일 | 내용 |
|---|---|
| `Scripts/App/Core/CylinderPath.cs` (새로) | 나선 길이, 감은 수, 감기는 동안의 반지름과 회전각. Unity 화면과 무관한 순수 함수 |
| `Scripts/App/Core/CylinderCycle.cs` (새로) | 원통형 도구 사이클(움직이는 구간, 닿는 순간). `MachineCycle`과 같은 생각: 한 위상에서 도구 위치와 제품 변형을 함께 얻는다 |
| `Scripts/App/Core/CylinderTimeline.cs` (있음, 고쳐도 됨) | 지금은 상태가 진행률에 똑같이 비례한다. 도구가 닿기 전에는 0, 떨어진 뒤에는 1이 되도록 `CylinderCycle`과 맞춘다. `Cy` 값의 뜻과 이름, t = 0과 t = 1의 값은 바꾸지 않는다 |
| `Scripts/App/View/SpiralMesh.cs` (새로) | 감기는 네 겹 나선. 정점 배열을 재사용 |
| `Scripts/App/View/WorkpieceView.Cylinder.cs` (껍데기 있음) | `cyl_tab`, `cyl_notch`, `cyl_wind`, `cyl_move`, `cyl_disc` |
| `Scripts/App/View/WorkpieceView.CylinderSeal.cs` (껍데기 있음) | `cyl_insert` ~ `cyl_sleeve`, `cyl_plug` (나머지 전부) |
| `Tests/EditMode/App/CylinderSceneTests.cs` (새로) | UT-90, UT-96, UT-97(도구와 변형의 순서), IT-94, IT-95, IT-96 |
| (저장소 루트) `tools/blender/build_cylinder_line.py` (새로) | 설비 모델. 결과는 `Resources/Models/cylinder_line.fbx`. 물체 이름은 모두 `cyl_`로 시작 (`slitter.fbx`와 겹치면 안 됨) |

다른 파일은 고치지 않는다. 꼭 필요하면 고치지 말고 이유와 필요한 변경을 마지막 보고에 적는다.

## 연결부 규칙

- 껍데기의 메서드 이름과 인자는 그대로 둔다: `BuildCylinder(g)`, `DrawCylinder(s, w, stepId, tag, t, v)`, `CylinderPose(stepId, tag, w)`, `DisposeCylinderScenes()`와 Seal 쪽 네 개
- **부품은 모두 `Build…`에서 만든다.** 빛과 반사는 Build 직후 한 번 자동으로 붙는다. 그리는 중에 GameObject를 만들지 않는다
- 안 쓰는 부품은 매번 숨긴다 (`P.Hide()`, `On = false`). 다른 단계의 부품이 남아 보이면 안 된다
- 무대 단위는 `CanScale(w)`로 mm에서 바꾼다. 셀 높이가 늘 1.5(`CanStageHeight`)가 되고 지름은 비율대로 바뀐다. 셀은 세워 두고 열린 끝이 위(+y), 캔 바닥이 y = 0
- 셀 모습은 `CanLook.Of(s, w)`로 얻은 뒤 필요한 값(`Cut`, `RollLift`, `CapLift` 등)만 덧붙인다. 활성화 첫 장면(`wetting`)이 `CanLook.Of`를 그대로 쓰므로 여기에 맞아야 이어진다
- `t`는 단계 진행률(0~1), `Clock`은 일시정지를 따르는 시계다. 돌아가는 부품은 `Clock`이나 `t`만 쓰고 `Time`을 읽지 않는다
- 이름표는 `Labels.Add((글, 위치))`. 한 장면에 2~4개, 짧게
- 카메라 화각은 30도, 배경은 어둡다. `Pose(x, y, z, yaw, pitch, dist)`. 규격마다 지름이 다르니(0.4~0.86) 5종 모두 잘리지 않게 한다. 주인공이 화면 높이의 절반 이상을 채우게 가까이 잡는다
- 전극 띠 색: 양극 코팅 `CathodeBlack`, 음극 코팅 `AnodeGray`, 호일은 `Alu`와 `Copper`, 분리막 `Separator`. 설비는 `StageSteel`·`StagePaint` 재질

## 장면마다 꼭 보여야 하는 것

| 단계 | 보여야 하는 것 |
|---|---|
| `cyl_tab` | 전극 띠 두 줄(양극·음극)이 누워 있고 코팅 없는 칸에 탭이 놓임 → 혼이 눌러 붙음 → 테이프 롤러가 덮음. 용접 에너지가 용접점 크기로 |
| `cyl_notch` | 띠가 지나가며 레이저 빔이 끝단을 조각냄. 양 끝 구간은 그대로. 노칭 비율이 조각난 구간 길이로 |
| `cyl_wind` | 롤 네 개에서 띠 네 겹이 안내 롤을 돌아 심으로 모임. 감길수록 젤리롤이 굵어지고, 띠 속도와 겉면 속도가 맞음. `finish`에서 칼이 자르고 테이프로 고정. **가장 중요한 장면** |
| `cyl_move` | 붉은 빛 아래 회전 → 집게 줄이 젤리롤 여러 개를 함께 들어 옮김 |
| `cyl_disc` | 조각난 끝단이 바깥부터 안쪽으로 눕고, 집전판이 놓이고, 레이저가 지그재그 용접선을 그림 → 이송 |
| `cyl_insert` | 회전판이 돌고 젤리롤이 잘라 보이는 캔에 내려가 들어감 |
| `cyl_bottom` | 용접봉이 가운데 빈 곳으로 내려가 바닥에서 불꽃 (캔을 잘라 봄) |
| `cyl_terminal` | 아래쪽 단자 용접. 절연 고리가 단자와 캔을 떼어 놓은 것이 보임 |
| `cyl_bead` | 캔이 돌고 옆 롤러가 파고드는 만큼만 홈이 깊어짐. 균열 리스크가 0.33 이상이면 금 |
| `cyl_dry`, `cyl_dry_hole` | 데워지는 방, 빠져나가는 수분 |
| `cyl_fill`, `cyl_fill_hole` | 공기가 빠짐 → 노즐 줄이 여러 셀에 동시에 내려와 액면이 오름. 탭리스는 캡 구멍으로 |
| `cyl_crimp`, `cyl_crimp_hole` | 캡이 놓임(탭 방식은 탭을 캡에 용접) → 금형이 내려온 만큼 캔 끝이 말림. 누액 리스크가 0.33 이상이면 물방울 |
| `cyl_sleeve` | 튜브가 위에서 내려와 씌워지고 열로 줄어듦 → S자 통로로 이동 |
| `cyl_plug` | 마개가 구멍에 놓이고 용접 → 이동 |

## 꼭 지킬 것

- 도구가 제품에 **닿는 순간** 제품이 변한다. 도구와 제품이 각자 시간을 재지 않는다
- 앞 장면의 끝 모습과 다음 장면의 시작 모습이 같다
- 숫자를 장면 코드에 직접 적지 말고 `WorkpieceSpec`, `CanProfile`, 배치 상수에서 가져온다
- 화면에는 최대 14바퀴만 그리고(`w.ShownTurns`), 이름표에는 계산한 감은 수(`w.Turns`)를 쓴다
- 모델 파일이 없으면 기본 도형으로 그린다 (`Model` 도우미가 이미 그렇게 한다)
- 재질은 기존 `Resources/Materials`의 것을 쓴다. 외부 모델·그림·패키지를 내려받지 않는다
- 매 프레임 `new Mesh`, 배열 할당, LINQ를 쓰지 않는다. 삼각형은 무대당 60,000개 이하
- 로고, 회사 이름, 영상 화면을 넣지 않는다
- 모르는 수치를 지어내지 않는다. 화면용으로 정한 값에는 "화면용 값"이라고 주석을 단다
- 화면 글에는 이미 글꼴에 있는 흔한 한글을 쓴다. 위·아래 첨자 숫자와 그림 글자는 쓰지 않는다

## 하지 말 것

- 커밋, 푸시, 브랜치 만들기
- `sim/`, `docs/`, `content/`, `Assets/Resources/SimData/`, `Assets/Resources/Materials/`, `ProjectSettings/` 수정
- 이미 있는 테스트의 기준을 낮추거나 지우기
- 파우치 장면 수정, Unity 에디터 실행

## 컴파일 검사

Unity 없이 문법과 형식을 검사할 수 있다. `.codex_check/`는 git이 무시하는 임시 폴더다.

```
dotnet build .codex_check/BatteryFactory.App.Tests.csproj -v q -nologo
```

**오류 0개로 끝내야 한다.** Unity 테스트와 화면 촬영은 Claude가 따로 한다. 실행하지 못한 테스트는 통과했다고 쓰지 말고 "실행 못 함"이라고 적는다.
블렌더는 `C:/Program Files/Blender Foundation/` 아래에 있다. 명령줄로 실행이 안 되면 스크립트만 남기고 보고에 적는다.

## 순서

1. `CylinderPath`와 `CylinderCycle`, 그 테스트
2. `CylinderTimeline`을 사이클에 맞추기
3. `SpiralMesh`와 `cyl_wind`
4. `cyl_tab`, `cyl_notch`, `cyl_move`, `cyl_disc`
5. `cyl_insert`부터 `cyl_plug`까지
6. 블렌더 스크립트와 모델 연결
7. 컴파일 검사, 스스로 다시 읽으며 규칙 확인

## 마지막 보고 (한국어)

- 만든 파일과 장면표에서 끝낸 단계, 남은 단계
- 실행한 검사와 결과, 실행하지 못한 검사
- 설계와 다르게 한 점과 이유
- 연결부에 필요한 변경
