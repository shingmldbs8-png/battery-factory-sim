"""전극 조성·두께 → 단위 면적 용량, PyBaMM 파라미터 매핑.

매핑 근거는 docs/models.md 참고. 핵심은 Chen2020 셀과 같은 방식(화학량론 창)으로 용량을 정의해
공정 모델의 추정 용량과 PyBaMM 계산 용량이 같은 기준을 쓰게 하는 것이다.
"""
from __future__ import annotations

import math

from .constants import CATHODES, CHEN, DEFAULT_CATHODE, F, MATERIALS
from .mathutil import clamp


def active_share(polarity: str, active_pct: float, conductive_pct: float, binder_pct: float,
                 cathode: str = DEFAULT_CATHODE) -> tuple[float, float]:
    """질량 조성 → (고체 부피 중 활물질 부피 비율, 고체 평균 밀도 g/cm3). cathode는 양극일 때만 쓰인다."""
    m = MATERIALS[polarity]
    density = CATHODES[cathode]["active_density"] if polarity == "cathode" else m["active_density"]
    v_act = active_pct / density
    v_con = conductive_pct / m["conductive_density"]
    v_bin = binder_pct / m["binder_density"]
    v_tot = v_act + v_con + v_bin
    share = v_act / v_tot
    rho_solid = (active_pct + conductive_pct + binder_pct) / v_tot
    return share, rho_solid


def q_pos_window_ah_m2(thickness_um: float, eps_act: float, cathode: str) -> float:
    """양극 사용 창(x100→x0) 용량 [Ah/m2]."""
    m = CATHODES[cathode]
    return F * m["cmax_p"] * eps_act * thickness_um * 1e-6 * (m["x0"] - m["x100"]) / 3600.0


def q_neg_total_ah_m2(thickness_um: float, eps_act: float) -> float:
    """음극 전체(0→1) 용량 [Ah/m2]."""
    return F * CHEN["cmax_n"] * eps_act * thickness_um * 1e-6 / 3600.0


def li_inventory_factor() -> float:
    """Chen2020 셀의 (음극으로 옮겨지는 리튬) / (양극 사용 창) 비율. 기준 ICE에 해당.

    LFP도 같은 값을 쓴다: 음극이 같으니 SEI로 잃는 리튬 비율도 같다는 가정 (확인 필요).
    """
    qpw = q_pos_window_ah_m2(CHEN["pos_thickness_m"] * 1e6, CHEN["pos_eps_act"], "nmc811")
    qn = q_neg_total_ah_m2(CHEN["neg_thickness_m"] * 1e6, CHEN["neg_eps_act"])
    return (CHEN["y100"] - CHEN["y0"]) * qn / qpw


Y100_MAX = 0.98  # 음극이 받을 수 있는 최대 화학량론 (넘치면 리튬 석출 리스크)


def neg_y100(np_ratio: float) -> tuple[float, bool]:
    """만충 음극 화학량론. N/P가 작으면 상한에 걸리고 True(석출 위험)를 돌려준다."""
    y = CHEN["y0"] + li_inventory_factor() / np_ratio
    return (Y100_MAX, True) if y > Y100_MAX else (y, False)


def cyclable_ah_m2(pos_thickness_um: float, pos_eps_act: float, np_ratio: float, cathode: str) -> float:
    """단위 면적 가역 용량 추정 [Ah/m2] (저율, 기준 ICE)."""
    qpw = q_pos_window_ah_m2(pos_thickness_um, pos_eps_act, cathode)
    qn = qpw * np_ratio
    y100, _ = neg_y100(np_ratio)
    return min(li_inventory_factor() * qpw, (y100 - CHEN["y0"]) * qn)


def neg_thickness_for_np(np_ratio: float, pos_thickness_um: float, pos_eps_act: float, neg_eps_act: float,
                         cathode: str) -> float:
    qpw = q_pos_window_ah_m2(pos_thickness_um, pos_eps_act, cathode)
    per_um = q_neg_total_ah_m2(1.0, neg_eps_act)
    return np_ratio * qpw / per_um


