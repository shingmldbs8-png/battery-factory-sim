"""골든 벡터: 무작위 조건 세트와 Python 엔진 출력(계산표 모드) → C# 이식 검증용.

실행: python -m sim.tools.export_golden [--n 60]
"""
from __future__ import annotations

import argparse
import json
import random
from pathlib import Path

from sim.engine import run_full
from sim.process.registry import CHAINS, build_steps

OUT = Path(__file__).resolve().parents[1] / "data" / "golden" / "golden_vectors.json"


def random_request(rng: random.Random, method: str) -> dict:
    conds = {}
    for step in build_steps("pouch", method):
        p = {}
        for s in step.input_specs():
            if s.kind == "choice":
                p[s.name] = rng.choice(s.choices)
            elif s.kind == "int":
                p[s.name] = rng.randint(int(s.rec_min), int(s.rec_max))
            else:
                p[s.name] = round(rng.uniform(s.rec_min, s.rec_max), 4)
        conds[step.id] = p
    return {"cell_type": "pouch", "level": "advanced", "stacking_method": method, "conditions": conds}


def build(n: int, seed: int = 20261214) -> dict:
    rng = random.Random(seed)
    methods = list(CHAINS["pouch"])
    cases = [{"name": "defaults_lami_stack", "request": {"cell_type": "pouch", "stacking_method": "lami_stack",
                                                          "conditions": {}}},
             {"name": "defaults_azs", "request": {"cell_type": "pouch", "stacking_method": "azs", "conditions": {}}}]
    for i in range(n):
        cases.append({"name": f"random_{i:03d}", "request": random_request(rng, methods[i % len(methods)])})
    for c in cases:
        r = run_full(c["request"], "table")
        c["expected"] = {k: round(v, 8) for k, v in sorted(r["flat"].items())}
        c["expected_curves"] = [{"c_rate": cv["c_rate"], "y": cv["y"]} for cv in r["eval"]["performance"]["curves"]]
    return {"version": "0.1", "seed": seed, "mode": "table", "tolerance_rel": 0.01,
            "note": "C# 결과가 expected와 상대 1% 이내(0 근처는 절대 0.01)인지 확인", "cases": cases}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--n", type=int, default=60)
    args = ap.parse_args()
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(build(args.n), ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"저장: {OUT}")


if __name__ == "__main__":
    main()
