"""골든 벡터가 현재 엔진과 일치하는지 (C# 이식 기준이 낡지 않게)."""
import json

import pytest

from sim.engine import run_full
from sim.tools.export_golden import OUT

pytestmark = pytest.mark.skipif(not OUT.exists(), reason="골든 벡터 없음: python -m sim.tools.export_golden")


def test_golden_up_to_date():
    data = json.loads(OUT.read_text(encoding="utf-8"))
    assert len(data["cases"]) >= 50
    for case in data["cases"][:15]:
        flat = run_full(case["request"], "table")["flat"]
        for k, v in case["expected"].items():
            assert flat[k] == pytest.approx(v, rel=1e-6, abs=1e-8), f"{case['name']} {k}"
