"""PerformanceModel: CellDesign → 용량·에너지·에너지밀도·C-rate·DCIR·수명 경향.

mode="table": 사전 계산표 보간 (앱과 같은 방식, 기본값)
mode="direct": PyBaMM SPMe 직접 계산 (결과 캐시)
"""
from __future__ import annotations

import math
from collections import OrderedDict

import numpy as np

from sim.core.constants import CATHODES
from sim.core.electrochem import cyclable_ah_m2, pybamm_overrides
from sim.core.state import CellDesign, CellState
from sim.core.types import Metric
from .pybamm_model import C_RATES, N_POINTS, solve_curve
from .table import get_table
from .voltage_window import cut_curve, lower_cut, resolve, upper_cut

S_DESIGN = ["lain2019", "korthauer2018"]
S_SEI = ["an2016"]

_direct_cache: OrderedDict = OrderedDict()
CACHE_SIZE = 256


def _design_key(d: CellDesign) -> tuple:
    return (d.cathode_material,) + tuple(round(x, 4) for x in (d.pos_thickness_um, d.pos_porosity, d.pos_active_share, d.pos_radius_um,
                                        d.neg_thickness_um, d.neg_porosity, d.neg_active_share, d.neg_radius_um))


def unit_curves(design: CellDesign, mode: str) -> tuple[np.ndarray, bool, bool]:
    """반환: (배열[C-rate, 1+점수]: 0번 이용률·나머지 전압, 계산표 범위 밖 여부, 캐시 사용 여부)."""
    if mode == "direct":
        key = _design_key(design)
        if key in _direct_cache:
            _direct_cache.move_to_end(key)
            return _direct_cache[key], False, True
        ov, q_nom = pybamm_overrides(design.pos_thickness_um, design.pos_porosity, design.pos_active_share,
                                     design.pos_radius_um, design.neg_thickness_um, design.neg_porosity,
                                     design.neg_active_share, design.neg_radius_um, design.cathode_material)
        out = np.zeros((len(C_RATES), N_POINTS + 1))
        for k, c in enumerate(C_RATES):
            q, v = solve_curve(ov, q_nom, c, design.cathode_material)
            out[k, 0], out[k, 1:] = q / q_nom, v
        _direct_cache[key] = out
        if len(_direct_cache) > CACHE_SIZE:
            _direct_cache.popitem(last=False)
        return out, False, False
    table = get_table(design.cathode_material)
    if table is None:
        raise RuntimeError(f"{design.cathode_material} 계산표가 없습니다. "
                           f"python -m sim.tools.build_tables --material {design.cathode_material} 를 먼저 실행하세요")
    out, clamped = table.interpolate(design.table_point())
    return out, clamped, False


def table_validated(cathode: str) -> bool:
    t = get_table(cathode)
    return bool(t and t.meta.get("validation", {}).get("passed"))


def life_k(state: CellState, plating: float) -> float:
    """√사이클 용량 감소 계수 (SEI 성장 √t 경향 기반 경험식)."""
    act = state.activation
    sei = act.get("sei_quality", 1.0)
    fill = act.get("fill_ratio", 1.1)
    moisture = act.get("moisture_ppm", 100.0)
    wet = act.get("wetting_final", 1.0)
    return (0.35 * CATHODES[state.cathode_material]["life_k_factor"] / sei * (1 + 1.5 * max(0.0, 1.1 - fill)) * (1 + max(0.0, moisture - 100.0) / 500.0)
            * (1 + 1.5 * plating) * (1 + 0.5 * max(0.0, 0.97 - wet)))


# 도전재 망 보정 (경험식, trend). Chen2020 DFN은 전극 전자 전도도가 고정값이라
# 도전재 양·분산 차이가 고율 용량에 거의 안 나타난다. 기준(도전재 3%, 분산 0.865)에서 1.
COND_REF_PCT = 3.0
DISPERSION_REF = 0.8647
NET_GAIN = {1.0: 0.015, 2.0: 0.03}  # C-rate별 ln(망 지수) 계수


