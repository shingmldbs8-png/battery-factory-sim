# 14. 코덱스 지시서: 파우치 확대 장면을 실제 설비처럼

> 설계: `docs/design/18_pouch_zoom_realism.md` · 실행: `powershell -File tools/run_codex_cylinder.ps1 -Job zoom -Batch 1`
> 아래 구분선 다음부터 코덱스에 그대로 넘긴다. 코덱스가 제작하고, Claude가 Unity 테스트·촬영·커밋을 맡는다.

---

너는 Unity 6(URP) C# 프로젝트에서 파우치 배터리 공정의 **확대 장면** 그래픽을 고친다. 코드 주석과 화면 글은 한국어, 이름은 영어로 쓴다.

공장 라인의 파우치 설비 9대는 이미 실제 설비처럼 바꿨다. 이번에는 그 설비를 눌렀을 때 나오는 확대 장면을 **"그 설비를 가까이서 본 모습"**으로 만든다. 동작과 조건 반영은 그대로 두고 모습만 바꾼다.

**요청받은 묶음 하나만 하고 멈춘다.**

## 먼저 읽고 볼 것

1. `CLAUDE.md`, `docs/design/18_pouch_zoom_realism.md` (공정별 모습, 화면용 규칙, 테스트 기준)
2. `docs/screenshots/52_pouch_zoom_before.png` (지금 모습. 그림 위 글자는 방식, 공정, 단계, 빈 배경 비율)
3. **맞춰야 할 품질**: `docs/screenshots/38_cylinder_batch2.png`, `39_cylinder_batch3.png`, `43_electrode_batch2.png`의 오른쪽 열 (이미 합격한 확대 장면)
4. **닮아야 할 설비**: `docs/screenshots/50_pouch_line_batch1.png`, `51_pouch_line_batch2.png` (이미 합격한 라인 설비). 도구의 종류와 배치를 여기에 맞춘다
5. `prompts/11_codex_cylinder_realism.md`의 "모든 장면의 공통 규칙" 전체. 도구가 기계에 달려 있어야 한다는 규칙, 기계 부품의 모습과 재질 표, 모델 만들기, 장면 코드 규칙을 **그대로 지킨다**. 그 문서의 묶음, 파일 목록, 빈 배경 한도, 하지 말 것은 이 문서의 것으로 바꿔 읽는다
6. 코드 (`unity/BatteryFactory/Assets/Scripts/App/`): `View/WorkpieceView.cs`, `WorkpieceView.Cell.cs`, `WorkpieceView.Extra.cs`, `WorkpieceView.Electrode.cs`(`BuildNotch`, `DrawNotch`), `WorkpieceView.ElectrodeRigs.cs`, `WorkpieceView.CylinderSeal.cs`, `WorkpieceView.CylinderSealRigs.cs`, `WorkpieceView.CylinderCell.cs`, `WorkpieceView.Slit.cs`(`Model`, `Block`, `Round`), `MachineRig.cs`, `StageLook.cs`, `FoilLook.cs`, `FactoryLine.Pouch*.cs`, `Core/MachineCycle.cs`, `Core/ProductionTimeline.cs`, `Core/WorkpieceTimeline.cs`, `tools/blender/build_cylinder_frames.py`, `build_electrode_frames.py`

## 묶음

| 묶음 | 내용 |
|---|---|
| 1 | 묶음 이름 `nd`, `stack`, `fold`: `notching`, `vacuum_dry`, `lami`, `stack`, `fold`, `zfold`, `hotpress`, `tab_weld` |
| 2 | 묶음 이름 `cell`: `forming`, `insert_seal`, `filling`, `vacuum_seal`, `wetting`, `formation`, `hot_aging`, `rt_aging`, `degassing`, `trimming`, `cycling`, `grading`, `inspection` |

## 고칠 수 있는 파일

`unity/BatteryFactory/Assets/` 기준. 이 목록 밖은 고치지 말고 마지막 보고에 이유를 적는다. `.meta` 파일은 만들지 않는다.

