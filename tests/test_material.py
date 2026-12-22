"""양극재 선택(NMC811 ↔ LFP) 테스트: UT-27~31, IT-23·25·26, ST-18 (docs/design/09_cathode_material.md 9.5)."""
import json

import pytest

from tests.conftest import ROOT, req
from sim.core.chain import ProcessChain, SimError
from sim.core.constants import CATHODES, CHEN, DEFAULT_CATHODE
from sim.core.electrochem import capacity_ratio, cyclable_ah_m2, li_inventory_factor
from sim.engine import compare, preset_request, preview, run_full, with_material
from sim.perf.table import get_table
from sim.process.registry import CHAINS, build_steps

PRESETS = json.loads((ROOT / "sim/data/presets.json").read_text(encoding="utf-8"))["presets"]
GOLDEN = ROOT / "sim/data/golden/golden_vectors.json"
METHODS = list(CHAINS["pouch"])
needs_lfp = pytest.mark.skipif(get_table("lfp") is None,
                               reason="LFP 계산표 없음: python -m sim.tools.build_tables --material lfp")


def lfp(stacking="lami_stack", **conds):
    return {**req(stacking, **conds), "cathode_material": "lfp"}


# ---------- UT-27 용량 계산 ----------

def test_ut27_lfp_reversible_capacity():
    """활물질 1 g이 내는 가역 용량 [mAh/g]."""
    density = CATHODES["lfp"]["active_density"]
    thickness_um = 1e4 / density  # 활물질만 1 g/cm2 = 1e4 g/m2
    mah_g = cyclable_ah_m2(thickness_um, 1.0, 1.1, "lfp") * 1000 / 1e4
    assert 150 <= mah_g <= 160
    assert mah_g / li_inventory_factor() <= 170.5  # 이론 용량 약 170


def test_ut27_capacity_ratio():
    assert capacity_ratio("nmc811") == 1.0
    assert capacity_ratio("lfp") == pytest.approx(0.564, abs=0.001)


def test_nmc_bundle_matches_chen():
    """재료 묶음의 NMC811 값은 기존 상수와 같아야 한다."""
    for key in ("cmax_p", "x100", "x0", "upper_cutoff_v"):
        assert CATHODES["nmc811"][key] == CHEN[key]


# ---------- UT-28 방향표 ----------

@needs_lfp
@pytest.mark.parametrize("base_mat,new_mat", [("nmc811", "lfp"), ("lfp", "nmc811")])
def test_ut28_switch_trends(base_mat, new_mat):
    base = {**req(), "cathode_material": base_mat}
    a = run_full(base)["flat"]
    b = run_full(with_material(base, new_mat))["flat"]
    for t in CATHODES[new_mat]["switch_trends"]:
        k = t["metric"]
        assert (b[k] > a[k]) == (t["direction"] == "up"), f"{k}: {a[k]} → {b[k]}"


