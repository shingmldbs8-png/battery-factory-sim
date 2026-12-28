# API 스키마 (Unity ↔ 시뮬레이션 엔진)

> 상태: 승인·구현됨 · 버전 `0.4` · 개발 서버 주소 `http://localhost:8000`
> 이 문서는 두 곳에서 같은 계약으로 쓴다.
> 1. **Unity 내부 계약**: `ISimBackend`의 메서드 입출력 (게임 실행 시 `LocalSimBackend`가 오프라인으로 처리)
> 2. **Python 개발 서버 HTTP API**: 같은 JSON을 HTTP로 주고받음 (에디터에서 결과 대조용 `HttpSimBackend`)
>
> Unity의 C# DTO와 Python의 Pydantic 모델은 이 문서를 그대로 따른다. 바꿀 때는 이 문서부터 고친다.

| ISimBackend 메서드 | HTTP (개발 서버) |
|---|---|
| `Initialize()` | `GET /health` |
| `GetSteps(level, cellType, cathodeMaterial)` | `GET /steps?level=&cell_type=&cathode_material=` |
| `GetPresets(cellType)` | `GET /presets?cell_type=` |
| `Simulate(req)` | `POST /simulate` |
| `Design(spec)` | `POST /design` |
| `Preview(req)` | `POST /preview` |
| `Compare(a, b)` | `POST /compare` |
| `GetContent(process, level)` | `GET /content/{process}?level=` |

## 공통

| 항목 | 규칙 |
|---|---|
| 형식 | JSON, UTF-8, 필드 이름 snake_case |
| 난이도 | `level`: `beginner` · `intermediate` · `advanced` |
| 신뢰도 | `confidence`: `high` · `medium` · `trend` |
| 방향 | `direction`: `up` · `down` · `flat` (화면에는 ↑ ↓ →) |
| 리스크 등급 | `level`: `low`(score < 0.33) · `medium`(< 0.66) · `high` |
| 셀 형식 | `cell_type`: `pouch` · `prismatic` · `cylindrical` |
| 양극재 | `cathode_material`: `nmc811`(기본) · `lfp`. 없으면 `nmc811` (예전 저장 데이터와 호환) |
| 시간 초과 | `HttpSimBackend`만 해당: `/simulate` 10초, 나머지 3초 |

### Metric (모든 결과 값)

```json
{ "value": 3.42, "unit": "Ah", "confidence": "high", "sources": ["pybamm_chen2020"], "note": "0.2C 방전 기준" }
```

### Risk

```json
{ "id": "short_circuit", "label": "단락", "score": 0.42, "level": "medium",
  "cause": "정렬 공차가 커서 오버행 마진 부족", "confidence": "trend", "sources": ["src_id"] }
```

### Error

```json
{ "error": { "code": "out_of_range", "field": "cathode.rs.line_load_n_mm",
             "message": "허용 범위 밖입니다", "allowed": [0, 3000] } }
```

`code`: `out_of_range` · `unknown_step` · `unknown_input` · `invalid_request`(형식 오류) · `not_implemented`(준비 중 형식) · `content_not_ready`(404) · `simulation_failed` · `data_load_failed`
계산표 범위 밖은 오류가 아니라 `warnings`에 문장으로 넣고 성능 신뢰도를 medium으로 낮춘다.

## 조건 세트 `SimulateRequest`

```json
{
  "cell_type": "pouch",
  "level": "intermediate",
  "stacking_method": "lami_stack",
  "cathode_material": "nmc811",
  "conditions": {
    "cathode.mixing":  { "solid_content_pct": 70, "active_pct": 96, "conductive_pct": 2, "binder_pct": 2, "mix_time_min": 60, "mix_speed_rpm": 1500 },
    "cathode.coating": { "target_loading_mg_cm2": 20, "coating_speed_m_min": 20, "drying_temp_c": 110 },
    "cathode.rs":      { "press_mode": "line_load", "line_load_n_mm": 1000, "target_density_g_cc": null },
    "anode.mixing":    { "...": "양극과 같은 키" },
    "anode.coating":   { "target_np_ratio": 1.10, "coating_speed_m_min": 20, "drying_temp_c": 90 },
    "anode.rs":        { "...": "양극과 같은 키" },
    "nd":              { "notching_method": "laser", "vacuum_dry_temp_c": 120, "vacuum_dry_time_h": 12 },
    "lami_stack":      { "n_layers": 20, "align_tol_mm": 0.3, "lami_temp_c": 90, "lami_pressure_mpa": 1.0 },
    "pkg":             { "seal_temp_c": 190, "seal_time_s": 3, "pouch_size": "M" },
    "filling":         { "electrolyte_g_ah": 1.6, "wetting_time_h": 24 },
    "formation":       { "c_rate": 0.1, "cutoff_v": 4.2, "temp_c": 25 },
    "tab_weld":        { "weld_energy_pct": 100 },
    "aging_degassing": { "hot_days": 1, "hot_temp_c": 45, "aging_days": 7, "aging_temp_c": 25 }
  }
}
```

