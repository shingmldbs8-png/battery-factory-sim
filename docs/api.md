# API 스키마 (Unity ↔ Python sim)

> 상태: 설계 승인 대기 · 버전 `0.1` · 기준 주소 `http://localhost:8000`
> Unity의 C# 모델과 Python의 Pydantic 모델은 이 문서를 그대로 따른다. 바꿀 때는 이 문서부터 고친다.

## 공통

| 항목 | 규칙 |
|---|---|
| 형식 | JSON, UTF-8, 필드 이름 snake_case |
| 난이도 | `level`: `beginner` · `intermediate` · `advanced` |
| 신뢰도 | `confidence`: `high` · `medium` · `trend` |
| 방향 | `direction`: `up` · `down` · `flat` (화면에는 ↑ ↓ →) |
| 리스크 등급 | `level`: `low`(score < 0.33) · `medium`(< 0.66) · `high` |
| 시간 초과 | Unity는 `/simulate` 10초, 나머지 3초 |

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

`code`: `out_of_range` · `unknown_step` · `unknown_input` · `simulation_failed`

## 조건 세트 `SimulateRequest`

```json
{
  "cell_type": "pouch",
  "level": "intermediate",
  "stacking_method": "lami_stack",
  "conditions": {
    "cathode.mixing":  { "solid_content_pct": 70, "active_pct": 96, "conductive_pct": 2, "binder_pct": 2, "mix_time_min": 60, "mix_speed_rpm": 1500 },
    "cathode.coating": { "target_loading_mg_cm2": 20, "coating_speed_m_min": 20, "drying_temp_c": 110 },
    "cathode.rs":      { "press_mode": "line_load", "line_load_n_mm": 1000, "target_density_g_cc": null },
    "anode.mixing":    { "...": "양극과 같은 키" },
    "anode.coating":   { "...": "양극과 같은 키" },
    "anode.rs":        { "...": "양극과 같은 키" },
    "nd":              { "notching_method": "laser", "vacuum_dry_temp_c": 120, "vacuum_dry_time_h": 12 },
    "lami_stack":      { "n_layers": 20, "align_tol_mm": 0.3, "lami_temp_c": 90, "lami_pressure_mpa": 1.0 },
    "pkg":             { "seal_temp_c": 190, "seal_time_s": 3, "pouch_size": "M" },
    "filling":         { "electrolyte_g_ah": 1.6, "wetting_time_h": 24 },
    "formation":       { "c_rate": 0.1, "cutoff_v": 4.2, "temp_c": 25 },
    "aging_degassing": { "aging_days": 7, "aging_temp_c": 25 }
  }
}
```

- `stacking_method`가 `azs`면 `lami_stack` 대신 `"azs": { "n_layers", "align_tol_mm", "heat_press_temp_c", "heat_press_pressure_mpa" }`
- 빠진 공정·키는 기본값으로 채운다. 위 숫자는 **자리 표시용 예시**이고, 실제 기본값·범위·단위는 `GET /steps`가 기준 (구현 때 `docs/models.md`에 출처와 함께 확정)
- `press_mode`: `line_load`(선압 입력) 또는 `density`(목표 밀도 입력)

## 엔드포인트

### `GET /health`

```json
{ "status": "ok", "api_version": "0.1", "pybamm_version": "확인 필요" }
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

프리셋: `balanced`(균형형), `high_energy`(고에너지형: 로딩↑·밀도↑), `high_power`(고출력형: 로딩↓·공극률↑)

### `POST /simulate`

요청: `SimulateRequest` · 응답:

```json
{
  "run_id": "r_20261214_0001",
  "elapsed_ms": 1840,
  "cached": false,
  "steps": [ { "step_id": "cathode.rs", "name": "양극 RS",
               "outputs": { "thickness_um": { "Metric": "..." }, "porosity": { "Metric": "..." } },
               "risks": [ { "Risk": "..." } ] } ],
  "design": { "pos_thickness_um": { "Metric": "..." }, "n_layers": { "Metric": "..." } },
  "performance": {
    "capacity_ah": { "Metric": "..." },
    "energy_wh": { "Metric": "..." },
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

### `POST /preview`

```json
{ "base": { "...": "SimulateRequest" },
  "change": { "step": "cathode.rs", "input": "line_load_n_mm", "value": 1500 } }
```

응답 (PyBaMM 호출 없음, 0.3초 이하):

```json
{ "elapsed_ms": 12,
  "effects": [ { "rank": 1, "metric": "porosity", "label": "공극률", "direction": "down",
                 "magnitude": 0.8, "reason": "압밀로 기공 감소", "confidence": "medium" },
               { "rank": 2, "metric": "wh_per_l", "label": "체적 에너지밀도", "direction": "up",
                 "magnitude": 0.6, "reason": "같은 용량을 더 얇은 전극에", "confidence": "medium" } ] }
```

`magnitude`: 0~1 상대 크기 (순위용, 절대값 아님)

### `POST /compare`

```json
{ "a": { "...": "SimulateRequest" }, "b": { "...": "SimulateRequest" }, "labels": ["A", "B"] }
```

응답:

```json
{ "a": { "...": "SimulateResponse" }, "b": { "...": "SimulateResponse" },
  "diff": [ { "metric": "wh_per_l", "label": "체적 에너지밀도", "unit": "Wh/L",
              "a": 650.0, "b": 690.0, "delta": 40.0, "delta_pct": 6.2,
              "direction": "up", "confidence": "medium" } ],
  "changed_inputs": [ { "step": "cathode.rs", "input": "line_load_n_mm", "a": 1000, "b": 1500 } ] }
```

### `GET /content/{process}?level=beginner`

`process`: `materials` · `mixing` · `coating` · `rs` · `nd` · `lami_stack` · `azs` · `pkg` · `filling` · `formation_aging` · `evaluation`
응답 형식은 `docs/content_schema.md`(03_content 단계에서 정의)를 따른다. 최소 형태:

```json
{ "process": "rs", "level": "beginner",
  "cards": [ { "id": "rs_b_01", "type": "concept", "title": "...", "body": "...", "sources": ["src_id"] } ],
  "quizzes": [ { "id": "rs_b_q1", "question": "...", "choices": ["..."], "answer_index": 0, "explanation": "..." } ] }
```
