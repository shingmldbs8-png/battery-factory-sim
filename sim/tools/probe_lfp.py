"""G0 관문: LFP 양극을 DFN으로 풀 수 있는지 시험 (docs/design/09_cathode_material.md 9.6).

실행: python -m sim.tools.probe_lfp [--workers 4]      PyBaMM 필요
      python -m sim.tools.probe_lfp --dry-run          설계점만 확인 (PyBaMM 불필요)
결과: sim/data/tables/probe_lfp.json

Chen2020을 바탕으로 양극 항목만 Prada2013 값으로 덮어쓴다 (음극·전해액·분리막은 NMC811과 같음).
시험점 60개 = 추천 영역 무작위 36점(0.2C·1C·2C) + 2C 급감 위치 확인 24점.
엔진은 아직 재료를 구분하지 않으므로 LFP 값은 이 파일 안에만 둔다.
"""
from __future__ import annotations

import argparse
import json
import time
from multiprocessing import Pool

import numpy as np

from sim.core.constants import CHEN, F, MATERIALS
from sim.core.electrochem import Y100_MAX, active_share, li_inventory_factor, thickness_from_index
from sim.perf.table import TABLE_DIR, PerfTable

LFP = {"cmax_p": 22806.0, "x100": 0.0038, "x0": 1.0, "active_density": 3.6}
KAPPA = LFP["cmax_p"] * (LFP["x0"] - LFP["x100"]) / (CHEN["cmax_p"] * (CHEN["x0"] - CHEN["x100"]))
NEG_SHARE = active_share("anode", 95.0, 1.0, 4.0)[0]

# Prada2013에서 가져올 양극 항목 (두께·공극률·입자 반경처럼 설계로 정하는 값은 제외)
POSITIVE_KEYS = [
    "Maximum concentration in positive electrode [mol.m-3]",
    "Positive electrode conductivity [S.m-1]",
    "Positive particle diffusivity [m2.s-1]",
    "Positive electrode OCP [V]",
    "Positive electrode exchange-current density [A.m-2]",
    "Positive electrode Bruggeman coefficient (electrode)",
    "Positive electrode Bruggeman coefficient (electrolyte)",
    "Positive electrode charge transfer coefficient",
]

C_RATES = (0.2, 1.0, 2.0)
SWEEP_SHAPES = [(0.28, 0.84), (0.35, 0.89), (0.45, 0.93)]  # (공극률, 활물질 부피비)
SWEEP_INDEX = [1.2, 1.9, 2.5, 3.1, 3.8, 4.9, 6.2, 8.5]  # κ를 곱한 수송 지표
COLLAPSE_UTIL = 0.6  # 2C 이용률이 이 값으로 떨어지는 곳을 급감 위치로 본다

# 합격 기준 (계산 전에 정함)
LIMITS = {"converged_min_pct": 99.0, "cap02_err_max_pct": 5.0, "collapse_ratio": [0.75, 1.33]}


def lfp_share(cond: float, binder: float) -> tuple[float, float]:
    """LFP 질량 조성 → (활물질 부피비, 고체 밀도 g/cm3)."""
    m = MATERIALS["cathode"]
    v_act = (100.0 - cond - binder) / LFP["active_density"]
    v_tot = v_act + cond / m["conductive_density"] + binder / m["binder_density"]
    return v_act / v_tot, 100.0 / v_tot


def design_numbers(pt: dict) -> dict:
    """설계점 → 활물질 분율, 음극 두께, 만충 음극 화학량론, 공칭 용량 [Ah/m2]."""
    pos_act = (1 - pt["pos_porosity"]) * pt["pos_share"]
    neg_act = (1 - pt["neg_porosity"]) * NEG_SHARE
    qpw = F * LFP["cmax_p"] * pos_act * pt["pos_um"] * 1e-6 * (LFP["x0"] - LFP["x100"]) / 3600.0
    qn = qpw * pt["np_ratio"]
    neg_um = qn / (F * CHEN["cmax_n"] * neg_act * 1e-6 / 3600.0)
    f = li_inventory_factor()
    y100 = min(CHEN["y0"] + f / pt["np_ratio"], Y100_MAX)
    return {"pos_act": pos_act, "neg_act": neg_act, "neg_um": neg_um, "y100": y100,
            "q_nom": min(f * qpw, (y100 - CHEN["y0"]) * qn)}


