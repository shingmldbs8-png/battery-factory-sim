"""엔진 진입점: simulate / preview / compare. FastAPI와 골든 벡터 생성기가 함께 쓴다."""
from __future__ import annotations

import itertools
import time
from typing import Any

from sim.core.chain import ProcessChain, SimError, flatten_state
from sim.core.constants import CATHODES, DEFAULT_CATHODE
from sim.core.labels import metric_label
from sim.core.state import CellDesign
from sim.core.types import Metric
from sim.perf.performance import evaluate, flatten_perf

_run_counter = itertools.count(1)

DESIGN_UNITS = {
    "pos_thickness_um": ("µm", "medium"), "pos_porosity": ("", "medium"), "pos_active_share": ("", "medium"),
    "pos_radius_um": ("µm", "medium"), "neg_thickness_um": ("µm", "medium"), "neg_porosity": ("", "medium"),
    "neg_active_share": ("", "medium"), "neg_radius_um": ("µm", "medium"), "np_ratio": ("", "medium"),
    "n_layers": ("장", "medium"), "cell_mass_g": ("g", "medium"), "cell_volume_cm3": ("cm³", "medium"),
    "cell_thickness_mm": ("mm", "medium"), "electrolyte_g": ("g", "medium"),
}
S_DESIGN = ["korthauer2018", "lain2019"]


def design_metrics(d: CellDesign) -> dict[str, Metric]:
    out = {}
    for key, (unit, conf) in DESIGN_UNITS.items():
        out[key] = Metric(round(float(getattr(d, key)), 4), unit, conf, S_DESIGN)
    return out


def run_full(request: dict, mode: str = "table") -> dict:
    """요청 → 내부 결과 묶음 (state, design, perf, flat)."""
    chain = ProcessChain(request.get("cell_type", "pouch"), request.get("stacking_method"),
                         request.get("cathode_material") or DEFAULT_CATHODE)
    state = chain.run(request.get("conditions"))
    design = chain.to_design(state)
    ev = evaluate(design, state, mode, request.get("voltage_window"))
    for step in chain.steps:
        if step.after_performance:
            step.finish(state, design, ev["performance"]["capacity_ah"])
    flat = flatten_state(state)
    flat.update(flatten_perf(ev["performance"]))
    flat.update({f"design.{k}": m.value for k, m in design_metrics(design).items()})
    return {"chain": chain, "state": state, "design": design, "eval": ev, "flat": flat}


def simulate(request: dict, mode: str = "table") -> dict:
    t0 = time.perf_counter()
    return to_response(run_full(request, mode), mode, t0)


def to_response(r: dict, mode: str, t0: float) -> dict:
    """내부 결과 묶음 → docs/api.md SimulateResponse."""
    state, chain = r["state"], r["chain"]
    steps = []
    for step in chain.steps:
        steps.append({"step_id": step.id, "name": step.name,
                      "outputs": {k: m.to_dict() for k, m in state.outputs[step.id].items()},
                      "risks": [x.to_dict() for x in state.step_risks.get(step.id, [])]})
    perf = r["eval"]["performance"]
    perf_out = {k: (v.to_dict() if isinstance(v, Metric) else v) for k, v in perf.items()}
    perf_out["rate_table"] = [{"c_rate": row["c_rate"], "capacity_ah": row["capacity_ah"].to_dict()}
                              for row in perf["rate_table"]]
    return {
        "run_id": f"r_{time.strftime('%Y%m%d')}_{next(_run_counter):04d}",
        "elapsed_ms": round((time.perf_counter() - t0) * 1000.0, 2),
        "cached": r["eval"]["cached"],
        "mode": mode,
        "steps": steps,
        "design": {k: m.to_dict() for k, m in design_metrics(r["design"]).items()},
        "performance": perf_out,
        "risks": [x.to_dict() for x in state.merged_risks()],
        "warnings": state.warnings + r["eval"]["warnings"],
    }


def metric_confidences(r: dict) -> dict[str, str]:
    conf = {}
    for sid, outs in r["state"].outputs.items():
        for name, m in outs.items():
            conf[f"{sid}.{name}"] = m.confidence
    for k, v in r["eval"]["performance"].items():
        if isinstance(v, Metric):
            conf[f"perf.{k}"] = v.confidence
    for k in DESIGN_UNITS:
        conf[f"design.{k}"] = "medium"
    return conf


FLAT_EPS_REL = 0.002  # 0.2% 미만 변화는 → (변화 없음)
RISK_EPS = 0.002


def direction_of(base: float, new: float, key: str) -> tuple[str, float]:
    delta = new - base
    if key.startswith("risk."):
        mag = abs(delta)
        return ("flat" if mag < RISK_EPS else ("up" if delta > 0 else "down")), mag
    denom = max(abs(base), 1e-9)
    rel = abs(delta) / denom
    return ("flat" if rel < FLAT_EPS_REL else ("up" if delta > 0 else "down")), rel


def with_material(request: dict, cathode: str) -> dict:
    """양극재를 바꾼 요청. 재료마다 범위가 다른 입력만 지워 새 재료의 기본값을 쓰고 나머지는 유지한다."""
    if cathode not in CATHODES:
        raise SimError("unknown_input", f"양극재 '{cathode}'을(를) 모릅니다", "cathode_material", list(CATHODES))
    old = request.get("cathode_material") or DEFAULT_CATHODE
    conds = {k: dict(v or {}) for k, v in (request.get("conditions") or {}).items()}
    if cathode != old:
        for mat in (old, cathode):
            for step_id, names in CATHODES[mat]["input_overrides"].items():
                for name in names:
                    conds.get(step_id, {}).pop(name, None)
    return {**request, "cathode_material": cathode, "conditions": {k: v for k, v in conds.items() if v}}


