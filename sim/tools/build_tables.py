"""PyBaMM 사전 계산표 생성기.

실행: python -m sim.tools.build_tables [--material nmc811|lfp] [--workers 4] [--validate 30]
결과: sim/data/tables/perf_table_v1.bin, LFP는 perf_table_lfp_v1.bin (+ .meta.json)
"""
from __future__ import annotations

import argparse
import itertools
import json
import time
from datetime import date
from functools import partial
from multiprocessing import Pool

import numpy as np

from sim.core.constants import CATHODES, CHEN, DEFAULT_CATHODE
from sim.core.electrochem import active_share, neg_thickness_for_np, pybamm_overrides, thickness_from_index
from sim.perf.pybamm_model import C_RATES, MODEL_NAME, N_POINTS, pybamm_version, solve_curve
from sim.perf.table import AXES, TABLE_DIR, PerfTable, axes_for, table_point

# 계산표는 음극 조성·입자 크기를 기본값으로 고정한다 (docs/models.md 참고)
NEG_ACTIVE_SHARE = active_share("anode", 95.0, 1.0, 4.0)[0]
NEG_RADIUS_UM = CHEN["neg_radius_m"] * 1e6

CAP_ERR_LIMIT_PCT = 2.0
VOLT_ERR_LIMIT_MV = 20.0


def point_overrides(pt: dict, cathode: str) -> tuple[dict, float]:
    pos_th = thickness_from_index(pt["transport_index"], pt["pos_porosity"], pt["pos_active_share"], cathode)
    pos_eps_act = (1 - pt["pos_porosity"]) * pt["pos_active_share"]
    neg_eps_act = (1 - pt["neg_porosity"]) * NEG_ACTIVE_SHARE
    neg_th = neg_thickness_for_np(pt["np_ratio"], pos_th, pos_eps_act, neg_eps_act, cathode)
    return pybamm_overrides(pos_th, pt["pos_porosity"], pt["pos_active_share"], pt["pos_radius_um"],
                            neg_th, pt["neg_porosity"], NEG_ACTIVE_SHARE, NEG_RADIUS_UM, cathode)


def solve_point(values: tuple, cathode: str) -> np.ndarray:
    pt = {name: v for (name, _), v in zip(AXES, values)}
    ov, q_nom = point_overrides(pt, cathode)
    out = np.zeros((len(C_RATES), N_POINTS + 1))
    for k, c in enumerate(C_RATES):
        q, v = solve_curve(ov, q_nom, c, cathode)
        out[k, 0] = q / q_nom  # 이용률로 저장 → 용량의 곱셈 비선형을 보간에서 뺀다
        out[k, 1:] = v
    return out


def build(workers: int, cathode: str) -> tuple[np.ndarray, float]:
    grid = list(itertools.product(*[vals for _, vals in axes_for(cathode)]))
    t0 = time.time()
    results = []
    with Pool(workers) as pool:
        for r in pool.imap(partial(solve_point, cathode=cathode), grid, chunksize=8):
            results.append(r)
            if len(results) % 1000 == 0:
                print(f"{len(results)}/{len(grid)}점, {time.time() - t0:.0f}초", flush=True)
    data = np.stack(results).astype("<f4")
    return data, time.time() - t0


def suspect_indices(data: np.ndarray) -> np.ndarray:
    """솔버 실패로 0이 기록된 것으로 의심되는 점: 어느 C-rate든 이용률이 0인 점.
    (이 표 범위에서는 0.2C 이용률이 모두 0.98 이상이라, 고율에서 곧바로 컷오프에 닿는 경우는 드물다.
    재계산해도 0이면 실제 결과로 보고 그대로 둔다.)"""
    util = data[..., 0].reshape(-1, len(C_RATES))
    return np.nonzero((util <= 1e-6).any(axis=1))[0]