def sample_points() -> list[dict]:
    rng = np.random.default_rng(20261215)
    pts = []
    for _ in range(36):
        share, rho = lfp_share(rng.uniform(1.5, 5.0), rng.uniform(2.0, 5.0))
        eps = 1.0 - rng.uniform(2.0, 2.4) / rho
        pts.append({"kind": "region", "pos_um": rng.uniform(15.0, 25.0) / rho / (1 - eps) * 10.0, "pos_porosity": eps,
                    "pos_share": share, "pos_radius_um": rng.uniform(0.04, 0.10), "np_ratio": rng.uniform(1.05, 1.20),
                    "neg_porosity": rng.uniform(0.25, 0.38), "c_rates": C_RATES})
    for eps, share in SWEEP_SHAPES:
        for idx in SWEEP_INDEX:
            pts.append({"kind": "sweep", "index": idx, "pos_um": thickness_from_index(idx, eps, share, "lfp"),
                        "pos_porosity": eps, "pos_share": share, "pos_radius_um": 0.05, "np_ratio": 1.10,
                        "neg_porosity": 0.30, "c_rates": (2.0,)})
    return [{k: (float(v) if isinstance(v, np.floating) else v) for k, v in p.items()} for p in pts]


def overrides(pt: dict) -> tuple[dict, float]:
    import pybamm
    prada = pybamm.ParameterValues("Prada2013")
    d = design_numbers(pt)
    ov = {k: prada[k] for k in POSITIVE_KEYS}
    ov.update({
        "Positive electrode thickness [m]": pt["pos_um"] * 1e-6,
        "Negative electrode thickness [m]": d["neg_um"] * 1e-6,
        "Positive electrode porosity": pt["pos_porosity"],
        "Negative electrode porosity": pt["neg_porosity"],
        "Positive electrode active material volume fraction": d["pos_act"],
        "Negative electrode active material volume fraction": d["neg_act"],
        "Positive particle radius [m]": pt["pos_radius_um"] * 1e-6,
        "Negative particle radius [m]": CHEN["neg_radius_m"],
        "Electrode height [m]": 1.0,
        "Electrode width [m]": 1.0,
        "Number of electrodes connected in parallel to make a cell": 1.0,
        "Nominal cell capacity [A.h]": d["q_nom"],
        "Initial concentration in positive electrode [mol.m-3]": LFP["x100"] * LFP["cmax_p"],
        "Initial concentration in negative electrode [mol.m-3]": d["y100"] * CHEN["cmax_n"],
    })
    return ov, d["q_nom"]


def solve(pt: dict) -> dict:
    from sim.perf.pybamm_model import solve_curve
    ov, q_nom = overrides(pt)
    rates = []
    for c in pt["c_rates"]:
        t0 = time.time()
        q, v = solve_curve(ov, q_nom, c, "lfp")
        # solve_curve는 실패하면 중간에 끊긴 곡선이나 용량 0을 준다 → 컷오프까지 갔는지로 수렴을 판정
        rates.append({"c_rate": c, "util": q / q_nom, "v_mean": float(np.mean(v)), "v_end": float(v[-1]),
                      "converged": bool(q > 0 and v[-1] <= CHEN["lower_cutoff_v"] + 0.05),
                      "seconds": round(time.time() - t0, 3)})
    return {**pt, "q_nom_ah_m2": q_nom, "rates": rates}


def crossing(index: list[float], util: list[float]) -> float | None:
    """이용률이 COLLAPSE_UTIL 아래로 처음 내려가는 수송 지표 (선형 보간)."""
    for i in range(1, len(index)):
        a, b = util[i - 1], util[i]
        if a >= COLLAPSE_UTIL > b:
            return index[i - 1] + (a - COLLAPSE_UTIL) / (a - b) * (index[i] - index[i - 1])
    return None


