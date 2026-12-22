"""UT-2 방향표 자동 검증, UT-3 지정 시나리오, UT-4 리스크 범위."""
import pytest

from sim.core.chain import ProcessChain
from sim.engine import run_full
from sim.process.registry import CHAINS, build_steps


FORMS = [(ct, m) for ct, methods in CHAINS.items() for m in methods]


def trend_cases():
    cases, seen = [], set()
    for ct, method in FORMS:
        for step in build_steps(ct, method):
            specs = {s.name: s for s in step.input_specs()}
            for t in step.trends():
                key = (ct, step.id, t.input, t.metric)
                if key in seen:
                    continue
                seen.add(key)
                cases.append(pytest.param(ct, method, step.id, specs[t.input], t, id=f"{ct}-{step.id}:{t.input}->{t.metric}"))
    return cases


def value_at(ct, method, step_id, name, value, metric):
    r = run_full({"cell_type": ct, "stacking_method": method, "conditions": {step_id: {name: value}}})
    return r["flat"][metric]


@pytest.mark.parametrize("ct,method,step_id,spec,trend", trend_cases())
def test_ut2_trend_direction(ct, method, step_id, spec, trend):
    lo = value_at(ct, method, step_id, spec.name, spec.rec_min, trend.metric)
    hi = value_at(ct, method, step_id, spec.name, spec.rec_max, trend.metric)
    tol = 1e-6 * max(1.0, abs(lo))
    if trend.direction == "up":
        assert hi > lo + tol, f"{trend.metric}: {lo} → {hi} (기대 ↑)"
    elif trend.direction == "down":
        assert hi < lo - tol, f"{trend.metric}: {lo} → {hi} (기대 ↓)"
    else:
        assert abs(hi - lo) <= max(tol, 0.002 * abs(lo))


def _pair(step_id, name, lo, hi, method="lami_stack"):
    a = run_full({"stacking_method": method, "conditions": {step_id: {name: lo}}})["flat"]
    b = run_full({"stacking_method": method, "conditions": {step_id: {name: hi}}})["flat"]
    return a, b


def test_ut3_press_up():
    a, b = _pair("cathode.rs", "line_load_n_mm", 400, 1100)
    assert b["cathode.rs.porosity"] < a["cathode.rs.porosity"]
    assert b["perf.wh_per_l"] > a["perf.wh_per_l"]
    assert b["perf.retention_2c_pct"] < a["perf.retention_2c_pct"]


def test_ut3_loading_up():
    a, b = _pair("cathode.coating", "target_loading_mg_cm2", 15, 25)
    assert b["perf.capacity_ah"] > a["perf.capacity_ah"]
    assert b["perf.retention_2c_pct"] < a["perf.retention_2c_pct"]


def test_ut3_align_tol_up():
    a, b = _pair("lami_stack", "align_tol_mm", 0.1, 0.9)
    assert b["risk.short_circuit"] > a["risk.short_circuit"]


def test_ut3_vacuum_dry_time_up():
    a, b = _pair("nd", "vacuum_dry_time_h", 4, 24)
    assert b["nd.residual_moisture_ppm"] < a["nd.residual_moisture_ppm"]


@pytest.mark.parametrize("ct,method", FORMS)
def test_ut4_risks_valid(ct, method):
    state = ProcessChain(ct, method).run({})
    for risks in state.step_risks.values():
        for r in risks:
            assert 0.0 <= r.score <= 1.0
            assert r.level == ("low" if r.score < 0.33 else "medium" if r.score < 0.66 else "high")
            assert r.cause and r.sources and r.label != r.id


def test_ut4_default_cell_has_no_high_risk():
    """추천 기본 조건으로 만든 셀은 높은 리스크가 없어야 한다."""
    state = ProcessChain().run({})
    high = [r.id for r in state.merged_risks() if r.level == "high"]
    assert not high, high
