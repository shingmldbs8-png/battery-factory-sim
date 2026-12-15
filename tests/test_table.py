"""UT-11 계산표 보간, IT-8 계산표 vs PyBaMM 직접 계산."""
import itertools

import numpy as np
import pytest

from sim.perf.table import AXES, PerfTable, get_table, table_point

TABLE = get_table()
pytestmark = pytest.mark.skipif(TABLE is None, reason="계산표 없음: python -m sim.tools.build_tables")


def test_ut11_exact_at_grid_points():
    rng = np.random.default_rng(1)
    for _ in range(20):
        idx = [int(rng.integers(len(v))) for _, v in AXES]
        pt = {name: vals[i] for (name, vals), i in zip(AXES, idx)}
        out, clamped = TABLE.interpolate(pt)
        assert not clamped
        assert np.allclose(out, TABLE.data[tuple(idx)], atol=1e-5)


def test_ut11_monotonic_thickness():
    """두께↑ → 0.2C 용량↑, 2C 이용률↓ (나머지는 기본 설계 근처)."""
    from sim.core.electrochem import cyclable_ah_m2
    phys = {"pos_porosity": 0.30, "pos_active_share": 0.86, "np_ratio": 1.10, "neg_porosity": 0.30,
            "pos_radius_um": 5.0}
    caps, util2c = [], []
    for th in np.linspace(40, 110, 8):
        out, _ = TABLE.interpolate(table_point(th, **phys, cathode="nmc811"))
        eps_act = (1 - phys["pos_porosity"]) * phys["pos_active_share"]
        caps.append(out[0, 0] * cyclable_ah_m2(th, eps_act, phys["np_ratio"], "nmc811"))
        util2c.append(out[2, 0])
    assert all(b > a for a, b in zip(caps, caps[1:]))
    assert all(b <= a + 1e-6 for a, b in zip(util2c, util2c[1:]))


def test_ut11_clamp_flag():
    base = {name: vals[0] for name, vals in AXES}
    _, clamped = TABLE.interpolate({**base, "transport_index": 500})
    assert clamped
    _, clamped = TABLE.interpolate(base)
    assert not clamped


def test_it8_validation_recorded():
    v = TABLE.meta.get("validation")
    assert v, "build_tables --validate 결과가 meta에 있어야 함"
    assert v["points"] >= 30
    print("\nIT-8 검증 요약:", v["cap_err_max_pct"], "%,", v["volt_err_mean_mv"], "mV, passed:", v["passed"])


@pytest.mark.slow
def test_it8_live_spot_check():
    """meta 기록과 별개로, 추천 영역 안 점 3개를 직접 계산해 비교한다."""
    from sim.tools.build_tables import point_overrides, solve_point
    phys_pts = [(65.5, 0.30, 0.86, 1.09, 0.31, 5.2), (73.6, 0.24, 0.90, 1.06, 0.28, 5.2),
                (53.7, 0.34, 0.83, 1.12, 0.34, 3.5)]
    for phys in phys_pts:
        pt = table_point(*phys, "nmc811")
        values = tuple(pt[name] for name, _ in AXES)
        _, q_nom = point_overrides(pt, "nmc811")
        direct = solve_point(values, "nmc811")
        interp, _ = TABLE.interpolate(pt)
        for k in range(3):
            err = abs(interp[k, 0] - direct[k, 0]) / q_nom * 100
            assert err <= 2.0, f"{values} C{k}: {err:.2f}%"
