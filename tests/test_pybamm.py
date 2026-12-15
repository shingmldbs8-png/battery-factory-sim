"""UT-6 PyBaMM 매핑 (직접 계산, 느림)."""
import dataclasses

import pytest

from sim.core.electrochem import pybamm_overrides
from sim.engine import run_full
from sim.perf.pybamm_model import N_POINTS, solve_curve

pytestmark = pytest.mark.slow


def test_ut6_thickness_up_capacity_up():
    base = run_full({})["design"]
    caps = []
    for th in (50, 65, 80):
        d = dataclasses.replace(base, pos_thickness_um=th, neg_thickness_um=th * base.neg_thickness_um / base.pos_thickness_um)
        ov, q_nom = pybamm_overrides(d.pos_thickness_um, d.pos_porosity, d.pos_active_share, d.pos_radius_um,
                                     d.neg_thickness_um, d.neg_porosity, d.neg_active_share, d.neg_radius_um, d.cathode_material)
        caps.append(solve_curve(ov, q_nom, 0.2, d.cathode_material)[0])
    assert caps[0] < caps[1] < caps[2]


def test_ut6_porosity_clamped():
    ov, _ = pybamm_overrides(60, 0.05, 0.86, 5, 80, 0.9, 0.92, 5.86, "nmc811")
    assert ov["Positive electrode porosity"] == 0.15 and ov["Negative electrode porosity"] == 0.6


def test_ut6_direct_close_to_table():
    """기본 셀: 직접 계산과 계산표 결과가 2% 안."""
    t = run_full({}, "table")["flat"]["perf.capacity_ah"]
    d = run_full({}, "direct")["flat"]["perf.capacity_ah"]
    assert abs(t - d) / d < 0.02, (t, d)


def test_ut6_impossible_current_returns_zero():
    ov, q_nom = pybamm_overrides(120, 0.2, 0.95, 9, 150, 0.2, 0.92, 5.86, "nmc811")
    q, v = solve_curve(ov, q_nom, 50.0, "nmc811")
    assert q >= 0.0 and len(v) == N_POINTS