- `stacking_method`: `lami_stack`(라미·스택) · `stack_fold`(라미·폴딩) · `azs`(Z폴딩 + 열 압착). `stack_fold`는 키만 `"stack_fold"`로 바뀌고 입력은 `lami_stack`과 같다
- `stacking_method`가 `azs`면 `lami_stack` 대신 `"azs": { "n_layers", "align_tol_mm", "heat_press_temp_c", "heat_press_pressure_mpa" }`
- 빠진 공정·키는 기본값으로 채운다. 위 숫자는 **자리 표시용 예시**이고, 실제 기본값·범위·단위는 `GET /steps`가 기준 (구현 때 `docs/models.md`에 출처와 함께 확정)
- 0.3에서 더한 조건: `tab_weld.weld_energy_pct`(추천 에너지 대비 %), `aging_degassing.hot_days`·`hot_temp_c`. 예전 저장 데이터처럼 값이 없으면 기본값으로 채운다. 용접 100 %·고온 0일이면 0.2와 결과가 같다
- `grading`(충방전·그레이딩·품질검사)은 입력이 없고 성능 계산 뒤에 채운다. 출력: `measured_capacity_ah`, `capacity_ratio_pct`, `grade`(3 = A, 2 = B, 1 = C), `qc_voltage`·`qc_resistance`·`qc_thickness`·`qc_visual`·`qc_leak`(1 = 통과, 0 = 주의), `qc_pass_count`. 등급·합격 경계는 학습용 기준. `/preview` 목록에는 넣지 않는다
- 양극재마다 범위·기본값이 다른 입력은 4개: `cathode.mixing.particle_d50_um`, `cathode.rs.target_density_g_cc`, `filling.electrolyte_g_ah`, `formation.cutoff_v`. 값은 `steps.json`의 `constants.cathodes.{id}.input_overrides`에 있고 `GET /steps`는 이를 반영해 돌려준다
- 양극재를 바꿀 때는 위 4개만 새 재료의 기본값으로 돌아가고 나머지 조건은 유지한다 (Python `with_material`, C# `WithMaterial`)
- 모르는 양극재는 `unknown_input` (field `cathode_material`)
- `press_mode`: `line_load`(선압 입력) 또는 `density`(목표 밀도 입력)
- 음극 코팅은 로딩 대신 **목표 N/P 비**를 입력하고, 음극 로딩은 양극 로딩으로부터 계산한다 (실제 설계 방식, 출력 `anode.coating.loading_mg_cm2`)
- 양극 믹싱에만 `particle_d50_um`(고급)이 있다. 음극 입자 크기는 Chen2020 값으로 고정
- `cell_type`이 `cylindrical`이면 조립 공정 키가 바뀐다. 전극·활성화 공정 키는 같다. `prismatic`은 준비 중(`not_implemented`)
  - `stacking_method`: `winding`(탭 방식) · `winding_tabless`(탭리스). 없으면 형식의 첫 방식(`lami_stack`, `winding`)
  - `"winding": { "can_size": "21700", "tension_pct", "align_tol_mm", "speed_pct", "core_mm" }`, 규격은 `18650` · `21700`
  - `"winding_tabless"`: 위 입력 + `notch_share_pct`, 규격은 `4680` · `4695` · `46120`
  - `"can_assembly": { "bead_depth_pct", "crimp_pressure_pct" }`, `"cell_drying": { "dry_temp_c", "dry_time_h" }`, `tab_weld`는 파우치와 같음
  - 출력: `winding*.cathode_length_mm`·`anode_length_mm`·`cathode_height_mm`·`n_turns`·`roll_diameter_mm`·`overhang_margin_mm`·`foil_resistance_mohm`, `can_assembly.cell_diameter_mm`·`cell_height_mm`·`cell_volume_cm3`·`bead_hold_idx`·`seal_strength_idx`, `aging_degassing.can_gas_idx`(파우치의 `residual_gas_idx` 자리)
  - 새 리스크: `electrode_break`(전극 끊어짐), `can_crack`(캔 균열)

- `voltage_window`(선택, 0.4): `{ "upper_v": 4.1, "lower_v": 2.8 }`. 방전 곡선 가운데 쓰는 구간만 남긴다. 없거나 기본 범위면 0.3과 결과가 같다. 범위는 `steps.json`의 `constants.spec.voltage` (NMC811 상한 3.9~4.2 V · 하한 2.5~3.2 V, LFP 3.4~3.6 V · 2.5~3.0 V). 좁히면 용량·에너지는 `medium`, 1C·2C 값은 `trend`

## 셀 스펙 `CellSpec` (0.4)

게임 화면이 보내는 값의 전부. 장비 조건은 사용자가 정하지 않고 엔진이 채운다 (`docs/design/21_cell_spec.md`).

```json
{ "cell_type": "pouch", "level": "beginner", "stacking_method": "lami_stack", "cathode_material": "nmc811",
  "can_size": null, "upper_v": 4.1, "lower_v": 2.5, "target_wh_l": 551, "target_wh": 111 }
```

- `target_wh_l`(목표 에너지밀도), `target_wh`(목표 셀 에너지, 파우치만)가 없으면 균형형 · 20층
- `can_size`는 원통형만. 원통형의 셀 에너지는 규격과 에너지밀도로 정해진다

## 엔드포인트

### `GET /health`

```json
{ "status": "ok", "api_version": "0.4", "engine": "python", "pybamm_version": "26.12.0.0",
  "table_version": "perf_table_v1", "table_validated": true }
```

### `GET /steps?level=beginner`

조건 패널을 만들 메타데이터. 난이도에 노출되는 입력만 준다.

```json
{ "steps": [ {
  "id": "cathode.rs", "name": "양극 RS (롤프레스·슬리팅)", "stage": "electrode",
  "inputs": [ { "name": "line_load_n_mm", "label": "압연 선압", "unit": "N/mm",
                "min": 0, "max": 3000, "rec_min": 500, "rec_max": 1500, "default": 1000,
                "levels": ["beginner", "intermediate", "advanced"] } ],
  "trends": [ { "input": "line_load_n_mm", "metric": "porosity", "direction": "down",
                "strength": 0.9, "reason": "압밀로 기공 감소", "sources": ["src_id"] } ],
  "explain": "레벨에 맞는 설명 한 단락"
} ] }
```

### `GET /presets`

```json
{ "presets": [ { "id": "balanced", "name": "균형형", "description": "처음 만들기 좋은 표준 조건",
                 "request": { "...": "SimulateRequest" } } ] }
```

`material_conditions`(선택): 양극재마다 다른 입력의 값. 예 `{ "lfp": { "cathode.mixing": { "particle_d50_um": 0.08 } } }`. 없으면 그 재료의 기본값을 쓴다.

프리셋: `balanced`(균형형), `high_energy`(고에너지형: 로딩↑·밀도↑), `high_power`(고출력형: 로딩↓·공극률↑)

### `POST /simulate?mode=table|direct`

`mode=table`(기본): 앱과 같은 계산표 보간. `mode=direct`: PyBaMM DFN 직접 계산(개발 대조용, 결과 캐시).
요청: `SimulateRequest` · 응답:

```json
{
  "run_id": "r_20261214_0001",
  "elapsed_ms": 1840,
  "cached": false,
  "mode": "table",
  "steps": [ { "step_id": "cathode.rs", "name": "양극 RS",
               "outputs": { "thickness_um": { "Metric": "..." }, "porosity": { "Metric": "..." } },
               "risks": [ { "Risk": "..." } ] } ],
  "design": { "pos_thickness_um": { "Metric": "..." }, "n_layers": { "Metric": "..." } },
  "performance": {
    "capacity_ah": { "Metric": "..." },
    "energy_wh": { "Metric": "..." },
    "mean_voltage_v": { "Metric": "..." },
    "wh_per_kg": { "Metric": "..." },
    "wh_per_l": { "Metric": "..." },
    "ice_pct": { "Metric": "..." },
    "retention_2c_pct": { "Metric": "..." },
    "dcir_trend": { "Metric": "..." },
    "rate_table": [ { "c_rate": 0.2, "capacity_ah": { "Metric": "..." } } ],
    "curves": [ { "c_rate": 0.2, "x_label": "용량 (Ah)", "y_label": "전압 (V)",
                  "x": [0.0, 0.1], "y": [4.2, 4.1], "confidence": "high", "sources": ["pybamm_chen2020"] } ],
    "cycle_trend": { "x_label": "사이클", "y_label": "용량 유지율 (%)", "x": [0, 100], "y": [100, 97],
                     "confidence": "trend", "sources": ["src_id"] }
  },
  "risks": [ { "Risk": "..." } ],
  "warnings": [ "양극 건조 온도가 추천 범위 밖입니다" ]
}
```

`{ "Metric": "..." }`는 위 Metric 객체 자리 표시.

`performance.voltage_window`: 전압 범위를 좁혔을 때만 있다. `{ "upper_v", "lower_v", "start_ah", "end_ah", "full_curve" }` — 자르기 전 0.2C 곡선과 쓰는 구간의 자리.

### `POST /design`

요청: `CellSpec` · 응답 `DesignResponse`:

```json
{ "spec": { "...": "빈 값을 채운 CellSpec" }, "request": { "...": "SimulateRequest" },
  "style": 0.82, "layers": 18, "ranges": { "wh_l": [442, 561], "wh": [62, 185] },
  "limits": [], "breakdown": { "mass_g": { "cathode_coat": 210.0 }, "volume_cm3": { "cathode_coat": 70.0 } },
  "response": { "...": "SimulateResponse" } }
```

- `style`: −1 고출력형 세트 · 0 기본값 · 1 고에너지형 세트. 이 사이에서만 찾는다
- `ranges`: 지금 전압에서 닿을 수 있는 최소·최대
- `breakdown`: 무게(`cathode_coat` · `anode_coat` · `foils` · `separator` · `electrolyte` · `case`)와 부피(전해액 제외, `case`는 외장과 빈 공간). 합은 셀 무게·외형 부피와 같다
- `limits`: 목표에 닿지 못한 까닭. `density_min` · `density_max` · `energy_min` · `energy_max`

### `POST /preview`

```json
{ "base": { "...": "SimulateRequest" },
  "change": { "step": "cathode.rs", "input": "line_load_n_mm", "value": 1500 } }
```

응답 (PyBaMM 호출 없음, 0.3초 이하):

```json
{ "elapsed_ms": 12,
  "effects": [ { "rank": 1, "metric": "cathode.rs.porosity", "label": "양극 공극률", "direction": "down",
                 "magnitude": 1.0, "base": 0.2977, "value": 0.2318, "reason": "압밀로 기공이 줄어듦", "confidence": "medium" },
               { "rank": 2, "metric": "perf.wh_per_l", "label": "체적 에너지밀도", "direction": "up",
                 "magnitude": 0.21, "base": 585.1, "value": 600.2, "reason": "전극이 얇아져 셀 부피가 줄어듦", "confidence": "medium" } ] }
```

- 양극재 변경 미리보기: `"change": { "step": "cell", "input": "cathode_material", "value": "lfp" }`. 이유는 `constants.cathodes.{id}.switch_trends`
- `metric`: 평탄화된 지표 키. 공정 출력 `{step_id}.{출력}`, 성능 `perf.{지표}`, 설계 `design.{값}`, 리스크 `risk.{id}`
- `magnitude`: 0~1 상대 크기 (가장 큰 변화 = 1, 순위용). 방향표에 있는 지표를 먼저, 그다음 변화 크기 순
- 0.2% 미만 변화(리스크는 0.002 미만)는 → 로 보고 목록에서 뺀다

### `POST /compare`

```json
{ "a": { "...": "SimulateRequest" }, "b": { "...": "SimulateRequest" }, "labels": ["A", "B"] }
```

응답:

```json
{ "labels": ["A", "B"], "a": { "...": "SimulateResponse" }, "b": { "...": "SimulateResponse" },
  "diff": [ { "metric": "perf.wh_per_l", "label": "체적 에너지밀도", "unit": "Wh/L",
              "a": 650.0, "b": 690.0, "delta": 40.0, "delta_pct": 6.2,
              "direction": "up", "confidence": "medium" } ],
  "changed_inputs": [ { "step": "cathode.rs", "input": "line_load_n_mm", "a": 1000, "b": 1500 } ] }
```

### `GET /content/{process}?level=beginner`

`process`: `materials` · `mixing` · `coating` · `rs` · `nd` · `lami_stack` · `stack_fold` · `azs` · `tab_weld` · `pkg` · `filling` · `formation_aging` · `grading` · `evaluation` (각형·원통형 단계에서 `winding` · `can_assembly` 추가)
응답 형식은 `docs/content_schema.md`(03_content 단계에서 정의)를 따른다. 최소 형태:

```json
{ "process": "rs", "level": "beginner",
  "cards": [ { "id": "rs_b_01", "type": "concept", "title": "...", "body": "...", "sources": ["src_id"] } ],
  "quizzes": [ { "id": "rs_b_q1", "question": "...", "choices": ["..."], "answer_index": 0, "explanation": "..." } ] }
```

## 내장 데이터 파일 (오프라인용, `Resources/SimData/`)

Python이 만들고 `tools/sync_unity_data`가 Unity로 복사한다. 원본은 저장소에 커밋한다 (PC에서 PyBaMM 없이 바로 쓰도록).

| 파일 | 원본 위치 | 내용 |
|---|---|---|
| `steps.json` | `sim/data/steps.json` | 공정별 입력 사양(`InputSpec`), 방향표(`TrendRow`), 경험식 계수, 형식별 체인 |
| `presets.json` | `sim/data/presets.json` | 형식별 프리셋 (`SimulateRequest` 형식) |
| `process_map.json` | `sim/data/process_map.json` | 화면에 보여주는 22공정: 구간, 이름, 계산 공정, 조건 이름, 설명 네 줄(무엇·왜·변화·잘못되면) |
| `perf_table_v1.meta.json` | `sim/data/tables/` | 축 이름·단위·격자값, C-rate 목록, 곡선 점 수, PyBaMM 버전, 생성일, 검증 오차 |
| `perf_table_v1.bytes` | `sim/data/tables/perf_table_v1.bin` | little-endian float32 배열. 순서: [축1]…[축6][C-rate][41]: 0번 = 이용률(방전 용량/공칭 용량), 1~40번 = 용량 균등 전압 V |
| `perf_table_lfp_v1.*` | `sim/data/tables/` | LFP 계산표. 형식은 같고 입자 반경 축만 0.025~0.15 µm |
| `golden_vectors.json` | `sim/data/golden/` | 조건 세트와 Python 출력 (C# 테스트 전용, 빌드에서 제외) |
| `content/*.json` | `content/` | 학습 카드·퀴즈·용어집·출처 |
| `manifest.json` | 동기화 때 생성 | 파일별 SHA-256 (IT-10) |

`perf_table_v1.meta.json` 주요 필드 (실제 파일이 기준):

```json
{ "version": "perf_table_v1", "basis": "단위 전극 면적 1 m2 전극쌍 1개, 기준 ICE. 공칭 용량 = sim.core.electrochem.cyclable_ah_m2",
  "cathode_material": "nmc811",
  "axis1": "transport_index = κ·(L/100µm)²·(1−ε)·share^1.6/ε^1.5 (κ = 부피당 용량 비, NMC811 = 1)",
  "axes": [ { "name": "transport_index", "values": [0.09, 0.4, 0.8, "…(20개)", 11.0, 14.0] },
            { "name": "pos_porosity", "values": [0.18, 0.25, 0.33, 0.42, 0.50] },
            { "name": "pos_active_share", "values": [0.70, 0.84, 0.98] },
            { "name": "np_ratio", "values": [0.95, 1.10, 1.25, 1.40] },
            { "name": "neg_porosity", "values": [0.20, 0.30, 0.50] },
            { "name": "pos_radius_um", "values": [1.5, 3.0, 5.0, 7.5, 10.0] } ],
  "c_rates": [0.2, 1.0, 2.0], "points": 40,
  "fixed": { "neg_active_share": 0.921, "neg_radius_um": 5.86 },
  "model": "DFN", "parameter_set": "Chen2020", "pybamm_version": "26.12.0.0",
  "validation": { "passed": false, "recommended_region": { "...": "..." }, "full_box": { "...": "..." } },
  "sources": ["pybamm_chen2020", "pybamm_sulzer2021"] }
```

앱은 설계값에서 축 1을 `transport_index(양극 두께, 양극 공극률, 양극 활물질 부피비, 양극재)`로 계산해 넣는다 (`sim/perf/table.py`의 `table_point`와 같은 식).

셀 용량 = 이용률 × 공칭 용량(Ah/m²) × 시트 면적 × (2 × 양극 시트 수) × ICE 보정. 공칭 용량 식은 `docs/models.md` 4절.
