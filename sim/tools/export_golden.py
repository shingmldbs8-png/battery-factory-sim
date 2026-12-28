"""골든 벡터: 무작위 조건 세트와 Python 엔진 출력(계산표 모드) → C# 이식 검증용.

실행: python -m sim.tools.export_golden [--n 60]
"""
from __future__ import annotations

import argparse
import json
import random
from pathlib import Path

from sim.core.chain import mass_breakdown, volume_breakdown
from sim.core.constants import CAN_SIZES, CATHODES, DEFAULT_CATHODE
from sim.engine import run_full
from sim.process.registry import CHAINS, build_steps
from sim.spec_solver import solve

OUT = Path(__file__).resolve().parents[1] / "data" / "golden" / "golden_vectors.json"


LEGACY_METHODS = ("lami_stack", "azs")
# 10_process_map에서 더한 조건의 중립값. 이 값이면 그전 엔진과 결과가 같다 (IT-27)
NEUTRAL = {"tab_weld": {"weld_energy_pct": 100.0}, "aging_degassing": {"hot_days": 0.0, "hot_temp_c": 45.0}}


def neutral_conditions() -> dict:
    return {k: dict(v) for k, v in NEUTRAL.items()}


def random_request(rng: random.Random, method: str, cathode: str = DEFAULT_CATHODE, extended: bool = False,
                   cell_type: str = "pouch", wide: bool = False) -> dict:
    """추천 범위 안 무작위 조건. extended가 아니면 새 조건은 중립값으로 두고 난수를 쓰지 않는다.
    wide면 추천 범위 밖까지 고른다."""
    conds = {}
    for step in build_steps(cell_type, method, cathode):
        p = {}
        for s in step.input_specs():
            if not extended and s.name in NEUTRAL.get(step.id, {}):
                p[s.name] = NEUTRAL[step.id][s.name]
                continue
            if s.kind == "choice":
                p[s.name] = rng.choice(s.choices)
            elif s.kind == "int":
                p[s.name] = rng.randint(int(s.rec_min), int(s.rec_max))
            else:
                p[s.name] = round(rng.uniform(s.min, s.max) if wide else rng.uniform(s.rec_min, s.rec_max), 4)
        conds[step.id] = p
    req = {"cell_type": cell_type, "level": "advanced", "stacking_method": method, "conditions": conds}
    if cathode != DEFAULT_CATHODE:
        req["cathode_material"] = cathode
    return req


def spec_cases() -> list[dict]:
    """셀 스펙 → 설계 (21번 IT-162): 기본값, 전압을 좁힌 경우, 닿지 못하는 목표, 규격별."""
    pouch = [("lami_stack", "nmc811", {}), ("lami_stack", "nmc811", {"target_wh_l": 551, "target_wh": 111, "upper_v": 4.1}),
             ("azs", "nmc811", {"target_wh_l": 551, "target_wh": 111, "upper_v": 4.0}),
             ("stack_fold", "nmc811", {"target_wh_l": 520, "target_wh": 90, "lower_v": 3.0}),
             ("lami_stack", "nmc811", {"target_wh_l": 600, "target_wh": 250}),
             ("lami_stack", "nmc811", {"target_wh_l": 480, "target_wh": 20}),
             ("lami_stack", "nmc811", {"target_wh_l": 340, "target_wh": 80, "upper_v": 3.9, "lower_v": 3.2}),
             ("lami_stack", "lfp", {}), ("azs", "lfp", {"target_wh_l": 370, "target_wh": 100, "upper_v": 3.4}),
             ("lami_stack", "lfp", {"target_wh_l": 551, "target_wh": 71, "lower_v": 3.0})]
    out = [{"cell_type": "pouch", "stacking_method": m, "cathode_material": c, **kw} for m, c, kw in pouch]
    for size, can in CAN_SIZES.items():
        base = {"cell_type": "cylindrical", "stacking_method": "winding_tabless" if can["tabless"] else "winding", "can_size": size}
        out.append({**base, "cathode_material": "nmc811", "target_wh_l": 560, "upper_v": 4.15, "lower_v": 2.8})
        out.append({**base, "cathode_material": "lfp", "target_wh_l": 380})
    rows = []
    for i, spec in enumerate(out):
        r = solve(spec)
        exp = {k: round(float(v), 8) for k, v in sorted(r["result"]["flat"].items())}
        exp.update({"solver.style": round(r["style"], 8), "solver.layers": r["layers"] or 0,
                    "range.wh_l_min": r["ranges"]["wh_l"][0], "range.wh_l_max": r["ranges"]["wh_l"][1],
                    "range.wh_min": r["ranges"]["wh"][0], "range.wh_max": r["ranges"]["wh"][1]})
        for kind, parts in (("mass", mass_breakdown(r["result"]["state"])), ("volume", volume_breakdown(r["result"]["state"]))):
            exp.update({f"{kind}.{k}": round(float(v), 8) for k, v in parts.items()})
        rows.append({"name": f"spec_{i:02d}", "spec": spec, "limits": r["limits"], "expected": exp})
    return rows


