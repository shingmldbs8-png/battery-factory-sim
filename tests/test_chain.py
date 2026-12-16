"""IT-1 체인 완주, IT-2 성능 모델 연결, IT-7 적층 방식 전환, 오류 처리."""
import dataclasses
import json
from pathlib import Path

import pytest

from sim.core.chain import ProcessChain, SimError
from sim.engine import run_full

PRESETS = json.loads((Path(__file__).resolve().parents[1] / "sim/data/presets.json").read_text(encoding="utf-8"))


@pytest.mark.parametrize("preset", PRESETS["presets"], ids=lambda p: p["id"])
def test_it1_presets_complete(preset):
    r = run_full(preset["request"])
    chain, state, design = r["chain"], r["state"], r["design"]
    assert len(chain.steps) == 14
    assert all(s.id in state.outputs for s in chain.steps)
    for f in dataclasses.fields(design):
        v = getattr(design, f.name)
        assert v is not None and v == v, f.name  # NaN 아님
    assert 0.15 < design.pos_porosity < 0.5 and 0.15 < design.neg_porosity < 0.5
    assert 20 < design.pos_thickness_um < 150
    assert not state.warnings, state.warnings


@pytest.mark.parametrize("preset", PRESETS["presets"], ids=lambda p: p["id"])
def test_it2_performance_consistent(preset):
    perf = run_full(preset["request"])["eval"]["performance"]
    caps = [row["capacity_ah"].value for row in perf["rate_table"]]
    assert caps[0] >= caps[1] >= caps[2] > 0, caps
    for curve in perf["curves"]:
        y = curve["y"]
        assert all(y[i] >= y[i + 1] - 1e-3 for i in range(len(y) - 1)), "전압 곡선은 단조 감소"
        assert 2.4 <= min(y) and max(y) <= 4.25


def test_preset_order_makes_sense():
    """고에너지형은 Wh/L·용량이, 고출력형은 2C 유지율이 가장 높아야 한다."""
    res = {p["id"]: run_full(p["request"])["flat"] for p in PRESETS["presets"]}
    assert res["high_energy"]["perf.wh_per_l"] > res["balanced"]["perf.wh_per_l"] > res["high_power"]["perf.wh_per_l"]
    assert res["high_power"]["perf.retention_2c_pct"] > res["balanced"]["perf.retention_2c_pct"] > \
        res["high_energy"]["perf.retention_2c_pct"]


@pytest.mark.parametrize("method", ["lami_stack", "stack_fold", "azs"])
def test_it7_stacking_switch(method):
    r = run_full({"stacking_method": method})
    ids = [s.id for s in r["chain"].steps]
    others = {"lami_stack", "stack_fold", "azs"} - {method}
    assert method in ids and not others & set(ids)
    assert r["flat"]["perf.capacity_ah"] > 0


def test_errors():
    with pytest.raises(SimError) as e:
        ProcessChain().run({"cathode.rs": {"line_load_n_mm": 99999}})
    assert e.value.code == "out_of_range" and e.value.field == "cathode.rs.line_load_n_mm"
    with pytest.raises(SimError) as e:
        ProcessChain().run({"nope": {}})
    assert e.value.code == "unknown_step"
    with pytest.raises(SimError) as e:
        ProcessChain().run({"pkg": {"bad_key": 1}})
    assert e.value.code == "unknown_input"
    with pytest.raises(SimError) as e:
        ProcessChain("cylindrical")
    assert e.value.code == "not_implemented"


def test_recommended_range_warning():
    state = ProcessChain().run({"cathode.coating": {"drying_temp_c": 150}})
    assert any("추천 범위" in w for w in state.warnings)


def test_density_mode_matches_line_load():
    """목표 밀도 입력과, 그 밀도가 나오는 선압 입력은 같은 공극률을 줘야 한다."""
    a = run_full({"conditions": {"cathode.rs": {"line_load_n_mm": 800}}})["flat"]
    dens = a["cathode.rs.density_g_cc"]
    b = run_full({"conditions": {"cathode.rs": {"press_mode": "density", "target_density_g_cc": dens}}})["flat"]
    assert abs(a["cathode.rs.porosity"] - b["cathode.rs.porosity"]) < 1e-3
