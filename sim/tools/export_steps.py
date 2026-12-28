"""Python 공정 정의 → sim/data/steps.json (Python·C# 공용 사양).

실행: python -m sim.tools.export_steps
"""
from __future__ import annotations

import json
from pathlib import Path

from sim.core.constants import CAN_SIZES, CATHODES, CELL, CHEN, CYLINDER, DEFAULT_CATHODE, MATERIALS, SHEET_SIZES, SPEC
from sim.core.labels import DESIGN_LABELS, OUTPUT_LABELS, PERF_LABELS
from sim.core.types import RISK_LABELS
from sim.process.registry import CHAINS, ELECTRODE_STEPS, all_steps

OUT = Path(__file__).resolve().parents[1] / "data" / "steps.json"


def build() -> dict:
    chains = {}
    for cell_type, methods in CHAINS.items():
        chains[cell_type] = {m: [s[0] for s in ELECTRODE_STEPS] + [s[0] for s in seq] for m, seq in methods.items()}
    return {
        "version": "0.1",
        "generated_by": "sim/tools/export_steps.py (직접 수정 금지)",
        "constants": {"chen": CHEN, "materials": MATERIALS, "cell": CELL,
                      "default_cathode": DEFAULT_CATHODE, "cathodes": CATHODES,
                      "sheet_sizes": {k: list(v) for k, v in SHEET_SIZES.items()},
                      "can_sizes": CAN_SIZES, "cylinder": CYLINDER, "spec": SPEC},
        "chains": chains,
        "steps": {ct: [s.to_spec() for s in all_steps(ct)] for ct in CHAINS},
        "labels": {"outputs": OUTPUT_LABELS, "design": DESIGN_LABELS, "perf": PERF_LABELS, "risks": RISK_LABELS},
    }


def render() -> str:
    return json.dumps(build(), ensure_ascii=False, indent=2) + "\n"


def main():
    OUT.write_text(render(), encoding="utf-8")
    print(f"저장: {OUT}")


if __name__ == "__main__":
    main()
