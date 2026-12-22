"""UT-1 입력 사양, UT-5 설명, steps.json 동기화."""
import pytest

from sim.core.types import LEVELS
from sim.process.registry import all_steps
from sim.tools import export_steps

STEPS = all_steps("pouch")
ALL = [*STEPS, *all_steps("cylindrical")]


@pytest.mark.parametrize("step", ALL, ids=lambda s: f"{s.cell_type}-{s.id}")
def test_ut1_input_specs(step):
    if step.after_performance:
        return  # 결과만 정리하는 공정 (grading)은 입력이 없다
    assert step.input_specs(), "입력이 하나 이상 있어야 함"
    for s in step.input_specs():
        assert s.label and s.levels and set(s.levels) <= set(LEVELS)
        if s.kind == "choice":
            assert s.default in s.choices
        else:
            assert s.min <= s.rec_min <= s.default <= s.rec_max <= s.max, f"{step.id}.{s.name} 범위 순서"
            assert s.unit, f"{step.id}.{s.name} 단위 없음"


@pytest.mark.parametrize("level", LEVELS)
def test_ut1_every_step_has_input_for_each_level(level):
    """초급에서도 공정마다 최소 하나는 조절할 수 있어야 한다."""
    for step in ALL:
        if step.after_performance:
            continue
        assert any(level in s.levels for s in step.input_specs()), f"{step.id}: {level} 입력 없음"


@pytest.mark.parametrize("step", ALL, ids=lambda s: f"{s.cell_type}-{s.id}")
def test_ut5_explain_all_levels(step):
    for level in LEVELS:
        assert len(step.explain(level)) > 20


@pytest.mark.parametrize("step", ALL, ids=lambda s: f"{s.cell_type}-{s.id}")
def test_trend_rows_reference_real_inputs(step, source_ids):
    if step.after_performance:
        return
    names = {s.name for s in step.input_specs()}
    assert step.trends(), f"{step.id} 방향표가 비어 있음"
    for t in step.trends():
        assert t.input in names
        assert t.direction in ("up", "down", "flat")
        assert t.reason and set(t.sources) <= source_ids


def test_steps_json_in_sync():
    """sim/data/steps.json이 Python 정의와 같아야 C#이 같은 사양을 읽는다."""
    assert export_steps.OUT.read_text(encoding="utf-8") == export_steps.render(), \
        "python -m sim.tools.export_steps 로 다시 생성하세요"