# 수송 지표: 고율 방전에서 전해액 고갈로 용량이 급감하는 위치가 이 값 하나로 거의 정렬된다.
# 전류 밀도 ∝ C·L·(1−ε)·share, 한계 전류 ∝ ε^1.5/L (Bruggeman) → 비율 ∝ L²(1−ε)share/ε^1.5.
# share 지수 1.6은 DFN 직접 계산(2C 급감 위치)에 맞춘 값 (docs/models.md 5.2).
TRANSPORT_SHARE_EXP = 1.6


def capacity_ratio(cathode: str) -> float:
    """활물질 부피당 사용 용량 / NMC811 값 (κ). 같은 두께라도 용량이 작으면 전류 밀도가 작다."""
    m, r = CATHODES[cathode], CATHODES["nmc811"]
    return m["cmax_p"] * (m["x0"] - m["x100"]) / (r["cmax_p"] * (r["x0"] - r["x100"]))


def transport_index(pos_thickness_um: float, pos_porosity: float, pos_active_share: float, cathode: str) -> float:
    return capacity_ratio(cathode) * ((pos_thickness_um / 100.0) ** 2 * (1.0 - pos_porosity) * pos_active_share ** TRANSPORT_SHARE_EXP
            / pos_porosity ** 1.5)


def thickness_from_index(index: float, pos_porosity: float, pos_active_share: float, cathode: str) -> float:
    return 100.0 * math.sqrt(index / capacity_ratio(cathode) * pos_porosity ** 1.5
                             / ((1.0 - pos_porosity) * pos_active_share ** TRANSPORT_SHARE_EXP))


def pybamm_overrides(pos_thickness_um: float, pos_porosity: float, pos_active_share: float, pos_radius_um: float,
                     neg_thickness_um: float, neg_porosity: float, neg_active_share: float, neg_radius_um: float,
                     cathode: str) -> tuple[dict, float]:
    """단위 면적(1 m2) 전극쌍 하나에 대한 PyBaMM 파라미터 덮어쓰기 값과 공칭 용량[Ah]."""
    pos_eps = clamp(pos_porosity, 0.15, 0.6)
    neg_eps = clamp(neg_porosity, 0.15, 0.6)
    pos_act = (1 - pos_eps) * pos_active_share
    neg_act = (1 - neg_eps) * neg_active_share
    qpw = q_pos_window_ah_m2(pos_thickness_um, pos_act, cathode)
    qn = q_neg_total_ah_m2(neg_thickness_um, neg_act)
    np_ratio = qn / qpw
    y100, _ = neg_y100(np_ratio)
    q_nom = cyclable_ah_m2(pos_thickness_um, pos_act, np_ratio, cathode)
    ov = {
        "Positive electrode thickness [m]": pos_thickness_um * 1e-6,
        "Negative electrode thickness [m]": neg_thickness_um * 1e-6,
        "Positive electrode porosity": pos_eps,
        "Negative electrode porosity": neg_eps,
        "Positive electrode active material volume fraction": pos_act,
        "Negative electrode active material volume fraction": neg_act,
        "Positive particle radius [m]": pos_radius_um * 1e-6,
        "Negative particle radius [m]": neg_radius_um * 1e-6,
        "Electrode height [m]": 1.0,
        "Electrode width [m]": 1.0,
        "Number of electrodes connected in parallel to make a cell": 1.0,
        "Nominal cell capacity [A.h]": q_nom,
        "Initial concentration in positive electrode [mol.m-3]": CATHODES[cathode]["x100"] * CATHODES[cathode]["cmax_p"],
        "Initial concentration in negative electrode [mol.m-3]": y100 * CHEN["cmax_n"],
    }
    return ov, q_nom
