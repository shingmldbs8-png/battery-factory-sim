# 코덱스 작업 지시서: 전극 공정을 실제 설비처럼, 호일은 얇게

> `docs/design/16_electrode_realism.md`가 **승인된 뒤에** 실행한다.
> 명령줄: `powershell -File tools/run_codex_cylinder.ps1 -Job electrode -Batch 1`
>
> 아래 구분선 다음부터가 코덱스에 넘기는 내용이다.

---

너는 Unity 6(URP) C# 프로젝트에서 배터리 전극 공정 장면의 그래픽을 고친다. 코드 주석과 화면 글은 한국어, 이름은 영어로 쓴다.

사용자의 요청은 두 가지다. **"전극 공정도 다 조립 공정처럼 바꿔줘"**, **"호일은 좀 더 얇게 표현해줘"**. 동작과 조건 반영은 그대로 두고 모습을 바꾼다.

**요청받은 묶음 하나만 하고 멈춘다.**

## 먼저 읽고 볼 것

1. `CLAUDE.md`, `docs/design/16_electrode_realism.md` (요구사항, 호일 두께 표, 테스트 기준)
2. `docs/screenshots/41_electrode_before.png` (지금 모습), `.codex_check/electrode_before/` (한 장씩)
3. `docs/screenshots/37_cylinder_batch1.png`, `38_cylinder_batch2.png`의 오른쪽 열 (**맞춰야 할 품질**. 이미 합격한 조립 장면)
4. `prompts/11_codex_cylinder_realism.md`의 "모든 장면의 공통 규칙" 전체와 "확인 방법" — **이번에도 그대로 지킨다**. 특히 도구 끝 → 몸통 → 축 → 안내 블록 → 틀 → 받침이 이어져 보여야 한다. 그 문서의 묶음, 파일 목록, "하지 말 것"은 이 문서의 것으로 바꿔 읽는다
5. 코드 (`unity/BatteryFactory/Assets/Scripts/App/`): `View/WorkpieceView.cs`, `WorkpieceView.Electrode.cs`, `WorkpieceView.Slit.cs`, `WorkpieceView.Cylinder.cs`, `WorkpieceView.Cell.cs`, `WorkpieceView.Extra.cs`, `MachineRig.cs`, `RibbonMesh.cs`, `FactoryLine.cs`, `FactoryLine.Cylinder.cs`, `Core/WebPath.cs`, `UI/CrossSectionView.cs`, `tools/blender/build_cylinder_frames.py`

## 묶음

| 묶음 | 내용 |
|---|---|
| 1 | 호일 두께와 색(전체) + 코팅·건조 장면 |
| 2 | 믹싱 장면 + 롤프레스·슬리팅 장면의 틀 |
| 3 | 공장 라인의 전극 설비 6대 |

2·3묶음의 자세한 요구는 그 묶음을 시작할 때 더한다.

## 1묶음에서 고칠 수 있는 파일

`unity/BatteryFactory/Assets/` 기준. 이 목록 밖은 고치지 말고 마지막 보고에 이유를 적는다.

| 파일 | 내용 |
|---|---|
| (저장소 루트) `tools/blender/build_electrode_frames.py` (새로) | 전극 장면 모델. 결과는 `Resources/Models/electrode_frames.fbx`, 4 MB 이하. `build_cylinder_frames.py`는 고치지 않는다 (도우미 함수를 불러 써도 된다) |
| `Scripts/App/View/FoilLook.cs` (새로) | 호일 두께와 색의 규칙 한 곳 |
| `Scripts/App/View/WorkpieceView.Electrode.cs` | 코팅·건조 장면, 파우치 노칭의 호일 두께 |
| `Scripts/App/View/WorkpieceView.ElectrodeRigs.cs` (새로) | 전극 장면의 기계 틀. 위 파일이 길어지지 않게 나눈다 |
| `Scripts/App/View/MachineRig.cs` | 전극용 부품을 **더하기만** 한다. 모델 이름은 지금 규칙(`cyf_이름_색`)대로, 이미 있는 이름과 겹치지 않게 |
| `Scripts/App/View/WorkpieceView.cs` | `coating/*` 카메라 자세와 조명 연결만 |
| `Scripts/App/View/WorkpieceView.Slit.cs` | 호일 두께와 감긴 롤 옆면만 |
| `Scripts/App/View/WorkpieceView.Cylinder.cs` | 탭 용접·노칭 장면의 호일 두께와 롤 옆면만 |
| `Scripts/App/View/WorkpieceView.Cell.cs`, `WorkpieceView.Extra.cs` | 전극 층의 호일과 호일 탭의 두께만. 두꺼운 리드(용접해 붙이는 탭)는 호일이 아니므로 그대로 |
| `Scripts/App/View/FactoryLine.cs`, `FactoryLine.Cylinder.cs` | 띠와 롤의 두께와 색만. 설비 모습은 3묶음에서 바꾼다 |
| `Scripts/App/UI/CrossSectionView.cs` | 코팅·롤프레스 단면 그림의 호일 띠를 8, 6에서 3으로 |
| `Tests/EditMode/App/ElectrodeRealismTests.cs` (새로) | UT-110·111, IT-110·112의 1묶음 부분 |
| `Tests/EditMode/App/SlitStageTests.cs` | 삼각형 한도 60,000 → 120,000만 |