def repair(data: np.ndarray, workers: int, cathode: str) -> int:
    """의심 점만 다시 푼다 (solve_curve는 IDAKLU 실패 시 CasadiSolver로 재시도)."""
    grid = list(itertools.product(*[vals for _, vals in axes_for(cathode)]))
    idx = suspect_indices(data)
    if len(idx) == 0:
        return 0
    flat = data.reshape(len(grid), len(C_RATES), N_POINTS + 1)
    with Pool(workers) as pool:
        fixed = pool.map(partial(solve_point, cathode=cathode), [grid[i] for i in idx])
    for i, f in zip(idx, fixed):
        flat[i] = f.astype("<f4")
    return len(idx)


def rec_region_points(n: int, seed: int, cathode: str) -> list[tuple]:
    """추천 범위 안 무작위 공정 조건이 만드는 설계점 (앱에서 주로 쓰는 영역)."""
    import random
    from sim.core.chain import ProcessChain
    from sim.tools.export_golden import random_request
    rng = random.Random(seed)
    pts = []
    for i in range(n):
        method = ("lami_stack", "azs")[i % 2]
        req = random_request(rng, method, cathode)
        chain = ProcessChain("pouch", method, cathode)
        d = chain.to_design(chain.run(req["conditions"]))
        tp = d.table_point()
        pts.append(tuple(tp[name] for name, _ in AXES))
    return pts


# 전체 범위 검증용 물리 설계값 범위 (입력 하드 범위가 만들 수 있는 설계)
BOX_RANGES = {"pos_thickness_um": (35.0, 115.0), "pos_porosity": (0.18, 0.50), "pos_active_share": (0.70, 0.98),
              "np_ratio": (0.95, 1.40), "neg_porosity": (0.20, 0.50), "pos_radius_um": (1.5, 10.0)}


def box_points(n: int, seed: int, cathode: str) -> list[tuple]:
    rng = np.random.default_rng(seed)
    pts = []
    radii = axes_for(cathode)[-1][1]
    ranges = {**BOX_RANGES, "pos_radius_um": (radii[0], radii[-1])}
    if cathode == "lfp":
        ranges["pos_thickness_um"] = (45.0, 180.0)  # 로딩 8~36 mg/cm²이 만드는 두께
    for _ in range(n):
        phys = {k: float(rng.uniform(lo, hi)) for k, (lo, hi) in ranges.items()}
        tp = table_point(**phys, cathode=cathode)
        pts.append(tuple(tp[name] for name, _ in AXES))
    return pts


def compare(table: PerfTable, pts: list[tuple], workers: int, cathode: str) -> dict:
    """직접 계산 vs 보간 오차. 용량 오차는 공칭 용량 대비 (= 이용률 차이 × 100)."""
    with Pool(workers) as pool:
        direct = pool.map(partial(solve_point, cathode=cathode), pts)
    per_rate = {str(c): {"cap": [], "volt": []} for c in C_RATES}
    for values, d in zip(pts, direct):
        pt = {name: v for (name, _), v in zip(AXES, values)}
        interp, _ = table.interpolate(pt)
        for k, c in enumerate(C_RATES):
            per_rate[str(c)]["cap"].append(abs(interp[k, 0] - d[k, 0]) * 100)
            if d[k, 0] > 0.1 and interp[k, 0] > 0.1:
                per_rate[str(c)]["volt"].append(float(np.mean(np.abs(interp[k, 1:] - d[k, 1:]))) * 1000)
    summary = {}
    for c, v in per_rate.items():
        ce, ve = np.array(v["cap"]), np.array(v["volt"] or [0.0])
        summary[c] = {"cap_err_max_pct": round(float(ce.max()), 3), "cap_err_mean_pct": round(float(ce.mean()), 3),
                      "cap_err_p90_pct": round(float(np.percentile(ce, 90)), 3),
                      "volt_err_mean_mv": round(float(ve.mean()), 2), "volt_err_max_mv": round(float(ve.max()), 2)}
    worst_cap = max(x["cap_err_max_pct"] for x in summary.values())
    worst_v = max(x["volt_err_mean_mv"] for x in summary.values())
    return {"points": len(pts), "by_c_rate": summary, "cap_err_max_pct": worst_cap, "volt_err_mean_mv": worst_v}