def preset_request(preset: dict, cathode: str = DEFAULT_CATHODE) -> dict:
    """추천 세트를 양극재에 맞춘 요청. 재료마다 다른 입력은 세트의 material_conditions 값(없으면 기본값)을 쓴다."""
    req = with_material(preset["request"], cathode)
    for step_id, values in (preset.get("material_conditions") or {}).get(cathode, {}).items():
        req["conditions"].setdefault(step_id, {}).update(values)
    return req


def preview(base: dict, change: dict, top: int = 12) -> dict:
    """조건 하나를 바꿨을 때 영향받는 지표의 방향과 크기 순위 (계산표 보간, PyBaMM 호출 없음)."""
    t0 = time.perf_counter()
    step_id, name, value = change["step"], change["input"], change["value"]
    material_change = step_id == "cell" and name == "cathode_material"
    if material_change:
        changed = with_material(base, value)
    else:
        changed = {**base, "conditions": {k: dict(v or {}) for k, v in (base.get("conditions") or {}).items()}}
        changed["conditions"].setdefault(step_id, {})[name] = value
    a = run_full(base, "table")
    b = run_full(changed, "table")
    conf = metric_confidences(b)
    reasons = {t["metric"]: t["reason"] for t in CATHODES[value]["switch_trends"]} if material_change else {}
    for step in b["chain"].steps:
        if step.id == step_id:
            for t in step.trends():
                if t.input == name:
                    reasons[t.metric] = t.reason
    effects = []
    for key, v0 in a["flat"].items():
        if key.startswith("grading."):
            continue  # 용량·저항·리스크를 다시 정리한 값이라 중복
        v1 = b["flat"].get(key, v0)
        d, mag = direction_of(v0, v1, key)
        if d == "flat":
            continue
        effects.append({"metric": key, "label": metric_label(key), "direction": d, "magnitude": mag,
                        "base": round(v0, 6), "value": round(v1, 6),
                        "reason": reasons.get(key, "앞 공정 변화가 이어져 생긴 연쇄 영향"),
                        "confidence": conf.get(key, "trend")})
    # 방향표에 있는 지표를 먼저, 그다음 변화 크기 순
    effects.sort(key=lambda e: (e["metric"] not in reasons, -e["magnitude"]))
    effects = effects[:top]
    max_mag = max((e["magnitude"] for e in effects), default=1.0) or 1.0
    for i, e in enumerate(effects, 1):
        e["rank"] = i
        e["magnitude"] = round(min(1.0, e["magnitude"] / max_mag), 4)
    return {"elapsed_ms": round((time.perf_counter() - t0) * 1000.0, 2), "effects": effects}


COMPARE_KEYS = ["perf.capacity_ah", "perf.energy_wh", "perf.mean_voltage_v", "perf.wh_per_kg", "perf.wh_per_l", "perf.ice_pct",
                "perf.retention_2c_pct", "perf.dcir_mohm", "perf.cycle_life_80", "design.cell_mass_g",
                "design.cell_volume_cm3", "design.cell_thickness_mm", "design.np_ratio", "design.pos_porosity",
                "design.neg_porosity"]


def compare(a_req: dict, b_req: dict, labels: list[str] | None = None, mode: str = "table") -> dict:
    t0 = time.perf_counter()
    ra, rb = run_full(a_req, mode), run_full(b_req, mode)
    a, b = to_response(ra, mode, t0), to_response(rb, mode, t0)
    conf = metric_confidences(rb)
    keys = COMPARE_KEYS + sorted({k for k in ra["flat"] if k.startswith("risk.")} |
                                 {k for k in rb["flat"] if k.startswith("risk.")})
    units = {f"perf.{k}": v["unit"] for k, v in a["performance"].items() if isinstance(v, dict) and "unit" in v}
    units.update({f"design.{k}": v["unit"] for k, v in a["design"].items()})
    diff = []
    for key in keys:
        va, vb = ra["flat"].get(key, 0.0), rb["flat"].get(key, 0.0)
        d, _ = direction_of(va, vb, key)
        diff.append({"metric": key, "label": metric_label(key), "unit": units.get(key, ""),
                     "a": round(va, 6), "b": round(vb, 6), "delta": round(vb - va, 6),
                     "delta_pct": round((vb - va) / abs(va) * 100.0, 3) if abs(va) > 1e-12 else None,
                     "direction": d, "confidence": conf.get(key, "trend")})
    changed_inputs = []
    ma, mb = ra["state"].cathode_material, rb["state"].cathode_material
    if ma != mb:
        changed_inputs.append({"step": "cell", "input": "cathode_material", "a": ma, "b": mb})
    pa, pb = ra["state"].params, rb["state"].params
    for sid in sorted(set(pa) | set(pb)):
        for name in sorted(set(pa.get(sid, {})) | set(pb.get(sid, {}))):
            x, y = pa.get(sid, {}).get(name), pb.get(sid, {}).get(name)
            if x != y:
                changed_inputs.append({"step": sid, "input": name, "a": x, "b": y})
    return {"labels": labels or ["A", "B"], "a": a, "b": b, "diff": diff, "changed_inputs": changed_inputs}


def steps_info(level: str = "advanced", cell_type: str = "pouch",
               cathode: str = DEFAULT_CATHODE) -> list[dict[str, Any]]:
    from sim.process.registry import all_steps
    out = []
    for s in all_steps(cell_type, cathode):
        spec = s.to_spec()
        spec["inputs"] = [i for i in spec["inputs"] if level in i["levels"]]
        spec["explain"] = s.explain(level)
        out.append(spec)
    return out