`.meta` 파일은 만들지 않는다. Unity가 만든다.

## 1묶음 요구: 호일

- 두께 규칙: `max(실제 µm × 그 장면의 코팅 배율, 0.008)`. 실제 값은 `steps.json`의 `al_foil_um` 15, `cu_foil_um` 8이고, 엔진 상수(`Consts.Cell`)로 읽는다. 코팅 장면의 배율은 `UmToUnit`, 롤프레스·슬리팅은 `UmToUnit * SlitCoatScale`이다. 나머지는 설계 16.4의 표를 그대로 쓴다. 숫자는 `FoilLook`에만 둔다
- 지금 `FoilHalf`는 양극·음극이 같은 상수다. 극마다 달라지므로 두께를 쓰는 길 계산(`halfT`, `halfP`)과 층의 `Lo`·`Hi`에 같은 값을 넣어 **코팅과 호일 사이가 뜨거나 겹치지 않게** 한다
- 호일이 얇아진 만큼 코팅, 용접점, 테이프, 받침(앤빌), 도구 끝의 높이도 함께 맞춘다. 원통형 탭 용접·노칭 장면에서 떠 보이는 틈이 생기면 안 된다. 이 두 장면에서 도구가 닿는 순간과 시간표는 바꾸지 않는다
- 코팅이 끝난 전극은 검은색이고, 호일은 **코팅 없는 가장자리와 옆에서 보이는 가는 선**으로만 보인다
- 감긴 롤의 옆면: 어두운 전극 색 바탕에 가는 호일 고리 여러 줄. 지금 탭 용접·노칭 장면은 원판 전체가 구리색이고, 롤프레스의 감긴 롤은 바깥 테두리가 굵다. 둘 다 고친다. 맨 호일 롤(코터의 풀림 롤)만 전체가 호일 색이다
- 공장 라인: 코터의 풀림 롤과 다이 앞의 맨 호일만 호일 색. 코터의 되감기 롤, 롤프레스와 슬리터의 띠와 롤, 탭 용접기로 들어가는 롤은 코팅 색에 가는 호일 가장자리. 전극 구별이 어려워지지 않게 가장자리 색(알루미늄, 구리)은 남긴다. `Line_NodesStagesAndPasses` 등 라인 테스트의 이름·태그·재질 규칙을 지킨다
- 맨 호일은 얇은 금속박 느낌: `StageFoil` 재질, 매끈하고 반짝이게. 새 재질 파일은 만들지 않는다
- 얇은 면이 서로 겹쳐 깜빡이지 않게 층 사이를 조금 띄운다 (0.001 이상)

## 1묶음 요구: 코팅·건조 장면 (`coating`)

근거 표시: **[확인]** 공개 자료, **[대표]** 일반적인 모습 (코드 주석에 "대표 구성"이라고 적는다)

