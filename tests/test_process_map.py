"""UT-32 공정표, UT-33 설명, IT-29 조건 연결, IT-27 기존 값 유지, 탭 용접·등급 (docs/design/10_process_map.md)."""
import json
from pathlib import Path

import pytest

from sim.engine import preview, run_full
from sim.process.grading import grade_of
from sim.process.registry import CHAINS, build_steps
from sim.process.tab_weld import resistance_factor
from sim.tools.export_golden import neutral_conditions

MAP = json.loads((Path(__file__).resolve().parents[1] / "sim/data/process_map.json").read_text(encoding="utf-8"))
METHODS = list(CHAINS["pouch"])


def procs(method):
    ps = [p for p in MAP["processes"] if method in p.get("methods", METHODS)]
    return sorted(ps, key=lambda p: p.get("order", p["no"]))


def engine_ids(p, method):
    if p.get("polar"):
        return [f"cathode.{p['engine']}", f"anode.{p['engine']}"]
    return [method if p["engine"] == "stack" else p["engine"]]


@pytest.mark.parametrize("method", METHODS)
def test_ut32_zones_and_order(method):
    ps = procs(method)
    assert sorted(p["no"] for p in ps) == list(range(1, 23))
    counts = {z["id"]: sum(p["zone"] == z["id"] for p in ps) for z in MAP["zones"]}
    assert counts == {"electrode": 4, "assembly": 9, "activation": 9}
    ids = [p["id"] for p in ps]
    i = ids.index("vacuum_dry")
    expect = {"lami_stack": ["lami", "stack"], "stack_fold": ["lami", "fold"], "azs": ["zfold", "hotpress"]}[method]
    assert ids[i + 1:i + 4] == expect + ["tab_weld"]


def test_ut33_no_blank_text():
    for p in MAP["processes"]:
        for key in ("what", "why", "change", "wrong"):
            assert 1 <= len(p[key]) <= 3 and all(t.strip() for t in p[key]), (p["id"], key)


@pytest.mark.parametrize("method", METHODS)
def test_it29_every_input_appears_once(method):
    seen = {}
    for p in procs(method):
        for sid in engine_ids(p, method):
            for name in p["inputs"]:
                seen[(sid, name)] = seen.get((sid, name), 0) + 1
    specs = {(s.id, i.name) for s in build_steps("pouch", method) for i in s.input_specs()}
    assert not [k for k in specs if seen.get(k) != 1]
    # 없는 조건 이름을 적지 않았는지 (양극·음극 중 한쪽에만 있는 조건은 허용)
    names = {n for _, n in specs}
    assert {n for _, n in seen} == names


def test_it27_neutral_removes_new_effects():
    a = run_full({"conditions": neutral_conditions()})["state"]
    assert a.assembly["weld_factor"] == 1.0
    assert not a.warnings, "고온 0일은 추천 범위 안이라 신뢰도가 그대로여야 함"


def test_fold_equals_lami_stack():
    a, b = run_full({})["flat"], run_full({"stacking_method": "stack_fold"})["flat"]
    assert a["perf.capacity_ah"] == b["perf.capacity_ah"] and a["perf.dcir_mohm"] == b["perf.dcir_mohm"]


def test_weld_best_at_100():
    assert resistance_factor(100) == 1.0
    assert resistance_factor(50) > resistance_factor(80) > 1.0 < resistance_factor(120) < resistance_factor(150)
    base = run_full({})["eval"]["performance"]["dcir_mohm"]
    low = run_full({"conditions": {"tab_weld": {"weld_energy_pct": 60}}})["eval"]["performance"]["dcir_mohm"]
    assert low.value > base.value and base.confidence == "medium" and low.confidence == "trend"


def test_grading():
    assert [grade_of(98, 1.0), grade_of(93, 1.0), grade_of(98, 1.1), grade_of(80, 1.0)] == [3, 2, 2, 1]
    good = run_full({})["flat"]
    assert good["grading.grade"] == 3 and good["grading.qc_pass_count"] == 5
    bad = run_full({"conditions": {"pkg": {"seal_temp_c": 140}, "tab_weld": {"weld_energy_pct": 145}}})["flat"]
    assert bad["grading.qc_leak"] == 0 and bad["grading.qc_resistance"] == 0
    weak = run_full({"conditions": {"tab_weld": {"weld_energy_pct": 55}}})["flat"]
    assert weak["grading.grade"] == 2 and weak["grading.qc_resistance"] == 0, "덜 붙은 셀은 저항 때문에 등급이 내려감"
    assert good["grading.measured_capacity_ah"] == good["perf.capacity_ah"]


def test_preview_skips_grading():
    e = preview({}, {"step": "tab_weld", "input": "weld_energy_pct", "value": 60})["effects"]
    assert e and not any(x["metric"].startswith("grading.") for x in e)
    assert any(x["metric"] == "perf.dcir_mohm" and x["direction"] == "up" for x in e)
