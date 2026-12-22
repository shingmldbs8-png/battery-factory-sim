"""주액: 전해액량(g/Ah)·함침 시간 → 전해액 질량, 기공 대비 비율, 함침도."""
import math

from sim.core.constants import CELL
from sim.core.electrochem import cyclable_ah_m2, q_neg_total_ah_m2, q_pos_window_ah_m2
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_PROC, S_TEXT


def electrode_eps_act(e: dict) -> float:
    return (1.0 - e["porosity"]) * e["active_share"]


def estimate_capacity_ah(state, ice_scale: float = 1.0) -> float:
    """공정 결과로 추정한 저율 용량 [Ah] (PyBaMM 전 단계 추정치)."""
    c, a = state.electrodes["cathode"], state.electrodes["anode"]
    qpw = q_pos_window_ah_m2(c["thickness_um"], electrode_eps_act(c), state.cathode_material)
    np_ratio = q_neg_total_ah_m2(a["thickness_um"], electrode_eps_act(a)) / qpw
    area = state.assembly["sheet_width_mm"] * state.assembly["sheet_height_mm"] * 1e-6
    pairs = 2 * state.assembly["n_layers"]
    return cyclable_ah_m2(c["thickness_um"], electrode_eps_act(c), np_ratio, state.cathode_material) * area * pairs * ice_scale


def pore_volume_cm3(state) -> float:
    c, a = state.electrodes["cathode"], state.electrodes["anode"]
    s = state.assembly
    n = s["n_layers"]
    n_a = 1 if state.cell_type == "cylindrical" else n + 1  # 원통형은 음극도 긴 띠 한 장
    area_c = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0  # cm2
    area_a = s["anode_width_mm"] * s["anode_height_mm"] / 100.0
    um_cm = 1e-4
    v = (2 * n * c["thickness_um"] * c["porosity"] * area_c
         + 2 * n_a * a["thickness_um"] * a["porosity"] * area_a
         + 2 * n_a * CELL["separator_um"] * CELL["separator_porosity"] * area_a) * um_cm
    return v


class Filling(ProcessStep):
    module = "filling"
    stage = "assembly"
    title = "주액"

    def input_specs(self):
        return self.for_material([
            InputSpec("electrolyte_g_ah", "전해액량", "g/Ah", 1.7, 0.6, 3.5, 1.3, 2.0, ALL_LEVELS,
                      description="셀 용량 1 Ah당 넣는 전해액 무게 (공개 문헌 대표 범위, 확인 필요)"),
            InputSpec("wetting_time_h", "함침 시간", "h", 24.0, 1.0, 96.0, 12.0, 48.0, MID_UP),
        ])

    def trend_rows(self):
        return [
            TrendRow("electrolyte_g_ah", "filling.fill_ratio", "up", "기공을 채우고 남는 전해액이 늘어남", S_TEXT, 0.9),
            TrendRow("electrolyte_g_ah", "filling.wetting_idx", "up", "전해액이 많을수록 기공 구석까지 빨리 스며듦", S_PROC, 0.6),
            TrendRow("electrolyte_g_ah", "perf.cycle_life_80", "up", "사이클 중 전해액 고갈이 늦어짐", S_TEXT, 0.5),
            TrendRow("electrolyte_g_ah", "perf.wh_per_kg", "down", "에너지를 내지 않는 전해액 무게가 늘어남", S_TEXT, 0.6),
            TrendRow("wetting_time_h", "filling.wetting_idx", "up", "모세관 현상으로 스며들 시간이 늘어남", S_PROC, 0.8),
        ]

    def explain_texts(self):
        return {
            "beginner": f"{'캔' if self.cell_type == 'cylindrical' else '파우치'} 안에 전해액(리튬 이온이 다니는 길)을 넣고, 전극 구석구석 스며들 때까지 기다리는 공정이에요.",
            "intermediate": "전해액이 기공 부피보다 적으면 마른 부분이 생겨 용량·수명이 줄어요. 많으면 수명엔 좋지만 무게가 늘어 Wh/kg가 떨어져요. 공극률이 낮고 전극이 두꺼울수록 함침이 오래 걸려요.",
            "advanced": "함침도 = min(1, 충전비)·(1 − exp(−t·(0.5+0.5·min(충전비,2))/τ)), τ = 8h·(두께/70µm)²·(0.3/ε)^1.5·√(면적/200cm²). 충전비 = 전해액 부피 / 전체 기공 부피.",
        }

    def compute(self, state, p):
        g_ah = float(p["electrolyte_g_ah"])
        hours = float(p["wetting_time_h"])
        q_est = estimate_capacity_ah(state)
        electrolyte_g = g_ah * q_est
        pores = pore_volume_cm3(state)
        fill = electrolyte_g / CELL["electrolyte_density"] / pores
        c, a = state.electrodes["cathode"], state.electrodes["anode"]
        thick = (c["thickness_um"] + a["thickness_um"]) / 2.0
        eps = (c["porosity"] + a["porosity"]) / 2.0
        area_cm2 = state.assembly["sheet_width_mm"] * state.assembly["sheet_height_mm"] / 100.0
        if state.cell_type == "cylindrical":
            area_cm2 = (state.assembly["sheet_height_mm"] / 10.0) ** 2  # 전해액은 위아래 끝면으로 스며든다
        tau = 8.0 * (thick / 70.0) ** 2 * (0.3 / eps) ** 1.5 * math.sqrt(area_cm2 / 200.0)
        wetting = min(1.0, fill) * (1.0 - math.exp(-hours * (0.5 + 0.5 * min(fill, 2.0)) / tau))
        state.activation.update({"electrolyte_g": electrolyte_g, "fill_ratio": fill, "wetting": wetting,
                                 "q_est_ah": q_est})
        outputs = {
            "electrolyte_g": M(electrolyte_g, "g", "medium", S_TEXT),
            "fill_ratio": M(fill, "", "medium", S_TEXT, "1 미만이면 기공을 다 채우지 못함"),
            "wetting_idx": M(wetting, "", "trend", S_PROC),
        }
        # 함침 부족 리스크는 에이징 후 최종 함침도로 판단한다 (aging_degassing)
        return outputs, []