@needs_lfp
def test_ut28_lfp_curve_is_flatter():
    def slope(r):
        ys = r["eval"]["performance"]["curves"][0]["y"]
        n = len(ys)
        return ys[n // 4] - ys[3 * n // 4]
    assert 0 <= slope(run_full(lfp())) < 0.3 * slope(run_full(req()))


def test_switch_trend_sources_exist(source_ids):
    for m in CATHODES.values():
        ids = set(m["perf_sources"]) | set(m["life_sources"])
        for t in m["switch_trends"]:
            ids |= set(t["sources"])
        assert ids <= source_ids, ids - source_ids


# ---------- UT-29 재료별 입력 ----------

def test_ut29_only_listed_inputs_differ():
    for method in METHODS:
        diff = set()
        for a, b in zip(build_steps("pouch", method, "nmc811"), build_steps("pouch", method, "lfp")):
            for sa, sb in zip(a.input_specs(), b.input_specs()):
                assert sa.name == sb.name
                if sa != sb:
                    diff.add(f"{a.id}.{sa.name}")
        assert diff == {"cathode.mixing.particle_d50_um", "cathode.rs.target_density_g_cc",
                        "filling.electrolyte_g_ah", "formation.cutoff_v"}


def test_ut29_switch_keeps_other_conditions():
    base = req(cathode__mixing={"particle_d50_um": 8.0, "binder_pct": 2.5}, formation={"cutoff_v": 4.15},
               cathode__coating={"target_loading_mg_cm2": 24.0})
    new = with_material(base, "lfp")
    assert new["conditions"] == {"cathode.mixing": {"binder_pct": 2.5}, "cathode.coating": {"target_loading_mg_cm2": 24.0}}
    assert base["conditions"]["formation"] == {"cutoff_v": 4.15}, "원본 요청을 바꾸면 안 됨"
    assert with_material(base, "nmc811")["conditions"] == base["conditions"], "같은 재료면 그대로"


def test_ut29_out_of_range_by_material():
    for mat, step, name, value in [("lfp", "formation", "cutoff_v", 4.2), ("lfp", "cathode.mixing", "particle_d50_um", 10.0),
                                   ("nmc811", "formation", "cutoff_v", 3.6)]:
        with pytest.raises(SimError) as e:
            ProcessChain("pouch", "lami_stack", mat).run({step: {name: value}})
        assert e.value.code == "out_of_range" and e.value.field == f"{step}.{name}"


def test_unknown_material():
    with pytest.raises(SimError) as e:
        ProcessChain("pouch", "lami_stack", "lco")
    assert e.value.code == "unknown_input" and e.value.field == "cathode_material"


@pytest.mark.parametrize("method", METHODS)
def test_lfp_default_cell_has_no_high_risk(method):
    state = ProcessChain("pouch", method, "lfp").run({})
    assert not state.warnings, state.warnings
    high = [r.id for r in state.merged_risks() if r.level == "high"]
    assert not high, high


def test_lfp_default_fills_pores_like_nmc():
    """기본 전해액량이 두 재료에서 기공을 비슷하게 채워야 수명 비교가 재료 차이를 보여준다."""
    nmc = ProcessChain("pouch", "lami_stack", "nmc811").run({}).activation["fill_ratio"]
    assert ProcessChain("pouch", "lami_stack", "lfp").run({}).activation["fill_ratio"] == pytest.approx(nmc, rel=0.03)


# ---------- UT-30 신뢰도 ----------

@needs_lfp
def test_ut30_lfp_never_high():
    r = run_full(lfp())
    perf = r["eval"]["performance"]
    for k, m in perf.items():
        if hasattr(m, "confidence"):
            assert m.confidence != "high", k
    assert all(c["confidence"] != "high" for c in perf["curves"])
    assert all(row["capacity_ah"].confidence != "high" for row in perf["rate_table"])
    assert perf["capacity_ah"].note == CATHODES["lfp"]["perf_note"]


# ---------- UT-31 이전 저장 데이터 ----------

def test_ut31_missing_material_is_nmc811():
    a = run_full(req())["flat"]
    assert a == run_full({**req(), "cathode_material": DEFAULT_CATHODE})["flat"]
    assert a == run_full({**req(), "cathode_material": None})["flat"]


# ---------- IT-25 보간 오차 ----------

@needs_lfp
def test_it25_validation_recorded():
    v = get_table("lfp").meta.get("validation")
    assert v and v["points"] >= 40 and v["passed"], v


# ---------- IT-26 재료 섞임 없음 ----------

@needs_lfp
def test_it26_alternating_materials():
    alone = {m: run_full({**req(), "cathode_material": m})["flat"] for m in CATHODES}
    for m in ["lfp", "nmc811", "lfp", "nmc811"]:
        assert run_full({**req(), "cathode_material": m})["flat"] == alone[m]
    cmp = compare(req(), lfp())
    by = {d["metric"]: d for d in cmp["diff"]}
    assert by["perf.capacity_ah"]["a"] == pytest.approx(alone["nmc811"]["perf.capacity_ah"], abs=1e-6)
    assert by["perf.capacity_ah"]["b"] == pytest.approx(alone["lfp"]["perf.capacity_ah"], abs=1e-6)
    assert {"step": "cell", "input": "cathode_material", "a": "nmc811", "b": "lfp"} in cmp["changed_inputs"]


@needs_lfp
def test_preview_material_change():
    effects = preview(req(), {"step": "cell", "input": "cathode_material", "value": "lfp"})["effects"]
    top = {e["metric"]: e for e in effects[:5]}
    assert set(top) == {t["metric"] for t in CATHODES["lfp"]["switch_trends"]}
    assert top["perf.capacity_ah"]["direction"] == "down" and top["perf.cycle_life_80"]["direction"] == "up"


# ---------- IT-24 골든 벡터 ----------

@needs_lfp
def test_it24_golden_has_lfp_cases():
    cases = json.loads(GOLDEN.read_text(encoding="utf-8"))["cases"]
    mats = [c["request"].get("cathode_material", "nmc811") for c in cases]
    assert mats.count("lfp") >= 40 and mats.count("nmc811") >= 62
    for c in [c for c, m in zip(cases, mats) if m == "lfp"][:10]:
        flat = run_full(c["request"], "table")["flat"]
        for k, v in c["expected"].items():
            assert flat[k] == pytest.approx(v, rel=1e-6, abs=1e-8), f"{c['name']} {k}"


# ---------- ST-18 추천 세트 × 재료 × 적층 ----------

@needs_lfp
@pytest.mark.parametrize("preset,method", [pytest.param(p, m, id=f"{p['id']}-{m}") for p in PRESETS
                                           for m in CHAINS[p["request"]["cell_type"]]])
@pytest.mark.parametrize("cathode", list(CATHODES))
def test_st18_presets(preset, method, cathode):
    r = preset_request(preset, cathode)
    conds = {k: v for k, v in r["conditions"].items() if k not in ("lami_stack", "azs")}
    out = run_full({**r, "stacking_method": method, "conditions": conds})
    # 원통형은 규격이 작아 용량이 작다 (LFP 21700 고출력형이 가장 작음)
    assert out["flat"]["perf.capacity_ah"] > (5 if r["cell_type"] == "pouch" else 1)
    assert out["state"].cathode_material == cathode and out["state"].stacking_method == method


@needs_lfp
def test_lfp_process_trends_hold():
    """UT-2의 방향표가 LFP에서도 성립하는지."""
    def value(step_id, name, v, metric):
        r = run_full(lfp(**{step_id.replace(".", "__"): {name: v}}))
        if metric.startswith("risk."):
            # 합친 리스크는 양극·음극 중 큰 값이라 다른 공정이 가릴 수 있다 → 이 공정이 낸 점수로 본다
            own = [x.score for x in r["state"].step_risks.get(step_id.replace("mixing", "coating"), [])
                   + r["state"].step_risks.get(step_id, []) if x.id == metric[5:]]
            if own:
                return max(own)
        return r["flat"][metric]

    wrong = []
    for step in build_steps("pouch", "lami_stack", "lfp"):
        specs = {s.name: s for s in step.input_specs()}
        for t in step.trends():
            s = specs[t.input]
            lo, hi = (value(step.id, s.name, v, t.metric) for v in (s.rec_min, s.rec_max))
            tol = 1e-6 * max(1.0, abs(lo))
            got = "up" if hi > lo + tol else "down" if hi < lo - tol else "flat"
            if t.direction in ("up", "down") and got != t.direction:
                wrong.append(f"{step.id}.{t.input} → {t.metric}: {lo} → {hi} (기대 {t.direction})")
    assert not wrong, "\n".join(wrong)
