"""SpecSolver: 셀 스펙(전압·에너지) → 셀 설계 (docs/design/21_cell_spec.md).

사용자는 전압 범위, 에너지밀도, 셀 에너지(원통형은 규격)만 정한다. 전극 두께·공극률·층 수는 여기서 찾는다.
- 성향 s: −1 = 고출력형 세트, 0 = 기본값, 1 = 고에너지형 세트 (presets.json). 그 사이를 직선으로 잇고 밖으로는 나가지 않는다
- 에너지밀도는 s에 대해 늘 커지므로 반씩 좁혀 찾고, 파우치의 셀 에너지는 층 수로 맞춘다
- 세트에 없는 공정 조건(속도, 온도, 정렬 등)은 모두 기본값
"""
from __future__ import annotations

import functools
import json
from pathlib import Path

from sim.core.chain import SimError, mass_breakdown, volume_breakdown
from sim.core.constants import CATHODES, DEFAULT_CATHODE, SPEC
from sim.engine import preset_request, run_full, to_response
from sim.process.registry import CHAINS, build_steps

PRESETS_PATH = Path(__file__).resolve().parent / "data" / "presets.json"
BISECT_STEPS = 24
MAX_LAYER_ROUNDS = 6
SKIP_INPUTS = ("n_layers", "can_size")  # 성향이 아니라 셀 에너지·규격으로 정한다


@functools.lru_cache(maxsize=1)
def _presets() -> dict[str, dict]:
    return {p["id"]: p for p in json.loads(PRESETS_PATH.read_text(encoding="utf-8"))["presets"]}


@functools.lru_cache(maxsize=32)
def style_rows(cell_type: str, method: str, cathode: str) -> tuple:
    """성향에 따라 바뀌는 설계값: (공정, 입력, 고출력형, 기본, 고에너지형)."""
    prefix = "cyl_" if cell_type == "cylindrical" else ""
    power = preset_request(_presets()[prefix + "high_power"], cathode)["conditions"]
    energy = preset_request(_presets()[prefix + "high_energy"], cathode)["conditions"]
    rows = []
    for step in build_steps(cell_type, method, cathode):
        for spec in step.input_specs():
            if spec.name in SKIP_INPUTS:
                continue
            a, b = power.get(step.id, {}).get(spec.name), energy.get(step.id, {}).get(spec.name)
            if a is None and b is None:
                continue
            rows.append((step.id, spec.name, float(spec.default if a is None else a), float(spec.default),
                         float(spec.default if b is None else b)))
    return tuple(rows)


def _lerp(power: float, base: float, energy: float, s: float) -> float:
    return base + (base - power) * s if s < 0 else base + (energy - base) * s


def _resolve_spec(spec: dict) -> dict:
    cell_type = spec.get("cell_type") or "pouch"
    if cell_type not in CHAINS:
        raise SimError("not_implemented", f"'{cell_type}' 형식은 아직 준비 중입니다", "cell_type", list(CHAINS))
    method = spec.get("stacking_method") or next(iter(CHAINS[cell_type]))
    if method not in CHAINS[cell_type]:
        raise SimError("unknown_step", f"적층 방식 '{method}'을(를) 모릅니다", "stacking_method", list(CHAINS[cell_type]))
    cathode = spec.get("cathode_material") or DEFAULT_CATHODE
    if cathode not in CATHODES:
        raise SimError("unknown_input", f"양극재 '{cathode}'을(를) 모릅니다", "cathode_material", list(CATHODES))
    lim = SPEC["voltage"][cathode]
    up, lo = spec.get("upper_v"), spec.get("lower_v")
    return {"cell_type": cell_type, "level": spec.get("level") or "beginner", "stacking_method": method,
            "cathode_material": cathode, "can_size": spec.get("can_size") if cell_type == "cylindrical" else None,
            "upper_v": lim["upper_max"] if up is None else float(up),
            "lower_v": lim["lower_min"] if lo is None else float(lo),
            "target_wh_l": spec.get("target_wh_l"), "target_wh": spec.get("target_wh")}