| 파일 | 묶음 | 내용 |
|---|---|---|
| (저장소 루트) `tools/blender/build_pouch_frames.py` (새로) | 1, 2 | 확대 장면 모델. 결과는 `Resources/Models/pouch_frames.fbx`, 4 MB 이하. 이름은 `cyf_p`로 시작하고 `cyf_line_`과 기존 모델 이름과 겹치지 않는다. 다른 FBX가 바뀌지 않게 한다. 2묶음에서는 1묶음 모델의 이름과 모양을 그대로 둔다 |
| `Scripts/App/View/WorkpieceView.PouchRigs.cs` (새로) | 1 | 노칭, 적층, 폴딩, 용접의 기계 틀 |
| `Scripts/App/View/WorkpieceView.PouchCellRigs.cs` (새로) | 2 | 파우치와 활성화 장면의 기계 틀 |
| `Scripts/App/View/MachineRig.cs` | 1, 2 | 부품을 **더하기만** 한다 |
| `Scripts/App/View/WorkpieceView.Electrode.cs` | 1 | `BuildNotch`, `DrawNotch`만 |
| `Scripts/App/View/WorkpieceView.Cell.cs`, `WorkpieceView.Extra.cs` | 1, 2 | 그 묶음의 장면만. `FilmMesh`의 모양 계산, `ShapeShell`, 완성품 화면(`BuildFinished`, `ShowFinished`)은 그대로 |
| `Scripts/App/View/WorkpieceView.cs` | 1, 2 | 그 묶음의 카메라 자세, 처음 보일 때 만드는 등록, 조명 연결만 |
| `Tests/EditMode/App/PouchSceneTests.cs` (새로) | 1, 2 | 아래 테스트 |

## 공통 요구

**그대로 둘 것**
- `WorkpieceTimeline`, `MachineCycle`, `DetailCatalog`, `Ce` 값, 제품(전극, 분리막, 파우치, 탭, 전해액)이 변하는 순간과 정도, 이름표의 글과 뜻
- 조건 반영: `v.Heat`, `v.HotHeat`, `v.Laser`, `w.TolMm`(어긋남), `w.ShownCathodes`(적층 수), `w.WeldArea`, `w.Defect(...)`의 표시, `w.Grade`, `w.Qc`, 셀 크기

**기계 틀**
- 도구 끝 → 몸통 → 축이나 실린더 막대 → 안내 블록 → 뒤판이나 기둥 틀 → 받침대가 모든 단계에서 이어진다. 움직이는 동안 막대가 안내 블록에서 빠지지 않는다. **떠 있는 도구 0개**
- 셀의 가로·세로는 조건에 따라 바뀐다(`w.SheetW`, `w.SheetH`, `w.CellW`, `w.CellL`). 틀은 가장 작은 셀과 가장 큰 셀에서 모두 도구, 제품과 맞아야 한다. **모델을 늘리지 않는다**: 기둥 간격과 레일 위의 자리처럼 위치로 맞추고, 길이가 바뀌는 롤·바·막대는 가운데 몸통만 늘어나는 단순한 원통이나 상자로 두고 양끝 부품은 크기를 지킨다
- `ToolBlue`와 `Warn`의 큰 덩어리를 없앤다. 뜨거운 부품은 금속 몸통에 **닿는 면만** 온도 색으로 한다
- 투명한 상자 하나로 그린 방은 문틀, 창, 문 손잡이, 배관이 있는 방으로 바꾼다. 유리는 아주 옅게 하고, 화면 전체를 뿌옇거나 붉게 덮지 않는다. 고온은 열선 판과 온도 표시로 보인다
- 뒤판은 제품보다 어둡게. 빈 배경은 장면마다 30% 이하, 평균 15% 이하. 색 판 한 장으로 가려 숫자만 맞추지 않는다. 카메라는 제품이 지금과 같거나 더 크게 보이게 맞춘다. 단계 안에서 시점을 크게 바꾸지 않고, `Aim`의 좌우 흔들림(±3도)에도 틀 끝 바깥이 드러나지 않게 한다
- 탭은 양방향이다(양극 -z, 음극 +z). 앞뒤 도구가 셀을 가리면 앞쪽 틀을 낮추거나 연다