- 왼쪽에서 오른쪽으로 [확인] 풀림 롤 → 장력 롤 → 코팅 머리 → 건조로 → 두께 센서 → 견인 롤 → 되감기 롤. 한 뒤판과 틀에 모두 달려 있고, 조립 장면처럼 흰 외함 기둥, 알루미늄 틀, 조작반, 배관이 뒤를 채운다
- **풀림·되감기**: 심을 앞뒤로 잡는 축과 플랜지, 베어링 집. 풀린 만큼 가늘어지고 감긴 만큼 굵어진다. 회전은 띠 속도와 맞춘다
- **코팅 머리**: [확인] 위아래 두 쪽을 볼트로 조인 금속 다이. 입술 끝이 좁은 틈이고, 호일은 크롬 도금된 큰 받침 롤 위를 지난다. [확인] 펌프와 간헐 밸브에서 다이로 배관이 이어진다. [대표] 다이는 받침 롤 옆이나 위에 비스듬히 두되 젖은 코팅이 시작되는 줄이 보여야 한다. 다이는 레일 위에서 앞뒤로 조금 움직이고 `unwind` 단계에서는 물러나 있다. 지금의 파란 상자와 떠 있는 투명 통은 없앤다. 슬러리가 줄어드는 모습은 틀에 달린 작은 투명 탱크나 배관 속 색으로 남긴다
- **건조로**: [확인] 세 구역. 흰 외함과 두꺼운 단열 벽, 지붕의 순환 팬과 배기관. 앞쪽 벽은 잘라 내거나 아주 옅은 창으로 열어 안이 보이게 한다. [대표] 띠 위아래의 납작한 노즐과 받침 롤. 온도에 따라 노즐이나 열선 색이 바뀐다(`FactoryLine.HeatColor(v.Heat)`). 화면 전체를 주황색으로 덮지 않는다. 증기는 작고 부드럽게
- **두께 센서**: [대표] 띠를 감싸는 C자나 O자 틀. 위아래 센서 머리가 폭 방향 레일을 타고 오간다. 초록 빛줄기는 가늘게
- 젖은 코팅은 두껍고 반짝이고, 마른 코팅은 얇고 거칠다. 띠는 롤 사이에서 팽팽한 직선이고 롤을 감아 돈다 (`RibbonMesh`와 `WebPath`를 쓰면 된다)
- `WorkpieceTimeline`의 값(`El.Foil`, `Coat`, `Dry`, `Gauge`, `Roll`)과 뜻은 그대로. 코팅은 다이가 닿은 곳부터 생긴다. 한 면만 바른다
- 지금 있는 조건 반영을 모두 지킨다: 코팅 두께(`WetUm`, `DryUm`), 온도, 속도(`v.Rate`), 갈라짐·바인더 쏠림 표시. 이름표 문구도 그대로 두고 자리만 맞춘다
- 카메라는 단계마다 지금과 비슷한 쪽을 보되 빈 배경을 채운다. 장면마다 빈 배경 55% 이하, 평균 35% 이하 (지금 `unwind` 69%, `rewind` 67%)
- 양극과 음극, 모델이 있을 때와 없을 때 모두 그려져야 한다. 삼각형 120,000 이하

## 1묶음에 더할 테스트

- UT-110: `FoilLook`의 값이 설계 16.4 표와 1% 안에서 같다. 실제로 그려진 메시의 두께도 잰다
- UT-111: 코팅 장면에서 호일 ÷ 한 면 마른 코팅 = 실제 비율 (1%)
- 코팅과 호일이 떨어지거나 파고들지 않음 (롤프레스·슬리팅 포함)
- 코팅 장면 5단계 × 양극·음극 × 모델 있음·없음: 삼각형 한도, 다시 그려도 새 물체·메시 0개, 제품이 도구에 가려지지 않음(`CylinderRealismTests`의 가림 검사 방식), 다이 입술이 코팅 시작 줄에 닿음
- 온도, 로딩, 갈라짐이 화면을 바꿈

## 하지 말 것

- 커밋, 푸시, 브랜치 만들기. 유니티 실행
- `sim/`, `docs/`, `content/`, `prompts/`, `Assets/Resources/SimData/`, `Assets/Resources/Materials/`, `ProjectSettings/` 수정
- `WorkpieceTimeline`, `CylinderCycle`, `CylinderTimeline`의 시간표 바꾸기
- 위에 적은 것 말고 기존 테스트의 기준을 바꾸거나 지우기
- 합격한 원통형 조립 장면의 기계 모습 바꾸기 (호일 두께와 롤 옆면만)
- 외부 모델·그림·패키지 내려받기. 로고, 회사 이름, 실제 제품 이름 넣기
- 모르는 수치 지어내기. 화면용으로 정한 값에는 "화면용 값"이라고 주석을 단다

## 마지막 보고 (한국어)

- 만든 파일과 고친 파일, 장면별로 바꾼 것 한 줄씩
- 실행한 검사와 결과, 실행하지 못한 검사. 돌리지 않은 테스트를 통과했다고 쓰지 않는다
- 지시와 다르게 한 점과 이유, [대표]로 그린 부분, 목록 밖 파일에 필요한 변경