def build_request(sp: dict, style: float, layers: int) -> dict:
    """성향과 층 수 → 공정 조건이 채워진 SimulateRequest."""
    conds: dict[str, dict] = {}
    for step_id, name, a, b, c in style_rows(sp["cell_type"], sp["stacking_method"], sp["cathode_material"]):
        conds.setdefault(step_id, {})[name] = round(_lerp(a, b, c, style), 6)
    if sp["cell_type"] == "pouch":
        conds.setdefault(sp["stacking_method"], {})["n_layers"] = layers
    elif sp["can_size"]:
        conds.setdefault(sp["stacking_method"], {})["can_size"] = sp["can_size"]
    return {"cell_type": sp["cell_type"], "level": sp["level"], "stacking_method": sp["stacking_method"],
            "cathode_material": sp["cathode_material"], "conditions": conds,
            "voltage_window": {"upper_v": sp["upper_v"], "lower_v": sp["lower_v"]}}


def solve(spec: dict) -> dict:
    """반환: request, result(run_full), 성향, 층 수, 닿을 수 있는 범위, 막힌 이유(limits)."""
    sp = _resolve_spec(spec)
    pouch = sp["cell_type"] == "pouch"

    def run(style: float, layers: int) -> tuple[float, float]:
        f = run_full(build_request(sp, style, layers))["flat"]
        return f["perf.wh_per_l"], f["perf.energy_wh"]

    def find_style(layers: int) -> float:
        target = sp["target_wh_l"]
        if target is None:
            return 0.0
        if run(-1.0, layers)[0] >= target:
            return -1.0
        if run(1.0, layers)[0] <= target:
            return 1.0
        lo, hi = -1.0, 1.0
        for _ in range(BISECT_STEPS):
            mid = (lo + hi) / 2.0
            if run(mid, layers)[0] < target:
                lo = mid
            else:
                hi = mid
        return (lo + hi) / 2.0

    n_min, n_max = SPEC["layers_min"], SPEC["layers_max"]
    layers = SPEC["layers_default"]
    style = find_style(layers)
    if pouch and sp["target_wh"] is not None:
        for _ in range(MAX_LAYER_ROUNDS):
            per_layer = run(style, layers)[1] / layers
            want = max(n_min, min(n_max, round(sp["target_wh"] / per_layer)))
            if want == layers:
                break
            layers = want
            style = find_style(layers)

    request = build_request(sp, style, layers)
    result = run_full(request)
    wh_l, wh = result["flat"]["perf.wh_per_l"], result["flat"]["perf.energy_wh"]
    d_lo, d_hi = run(-1.0, layers), run(1.0, layers)
    ranges = {"wh_l": [d_lo[0], d_hi[0]],
              "wh": [wh / layers * n_min, wh / layers * n_max] if pouch else [d_lo[1], d_hi[1]]}
    limits = []
    if sp["target_wh_l"] is not None:
        if sp["target_wh_l"] > d_hi[0] * 1.005:
            limits.append("density_max")
        elif sp["target_wh_l"] < d_lo[0] * 0.995:
            limits.append("density_min")
    if pouch and sp["target_wh"] is not None:
        half = 0.5 * wh / layers
        if sp["target_wh"] > wh + half and layers == n_max:
            limits.append("energy_max")
        elif sp["target_wh"] < wh - half and layers == n_min:
            limits.append("energy_min")
    return {"spec": sp, "request": request, "result": result, "style": style, "layers": layers if pouch else None,
            "ranges": ranges, "limits": limits}


def design(spec: dict) -> dict:
    """docs/api.md DesignResponse."""
    import time
    t0 = time.perf_counter()
    r = solve(spec)
    return {"spec": r["spec"], "request": r["request"], "style": round(r["style"], 6), "layers": r["layers"],
            "ranges": r["ranges"], "limits": r["limits"],
            "breakdown": {"mass_g": mass_breakdown(r["result"]["state"]), "volume_cm3": volume_breakdown(r["result"]["state"])},
            "response": to_response(r["result"], "table", t0)}