**묶음과 조명**
- `nd`, `stack`, `fold`(1묶음)와 `cell`(2묶음)은 `cylinder`처럼 **처음 보일 때 만들고** 무대 조명과 반사를 붙인다. `StageLook.cs`는 고치지 않는다. 다른 코드가 이 묶음의 부품을 먼저 쓰는 곳이 있는지 확인한다. 특히 `microRoot`, `extrasRoot`는 원통형 활성화 장면이 빌려 쓰고, `OnDestroy`가 필름 메시를 지운다. `finished`는 지금처럼 둔다
- 무대 조명에서는 카메라의 먼 쪽이 18까지다. 큰 셀에서 잘리지 않는지 확인한다
- 기계 부품의 재질은 `StageSteel`, `StagePaint`. 파우치 필름, 분리막, 전극의 색이 조명 때문에 하얗게 뜨거나 까맣게 묻히지 않게 한다. 조명을 켠 뒤 전극 코팅과 분리막, 알루미늄과 구리가 구분돼야 한다

**수량**
- 무대 삼각형 120,000 이하. 파우치 필름과 젖은 자리 조각을 포함한다. 그리는 중에 GameObject, Mesh, 배열을 새로 만들지 않는다
- 움직이지 않는 부품은 색마다 한 모델로 합친다. 모델이 없을 때도 기본 도형으로 같은 자리에 같은 구성이 보인다

## 1묶음 요구: 장면마다

**노칭 `notching`** (`feed` → `notch` → `transfer`)
- 띠는 왼쪽 풀림 롤과 안내 롤에서 이어져 나온다. 지금은 토막이 허공에서 미끄러져 들어온다. 네 장이 잘리는 순서와 위치는 그대로 두고, 아직 안 잘린 쪽의 띠가 롤까지 이어지게 한다
- 금형: 기둥 네 개, 위판, 실린더, 펀치, 아래 다이. 레이저: 가로 레일과 이송대에 달린 레이저 머리와 렌즈, 연기 빨아들이는 관. `v.Laser`에 따라 하나만 보인다. 잘리는 자리와 탭이 보이게 앞을 연다
- 자투리는 받는 통으로 떨어진다. `transfer`의 낱장은 레일에 달린 흡착 그리퍼가 들고 간다. 그리퍼는 들린 낱장(`mv`)을 따라간다. 낱장 묶음이 쌓이는 받침에는 모서리 안내 핀

**진공건조 `vacuum_dry`** — 쌓인 전극이 앞이 열린 건조기 안 선반에 놓여 있다. 둥근 문은 옆으로 열려 있거나 앞이 잘려 안이 보인다. 열선 판, 진공 펌프, 배관, 압력 계기. 수분은 작고 옅은 알갱이. 있는 `oven`, `door`, `heater`, `pump` 부품을 먼저 살핀다

**라미네이션 `lami`** — 가열 롤 한 쌍(위아래)이 단위 셀을 물고 지나간다. 지금처럼 롤이 셀 위를 지나가는 움직임과 네 겹이 붙는 순서를 지킨다. 롤은 양끝 베어링 블록과 이송대, 모터로 이어진다. 롤 겉면만 온도 색을 옅게 띤다. 칼은 안내 축 두 개와 실린더에 달린다

**적층 `stack`, `zfold`** — 쌓는 자리는 받침, 모서리 안내 핀, 정렬 카메라. 그리퍼는 뒤 틀의 가로 레일 → 이송대 → 세로 실린더 → 흡착판으로 이어지고, 떨어지는 낱장(`fallPos`)을 따라간다. 옆에는 다음 낱장이 든 매거진. Z폴딩은 위쪽 분리막 롤(플랜지, 축), 장력 롤, 좌우로 오가는 접기 롤 한 쌍. 롤에서 쌓인 곳까지 분리막이 끊기지 않고 접기 롤이 띠와 함께 움직인다. 위 틀이 쌓이는 층과 탭을 가리지 않는다

**폴딩 `fold`** (`lay` → `fold`) — 긴 받침 컨베이어, 분리막 풀림 롤, 단위 셀을 올리는 그리퍼, 말아 접는 판이나 집게와 양끝 베어링. 접는 순서(묶음이 뒤집히며 다음 단위 셀 위로)를 지키고, 도는 축의 자리는 `hinge`를 따른다. 단위 셀이 허공에서 떨어지지 않고 그리퍼가 내려놓는다

**열 프레스 `hotpress`** — 기둥 네 개, 위 틀의 실린더, 위아래 가열 판. 판의 닿는 면만 온도 색. 단열판과 배관. 앞에서 층이 눌리는 것이 보여야 한다

