"""원통형 셀: UT-90~95, IT-90·IT-92·IT-93 (docs/design/14_cylindrical.md 14.6)."""
import json
import math

import pytest

from sim.core.constants import CAN_SIZES
from sim.engine import compare, preview, run_full
from sim.process.registry import CHAINS
from sim.process.winding import spiral_length, tab_resistance_mohm, tabless_resistance_mohm
from tests.conftest import ROOT

SIZES = list(CAN_SIZES)
POUCH_HASH = "c99c45cccfbe5c63cbecaa3c722e8b71b404f1af7ff3623a57a472a790bb3c04"
PRESETS = json.loads((ROOT / "sim/data/presets.json").read_text(encoding="utf-8"))["presets"]


def cyl(size="21700", cathode=None, **conds):
    m = "winding_tabless" if CAN_SIZES[size]["tabless"] else "winding"
    c = {k.replace("__", "."): dict(v) for k, v in conds.items()}
    wind = {"can_size": size, **c.pop("wind", {})}
    out = {"cell_type": "cylindrical", "stacking_method": m, "conditions": {m: wind, **c}}
    if cathode:
        out["cathode_material"] = cathode
    return out


def flat(*a, **k):
    return run_full(cyl(*a, **k))["flat"]


# ---------- UT-90·91 나선 ----------

@pytest.mark.parametrize("outer,core,t", [(19.9, 4.0, 0.326), (20.16, 4.0, 0.353), (44.5, 5.0, 0.452)])
def test_ut90_spiral_length(outer, core, t):
    """식과 아르키메데스 나선 r = r0 + tθ/2π 수치 적분의 차이 0.5% 이내."""
    turns = (outer - core) / (2 * t)
    n = 200_000
    d = turns * 2 * math.pi / n
    k = t / (2 * math.pi)
    num = sum(math.hypot(core / 2 + k * (i + 0.5) * d, k) for i in range(n)) * d
    assert spiral_length(outer, core, t) == pytest.approx(num, rel=0.005)


def test_ut91_published_turns_and_length():
    assert (19.9 - 4.0) / (2 * 0.326) == pytest.approx(24.5, rel=0.02)
    length = spiral_length(44.5, 5.0, 0.452)
    assert 3370 * 0.98 <= length <= 3403 * 1.02


# ---------- UT-92 무게·용량 ----------

@pytest.mark.parametrize("size,lo,hi", [("18650", 38, 50), ("21700", 57, 75), ("4680", 355.9 * 0.9, 355.9 * 1.1)])
def test_ut92_mass(size, lo, hi):
    assert lo <= flat(size)["design.cell_mass_g"] <= hi


def test_ut92_capacity_4680():
    assert flat("4680")["perf.capacity_ah"] == pytest.approx(22.1, rel=0.10)


# ---------- UT-93 규격·추천 밖 구간의 방향 (추천 안은 test_trends.py) ----------

def test_ut93_size_up():
    res = [flat(s) for s in SIZES]
    for a, b in zip(res, res[1:]):
        assert b["perf.capacity_ah"] > a["perf.capacity_ah"]
    for pair in (res[0:2], res[2:]):  # 같은 방식 안에서 비교
        for a, b in zip(pair, pair[1:]):
            assert b["perf.wh_per_kg"] > a["perf.wh_per_kg"]


OUTSIDE = [
    ("wind", "tension_pct", 115, 180, "risk.electrode_break", 1), ("wind", "tension_pct", 40, 85, "risk.separator_wrinkle", -1),
    ("tab_weld", "weld_energy_pct", 50, 90, "perf.dcir_mohm", -1), ("can_assembly", "bead_depth_pct", 115, 160, "risk.can_crack", 1),
    ("can_assembly", "crimp_pressure_pct", 50, 90, "risk.leak", -1), ("cell_drying", "dry_temp_c", 100, 110, "risk.separator_damage", 1),
]


@pytest.mark.parametrize("size", ["21700", "4680"])
@pytest.mark.parametrize("step,name,lo,hi,metric,sign", OUTSIDE)
def test_ut93_outside_recommended(size, step, name, lo, hi, metric, sign):
    a, b = flat(size, **{step: {name: lo}})[metric], flat(size, **{step: {name: hi}})[metric]
    assert (b - a) * sign > 0.001


# ---------- UT-94 리스크 ----------

BAD = [("wind", {"tension_pct": 180}, "electrode_break"), ("wind", {"tension_pct": 40}, "separator_wrinkle"),
       ("wind", {"align_tol_mm": 0.8}, "misalignment"), ("wind", {"align_tol_mm": 0.8}, "short_circuit"),
       ("can_assembly", {"bead_depth_pct": 160}, "can_crack"), ("can_assembly", {"crimp_pressure_pct": 50}, "leak"),
       ("cell_drying", {"dry_temp_c": 110}, "separator_damage"), ("cell_drying", {"dry_time_h": 2, "dry_temp_c": 40}, "moisture")]


@pytest.mark.parametrize("size", SIZES)
def test_ut94_default_risks_low(size):
    state = run_full(cyl(size))["state"]
    assert not [(r.id, r.score) for r in state.merged_risks() if r.level != "low"]
    assert not state.warnings