def build(n: int, seed: int = 20261214, n_material: int = 40, n_new: int = 36,
          n_cylinder: int = 48) -> dict:
    rng = random.Random(seed)
    methods = LEGACY_METHODS
    cases = [{"name": "defaults_lami_stack", "request": {"cell_type": "pouch", "stacking_method": "lami_stack",
                                                          "conditions": neutral_conditions()}},
             {"name": "defaults_azs", "request": {"cell_type": "pouch", "stacking_method": "azs",
                                                    "conditions": neutral_conditions()}}]
    for i in range(n):
        cases.append({"name": f"random_{i:03d}", "request": random_request(rng, methods[i % len(methods)])})
    # 다른 양극재: 앞의 NMC811 사례가 바뀌지 않도록 난수를 따로 쓴다
    for cathode in CATHODES:
        if cathode == DEFAULT_CATHODE:
            continue
        crng = random.Random(seed + 1)
        for m in methods:
            cases.append({"name": f"{cathode}_defaults_{m}", "request": {
                "cell_type": "pouch", "stacking_method": m, "cathode_material": cathode, "conditions": neutral_conditions()}})
        for i in range(n_material):
            cases.append({"name": f"{cathode}_random_{i:03d}",
                          "request": random_request(crng, methods[i % len(methods)], cathode)})
    # 새 조건 (폴딩·탭 용접·고온 에이징): 앞의 사례를 건드리지 않게 뒤에 따로 붙인다 (IT-28)
    nrng = random.Random(seed + 2)
    for m in CHAINS["pouch"]:
        cases.append({"name": f"new_defaults_{m}", "request": {"cell_type": "pouch", "stacking_method": m, "conditions": {}}})
    all_methods, mats = list(CHAINS["pouch"]), list(CATHODES)
    for i in range(n_new):
        req = random_request(nrng, all_methods[i % 3], mats[i // 3 % len(mats)], extended=True)
        if i % 2:  # 절반은 추천 범위 밖까지
            req["conditions"]["tab_weld"]["weld_energy_pct"] = round(nrng.uniform(50, 150), 3)
            req["conditions"]["aging_degassing"]["hot_days"] = round(nrng.uniform(0, 3), 3)
            req["conditions"]["aging_degassing"]["hot_temp_c"] = round(nrng.uniform(30, 60), 3)
        cases.append({"name": f"new_random_{i:03d}", "request": req})
    # 원통형 (IT-91): 규격 다섯 가지의 기본값 + 무작위. 마지막 1/4은 조립·건조 조건을 전체 범위에서 고른다
    yrng = random.Random(seed + 3)
    for size, can in CAN_SIZES.items():
        m = "winding_tabless" if can["tabless"] else "winding"
        cases.append({"name": f"cyl_defaults_{size}", "request": {
            "cell_type": "cylindrical", "stacking_method": m, "conditions": {m: {"can_size": size}}}})
    cyl_methods = list(CHAINS["cylindrical"])
    for i in range(n_cylinder):
        m, mat = cyl_methods[i % 2], mats[i // 2 % len(mats)]
        req = random_request(yrng, m, mat, extended=True, cell_type="cylindrical")
        if i >= n_cylinder * 3 // 4:
            wide = random_request(yrng, m, mat, extended=True, cell_type="cylindrical", wide=True)["conditions"]
            req["conditions"].update({k: wide[k] for k in (m, "tab_weld", "can_assembly", "cell_drying")})
        cases.append({"name": f"cyl_random_{i:03d}", "request": req})
    for c in cases:
        r = run_full(c["request"], "table")
        c["expected"] = {k: round(v, 8) for k, v in sorted(r["flat"].items())}
        c["expected_curves"] = [{"c_rate": cv["c_rate"], "y": cv["y"]} for cv in r["eval"]["performance"]["curves"]]
    return {"version": "0.1", "seed": seed, "mode": "table", "tolerance_rel": 0.01,
            "note": "C# 결과가 expected와 상대 1% 이내(0 근처는 절대 0.01)인지 확인", "cases": cases, "spec_cases": spec_cases()}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--n", type=int, default=60)
    args = ap.parse_args()
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(build(args.n), ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"저장: {OUT}")


if __name__ == "__main__":
    main()