def conductive_network(state: CellState) -> float:
    """양극 도전재 망 지수 = √(도전재/기준) × (분산도/기준)."""
    e = state.electrodes.get("cathode", {})
    cond = max(float(e.get("conductive_pct", COND_REF_PCT)), 0.05)
    disp = max(float(e.get("dispersion", DISPERSION_REF)), 0.05)
    return math.sqrt(cond / COND_REF_PCT) * (disp / DISPERSION_REF)


def network_factor(net: float, c_rate: float) -> float:
    """고율 이용률 배율. 0.2C는 1 (보정 없음)."""
    return min(max(1.0 + NET_GAIN.get(c_rate, 0.0) * math.log(net), 0.85), 1.02)


WINDOW_NOTE = "전압 범위를 좁혀 방전 곡선의 일부만 사용"


def evaluate(design: CellDesign, state: CellState, mode: str = "table", voltage_window: dict | None = None) -> dict:
    arr, clamped, cached = unit_curves(design, mode)
    arr = arr.copy()
    net = conductive_network(state)
    for k, c in enumerate(C_RATES):
        if k > 0:
            arr[k, 0] = min(arr[k, 0] * network_factor(net, c), arr[0, 0])
    scale_area = design.area_m2 * design.pairs
    scale = scale_area * design.ice_scale
    q_nom_m2 = cyclable_ah_m2(design.pos_thickness_um, design.pos_eps_act, design.np_ratio, design.cathode_material)
    mat = CATHODES[design.cathode_material]
    s_perf, s_life = mat["perf_sources"], mat["life_sources"]

    in_rec = not state.warnings  # 추천 범위 밖 조건이 하나라도 있으면 검증 영역 밖으로 본다
    if mode == "direct" or (table_validated(design.cathode_material) and not clamped and in_rec):
        conf, conf_note = "high", ""
    else:
        conf, conf_note = "medium", "추천 범위 밖 조건·계산표 범위 밖·검증 미달 중 하나 → 신뢰도 낮춤"
    if conf == "high" and mat["confidence_cap"] != "high":
        conf, conf_note = mat["confidence_cap"], mat["perf_note"]

    window = resolve(voltage_window, design.cathode_material)
    skip = upper_cut(window[0], design.np_ratio, design.cathode_material) if window else 0.0
    conf_high_rate = conf  # 1C·2C 결과의 신뢰도
    if window:  # 잘라 낸 곡선은 직접 계산과 비교하지 않았으므로 한 단계 낮춘다
        conf, conf_note, conf_high_rate = "medium", WINDOW_NOTE, "trend"
    window_out = None

    curves, rate_table, caps, energies = [], [], [], []
    for k, c in enumerate(C_RATES):
        cap = float(arr[k, 0]) * q_nom_m2 * scale
        v = arr[k, 1:]
        x = np.linspace(0.0, cap, N_POINTS)
        energy = float(np.trapezoid(v, x)) if cap > 0 else 0.0
        c_conf = conf if k == 0 else conf_high_rate
        if window:
            util = float(arr[k, 0])
            start = min(1.0, skip / util) if util > 0 else 1.0
            end = max(start, lower_cut(v, window[1]))
            if k == 0:
                window_out = {"upper_v": window[0], "lower_v": window[1], "start_ah": round(start * cap, 4),
                              "end_ah": round(end * cap, 4),
                              "full_curve": {"c_rate": c, "x_label": "용량 (Ah)", "y_label": "전압 (V)",
                                             "x": [round(float(a), 4) for a in x], "y": [round(float(b), 4) for b in v],
                                             "confidence": conf, "sources": s_perf}}
            v, mean_v = cut_curve(v, start, end)
            cap *= end - start
            x = np.linspace(0.0, cap, N_POINTS)
            energy = mean_v * cap
        caps.append(cap)
        energies.append(energy)
        curves.append({"c_rate": c, "x_label": "용량 (Ah)", "y_label": "전압 (V)",
                       "x": [round(float(a), 4) for a in x], "y": [round(float(b), 4) for b in v],
                       "confidence": c_conf, "sources": s_perf})
        rate_table.append({"c_rate": c, "capacity_ah": Metric(round(cap, 4), "Ah", c_conf, s_perf, conf_note)})

    cap02, energy02 = caps[0], energies[0]
    retention = caps[2] / cap02 * 100.0 if cap02 > 0 else 0.0
    i_unit = q_nom_m2 * scale_area  # 1C 전류 [A]
    dcir = (arr[0, 2] - arr[1, 2]) / (0.8 * i_unit) * 1000.0 if i_unit > 0 else 0.0

    weld = state.assembly.get("weld_factor", 1.0)  # 탭 용접 저항 배율 (trend)
    dcir *= weld
    foil = state.assembly.get("foil_resistance_mohm", 0.0)  # 원통형: 전류가 호일을 따라 나가는 저항
    dcir += foil

    plating = max((r.score for r in state.merged_risks() if r.id == "lithium_plating"), default=0.0)
    k = life_k(state, plating)
    cycles80 = (20.0 / k) ** 2
    ns = list(range(0, 3001, 100))
    life_y = [round(max(50.0, 100.0 - k * math.sqrt(n)), 3) for n in ns]
    ice = state.activation.get("ice", 0.88)

    warnings = ["성능 계산 조합이 계산표 범위 밖이라 가장 가까운 경계값으로 계산했습니다"] if clamped else []
    perf = {
        "capacity_ah": Metric(round(cap02, 4), "Ah", conf, s_perf, conf_note or "0.2C 방전"),
        "energy_wh": Metric(round(energy02, 3), "Wh", conf, s_perf, "0.2C 방전 곡선 적분"),
        "mean_voltage_v": Metric(round(energy02 / cap02, 4) if cap02 > 0 else 0.0, "V", conf, s_perf,
                                 "0.2C 방전 에너지 / 용량"),
        "wh_per_kg": Metric(round(energy02 / (design.cell_mass_g / 1000.0), 2), "Wh/kg", "medium",
                            s_perf + S_DESIGN, "셀 무게는 부품 구성표로 추정"),
        "wh_per_l": Metric(round(energy02 / (design.cell_volume_cm3 / 1000.0), 2), "Wh/L", "medium",
                           s_perf + S_DESIGN, "원통 외형 부피 기준" if state.cell_type == "cylindrical" else "실링부 포함 외형 부피 기준"),
        "ice_pct": Metric(round(ice * 100.0, 2), "%", "trend", S_SEI),
        "retention_2c_pct": Metric(round(retention, 3), "%", conf_high_rate, s_perf, "2C 용량 / 0.2C 용량"),
        "dcir_mohm": Metric(round(float(dcir), 4), "mΩ", "medium" if weld == 1.0 and foil == 0.0 else "trend", s_perf,
                             "0.2C·1C 초기 전압 차로 추정" + ("" if weld == 1.0 else ", 탭 용접 경향식 반영")
                             + ("" if foil == 0.0 else ", 호일 저항 더함. 방전 곡선에는 넣지 않음")),
        "cycle_life_80": Metric(round(cycles80, 0), "cycles", "trend", s_life, "SEI √t 성장 경험식"),
        "rate_table": rate_table,
        "curves": curves,
        "cycle_trend": {"x_label": "사이클", "y_label": "용량 유지율 (%)", "x": ns, "y": life_y,
                        "confidence": "trend", "sources": s_life},
        "voltage_window": window_out,
    }
    return {"performance": perf, "warnings": warnings, "cached": cached, "clamped": clamped}


PERF_KEYS = ("capacity_ah", "energy_wh", "mean_voltage_v", "wh_per_kg", "wh_per_l", "ice_pct", "retention_2c_pct", "dcir_mohm",
             "cycle_life_80")


def flatten_perf(perf: dict) -> dict[str, float]:
    return {f"perf.{k}": perf[k].value for k in PERF_KEYS}