@pytest.mark.parametrize("size", ["21700", "4680"])
@pytest.mark.parametrize("step,values,risk", BAD)
def test_ut94_bad_end_is_high(size, step, values, risk):
    assert flat(size, **{step: values})[f"risk.{risk}"] > 0.66


# ---------- UT-95 호일 저항 ----------

def test_ut95_tabless_resistance():
    f = [flat("4680", wind={"notch_share_pct": p})["winding_tabless.foil_resistance_mohm"] for p in range(40, 101, 5)]
    assert all(a > b for a, b in zip(f, f[1:]))
    dims = (3000.0, 67.0, 3140.0, 68.0)
    assert tabless_resistance_mohm(*dims, 0.4) < tab_resistance_mohm(*dims) / 5
    assert tabless_resistance_mohm(*dims, 0.75) < tab_resistance_mohm(*dims) / 100


# ---------- 통합 ----------

@pytest.mark.parametrize("cathode", ["nmc811", "lfp"])
@pytest.mark.parametrize("size", SIZES)
def test_it90_chain_complete(size, cathode):
    r = run_full(cyl(size, cathode))
    assert all(math.isfinite(v) for v in r["flat"].values())
    assert [s.id for s in r["chain"].steps] == [s.id for s in r["chain"].steps if s.id in r["state"].outputs]
    assert r["design"].n_layers == 1 and r["flat"]["perf.capacity_ah"] > 0
    assert r["eval"]["performance"]["dcir_mohm"].confidence == "trend"


def test_default_method_per_format():
    assert run_full({"cell_type": "cylindrical"})["flat"] == flat("21700")
    assert run_full({})["flat"] == run_full({"cell_type": "pouch", "stacking_method": "lami_stack"})["flat"]


def test_wrong_size_for_method():
    from sim.core.chain import SimError
    with pytest.raises(SimError):
        run_full({"cell_type": "cylindrical", "stacking_method": "winding", "conditions": {"winding": {"can_size": "4680"}}})


def test_it92_pouch_golden_unchanged():
    """파우치 골든 벡터 143세트가 그대로인지: 원통형을 더하기 전 값의 지문과 비교."""
    import hashlib
    data = json.loads((ROOT / "sim/data/golden/golden_vectors.json").read_text(encoding="utf-8"))
    pouch = [c for c in data["cases"] if c["request"]["cell_type"] == "pouch"]
    assert len(pouch) == 143
    text = json.dumps(pouch, ensure_ascii=False, sort_keys=True)
    assert hashlib.sha256(text.encode("utf-8")).hexdigest() == POUCH_HASH


def test_it93_same_capacity_per_area():
    """같은 전극이면 단위 면적 용량이 파우치와 같다. 용량에 영향을 주는 함침과 잔류 수분은 맞춘다."""
    def per_area(r):
        s = r["state"].assembly
        return r["flat"]["perf.capacity_ah"] / (2 * s["n_layers"] * s["sheet_width_mm"] * s["sheet_height_mm"])
    fill = {"filling": {"electrolyte_g_ah": 2.2, "wetting_time_h": 72}}
    a = run_full({"conditions": {**fill, "nd": {"vacuum_dry_temp_c": 110, "vacuum_dry_time_h": 12}}})
    b = run_full(cyl("21700", **fill, cell_drying={"dry_temp_c": 110, "dry_time_h": 12}))
    assert per_area(b) == pytest.approx(per_area(a), rel=0.005)


def test_can_keeps_gas():
    r = flat("21700")
    assert r["aging_degassing.can_gas_idx"] == pytest.approx(r["formation.gas_idx"])
    assert "aging_degassing.residual_gas_idx" not in r


def test_can_quality_check():
    bad = flat("21700", can_assembly={"bead_depth_pct": 160, "crimp_pressure_pct": 50})
    assert bad["grading.qc_visual"] == 0 and bad["grading.qc_leak"] == 0


def test_cylinder_presets():
    ps = [p for p in PRESETS if p["request"]["cell_type"] == "cylindrical"]
    assert [p["id"] for p in ps] == ["cyl_balanced", "cyl_high_energy", "cyl_high_power"]
    res = {p["id"]: run_full(p["request"])["flat"] for p in ps}
    assert res["cyl_high_energy"]["perf.wh_per_l"] > res["cyl_balanced"]["perf.wh_per_l"] > res["cyl_high_power"]["perf.wh_per_l"]


def test_compare_and_preview():
    d = compare(cyl("21700"), cyl("4680"))
    cap = [x for x in d["diff"] if x["metric"] == "perf.capacity_ah"][0]
    assert cap["direction"] == "up"
    compare({}, cyl("21700"))  # 파우치 대 원통형
    for m in CHAINS["cylindrical"]:
        e = preview({"cell_type": "cylindrical", "stacking_method": m}, {"step": m, "input": "align_tol_mm", "value": 0.7})["effects"]
        assert any(x["metric"] == "risk.short_circuit" and x["direction"] == "up" for x in e)