def validate(table: PerfTable, n: int, workers: int, cathode: str, seed: int = 7) -> dict:
    """IT-8: 추천 영역(합격 기준 적용)과 전체 범위(기록만)를 따로 본다."""
    rec = compare(table, rec_region_points(n, seed, cathode), workers, cathode)
    box = compare(table, box_points(n, seed + 1, cathode), workers, cathode)
    passed = rec["cap_err_max_pct"] <= CAP_ERR_LIMIT_PCT and rec["volt_err_mean_mv"] <= VOLT_ERR_LIMIT_MV
    return {"points": rec["points"], "seed": seed, "recommended_region": rec, "full_box": box,
            "cap_err_max_pct": rec["cap_err_max_pct"], "volt_err_mean_mv": rec["volt_err_mean_mv"],
            "passed": bool(passed),
            "criteria": {"cap_err_pct": CAP_ERR_LIMIT_PCT, "volt_err_mean_mv": VOLT_ERR_LIMIT_MV,
                         "cap_err_basis": "공칭 용량 대비 절대 오차 (이용률 차이)",
                         "region": "추천 범위 안 무작위 공정 조건이 만드는 설계점. full_box는 참고 기록"}}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--workers", type=int, default=4)
    ap.add_argument("--validate", type=int, default=30)
    ap.add_argument("--material", choices=list(CATHODES), default=DEFAULT_CATHODE, help="양극재")
    ap.add_argument("--repair-only", action="store_true", help="기존 표에서 솔버 실패 의심 점만 다시 계산")
    args = ap.parse_args()
    cathode, name = args.material, CATHODES[args.material]["table"]
    axes = axes_for(cathode)
    TABLE_DIR.mkdir(parents=True, exist_ok=True)
    bin_path = TABLE_DIR / f"{name}.bin"
    if args.repair_only:
        shape = tuple(len(v) for _, v in axes) + (len(C_RATES), N_POINTS + 1)
        data = np.fromfile(bin_path, dtype="<f4").reshape(shape).copy()
        old = json.loads((TABLE_DIR / f"{name}.meta.json").read_text(encoding="utf-8"))
        secs = old.get("build_seconds", 0.0)
    else:
        data, secs = build(args.workers, cathode)
    n_fixed = repair(data, args.workers, cathode)
    print(f"솔버 실패 의심 점 재계산: {n_fixed}개")
    meta = {
        "version": name,
        "cathode_material": cathode,
        "basis": "단위 전극 면적 1 m2 전극쌍 1개, 기준 ICE. 공칭 용량 = sim.core.electrochem.cyclable_ah_m2",
        "axes": [{"name": n, "values": v} for n, v in axes],
        "c_rates": list(C_RATES),
        "points": N_POINTS,
        "axis1": "transport_index = κ·(L/100µm)²·(1−ε)·share^1.6/ε^1.5, L = 양극 두께, κ = 부피당 용량 비(NMC811 = 1). sim.core.electrochem 참고",
        "layout": f"float32 little-endian, [축1..축6][C-rate][{N_POINTS + 1}]: 0번 = 이용률(방전 용량/공칭 용량), 1~{N_POINTS}번 = 용량 균등 전압 V",
        "fixed": {"neg_active_share": NEG_ACTIVE_SHARE, "neg_radius_um": NEG_RADIUS_UM},
        "model": MODEL_NAME, "parameter_set": "Chen2020" if cathode == "nmc811" else "Chen2020 + Prada2013 양극", "pybamm_version": pybamm_version(),
        "generated": date.today().isoformat(), "build_seconds": round(secs, 1), "workers": args.workers,
        "repaired_points": n_fixed, "remaining_zero_points": int(len(suspect_indices(data))),
        "sources": CATHODES[cathode]["perf_sources"],
    }
    data.tofile(bin_path)
    (TABLE_DIR / f"{name}.meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"계산표 {data.shape} 생성: {secs:.0f}초")
    if args.validate:
        table = PerfTable.load(name=name)
        meta["validation"] = validate(table, args.validate, args.workers, cathode)
        (TABLE_DIR / f"{name}.meta.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2),
                                                           encoding="utf-8")
        print(json.dumps(meta["validation"], ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
