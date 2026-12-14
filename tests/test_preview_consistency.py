"""IT-4 미리보기 방향 = 실제 제작 결과 차이 방향 (경향 시나리오 전부)."""
import pytest

from sim.engine import preview, run_full
from tests.test_scenarios import SCENARIOS


@pytest.mark.parametrize("sid,step,name,lo,hi,checks,method", SCENARIOS, ids=[s[0] for s in SCENARIOS])
def test_it4_preview_matches_simulate(sid, step, name, lo, hi, checks, method):
    base = {"stacking_method": method, "conditions": {step: {name: lo}}}
    effects = {e["metric"]: e["direction"] for e in preview(base, {"step": step, "input": name, "value": hi}, top=200)["effects"]}
    a = run_full(base)["flat"]
    b = run_full({"stacking_method": method, "conditions": {step: {name: hi}}})["flat"]
    for metric, expected in checks:
        actual = "up" if b[metric] > a[metric] else "down"
        assert effects.get(metric) == actual == expected, f"{sid} {metric}"