**탭 용접 `tab_weld`** (`gather` → `lead`) — 양쪽 끝에 용접 머리가 하나씩: 진동자 → 증폭부 → 혼, 아래에 받침(앤빌). 뒤 기둥의 레일에 달린다. `gather`에서는 탭을 모으는 집게가 탭을 누르고, `lead`에서는 리드 공급 받침, 용접, 칼이 차례로 움직인다. 있는 `horn`, `anvil`, `shear` 부품을 먼저 살핀다. 불꽃은 닿는 동안만. 잘린 탭 끝은 통으로 떨어진다. 옆에서 보는 지금 시점에서 양쪽 탭이 모두 보여야 한다

## 더할 테스트

`ElectrodeRealismTests`와 `CylinderRealismTests`의 방식을 따른다. 그 파일의 도우미가 `private`이면 새 파일에 옮겨 쓴다.

- **UT-130, 131**: 새 모델의 이름, 모두 쓰임, 모든 단계의 삼각형 한도
- **IT-130**: 적층 세 방식 × 그 묶음의 모든 단계 × 모델 있음·없음 × 가장 작은 셀·큰 셀 × 진행도 여러 곳: 오류가 없고, 기계 부품의 재질이 무대 재질이며, 도구 막대가 안내 블록에 닿아 있음(오차 0.01)
- **IT-131**: 단계의 주인공이 불투명한 부품에 가리지 않음. 검사점은 **밖을 보는 삼각형의 가운데**로 잡는다. 셀 크기 둘 다 확인
- **IT-132**: 도구가 닿기 전에 제품이 변하지 않음. 조건 반영에 적은 것이 화면을 바꿈
- **IT-133**: 한 묶음을 모두 그린 뒤 100번 더 그려도 GameObject와 Mesh 수가 같음
- 재질에서 꺼낸 색은 끝자리가 달라진다. `Assert.AreEqual`로 비교하지 말고 성분마다 0.001까지 허용한다
- 기존 EditMode 테스트 214개의 기준은 바꾸지 않는다. 부품을 크기나 색으로 찾는 기존 테스트와 새 모습이 맞지 않으면 고치지 말고 파일과 줄을 보고한다

## 하지 말 것

- 커밋, 푸시, 브랜치 만들기. 유니티 실행
- `sim/`, `docs/`, `content/`, `prompts/`, `Assets/Resources/SimData/`, `Assets/Resources/Materials/`, `Assets/UI/`, `ProjectSettings/` 수정
- 전극·원통형 확대 장면, 공장 라인(`FactoryLine*`), SEI 화면의 모습 바꾸기
- 외부 모델·그림·패키지 내려받기. 로고, 회사 이름, 실제 제품 이름 넣기
- 모르는 수치 지어내기. 화면용으로 정한 값에는 "화면용 값", 대표 모습에는 "대표 구성"이라고 주석을 단다

## 확인 방법

1. 컴파일 검사 (오류 0개). `py -3.15`가 안 되면 Blender에 든 Python으로 돌린다

```
py -3.15 tools/make_codex_check.py
dotnet build .codex_check/BatteryFactory.App.Tests.csproj -v q -nologo
```

2. 모델 만들기

```
& "C:/Program Files/Blender Foundation/Blender 5.3/blender.exe" --background --factory-startup --python tools/blender/build_pouch_frames.py
```

3. 블렌더 미리보기를 `.codex_check/preview/`에 그려 **직접 열어 보고** 떠 있는 도구, 겹침, 빈 배경을 고친다. 장면의 카메라 자세와 셀 크기를 그대로 써서 본다
4. 코드(주석 포함)에는 `Assets/Resources/Fonts/KoreanUI.asset`의 `m_Unicode`에 있는 글자만 쓴다. 마지막에 한 번 대조한다

## 마지막 보고 (한국어)

- 만든 파일과 고친 파일, 장면별로 바꾼 것 한 줄씩
- 실행한 검사와 결과, 실행하지 못한 검사. 돌리지 않은 테스트를 통과했다고 쓰지 않는다
- 지시와 다르게 한 점과 이유, 대표 구성으로 그린 부분, 목록 밖 파일에 필요한 변경