def nmc_crossing(eps: float, share: float) -> float | None:
    """같은 전극 구조의 NMC811 급감 위치 (기존 계산표)."""
    table = PerfTable.load()
    grid = [float(x) for x in np.arange(1.0, 12.0, 0.1)]
    util = [float(table.interpolate({"transport_index": x, "pos_porosity": eps, "pos_active_share": share,
                                     "np_ratio": 1.10, "neg_porosity": 0.30, "pos_radius_um": 5.0})[0][2, 0])
            for x in grid]
    return crossing(grid, util)


def summarize(results: list[dict]) -> dict:
    rates = [r for p in results for r in p["rates"]]
    region = [p for p in results if p["kind"] == "region"]
    by_rate = {}
    for k, c in enumerate(C_RATES):
        u = np.array([p["rates"][k]["util"] for p in region])
        by_rate[str(c)] = {"util_min": round(float(u.min()), 4), "util_mean": round(float(u.mean()), 4),
                           "util_max": round(float(u.max()), 4),
                           "v_mean": round(float(np.mean([p["rates"][k]["v_mean"] for p in region])), 4)}
    collapse = []
    for eps, share in SWEEP_SHAPES:
        sweep = [p for p in results if p["kind"] == "sweep" and p["pos_porosity"] == eps]
        lfp = crossing([p["index"] for p in sweep], [p["rates"][0]["util"] for p in sweep])
        nmc = nmc_crossing(eps, share)
        collapse.append({"pos_porosity": eps, "pos_share": share, "lfp_index": lfp, "nmc_index": nmc,
                         "ratio": lfp / nmc if lfp and nmc else None})
    converged = 100.0 * sum(r["converged"] for r in rates) / len(rates)
    cap_err = max(abs(p["rates"][0]["util"] - 1.0) * 100.0 for p in region)
    lo, hi = LIMITS["collapse_ratio"]
    checks = {"converged": converged >= LIMITS["converged_min_pct"], "cap02": cap_err <= LIMITS["cap02_err_max_pct"],
              "collapse": all(c["ratio"] is not None and lo <= c["ratio"] <= hi for c in collapse)}
    sec = [r["seconds"] for r in rates]
    return {"points": len(results), "solves": len(rates), "converged_pct": round(converged, 2),
            "cap02_err_max_pct": round(cap_err, 3), "region_by_c_rate": by_rate, "collapse": collapse,
            "seconds_mean": round(float(np.mean(sec)), 3), "seconds_max": round(max(sec), 3),
            "limits": LIMITS, "checks": checks, "passed": all(checks.values())}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=4)
    ap.add_argument("--dry-run", action="store_true")
    args = ap.parse_args()
    pts = sample_points()
    if args.dry_run:
        for name in ("pos_um", "pos_porosity", "pos_share", "pos_radius_um", "np_ratio"):
            v = [p[name] for p in pts if p["kind"] == "region"]
            print(f"{name}: {min(v):.3f} ~ {max(v):.3f}")
        d = [design_numbers(p) for p in pts]
        for name in ("q_nom", "neg_um", "y100"):
            print(f"{name}: {min(x[name] for x in d):.3f} ~ {max(x[name] for x in d):.3f}")
        print("κ =", round(KAPPA, 4), "· 시험점", len(pts), "· 계산 횟수", sum(len(p["c_rates"]) for p in pts))
        print("NMC811 급감 위치:", [nmc_crossing(*s) for s in SWEEP_SHAPES])
        return
    t0 = time.time()
    with Pool(args.workers) as pool:
        results = pool.map(solve, pts, chunksize=1)
    from sim.perf.pybamm_model import pybamm_version
    summary = {"pybamm_version": pybamm_version(), "wall_seconds": round(time.time() - t0, 1),
               "workers": args.workers, **summarize(results)}
    path = TABLE_DIR / "probe_lfp.json"
    path.write_text(json.dumps({"summary": summary, "results": results}, ensure_ascii=False, indent=1), encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
