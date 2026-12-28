"""셀 스펙 조절 (docs/design/21_cell_spec.md): UT-160~163, IT-160·161."""
import pytest

from sim.core.chain import SimError
from sim.core.constants import CAN_SIZES, SPEC
from sim.engine import preset_request, run_full
from sim.perf.voltage_window import rest_voltage, upper_cut
from sim.process.registry import CHAINS, build_steps
from sim.spec_solver import _presets, _resolve_spec, build_request, solve, style_rows

KINDS = [("pouch", m, None) for m in CHAINS["pouch"]] + [
    ("cylindrical", "winding_tabless" if c["tabless"] else "winding", z) for z, c in CAN_SIZES.items()]
MATS = ("nmc811", "lfp")


def flat(**spec):
    return solve(spec)["result"]["flat"]


def fixed(style=0.0, layers=20, **spec):
    return run_full(build_request(_resolve_spec(spec), style, layers))["flat"]


@pytest.mark.parametrize("mat", MATS)
def test_ut160_narrower_window_never_gains(mat):
    lim = SPEC["voltage"][mat]
    base = run_full({"cathode_material": mat})["flat"]
    same = run_full({"cathode_material": mat, "voltage_window": {"upper_v": lim["upper_max"], "lower_v": lim["lower_min"]}})["flat"]
    assert same == base
    for style in (-1.0, 0.0, 1.0):
        for key, lo, hi, sign in (("upper_v", lim["upper_min"], lim["upper_max"], -1), ("lower_v", lim["lower_min"], lim["lower_max"], 1)):
            values = [lo + (hi - lo) * i / 30 for i in range(31)][::sign]
            rows = [fixed(style, cathode_material=mat, **{key: v}) for v in values]
            for a, b in zip(rows, rows[1:]):
                assert b["perf.capacity_ah"] <= a["perf.capacity_ah"] + 2e-4
                assert b["perf.energy_wh"] <= a["perf.energy_wh"] + 2e-3
            # 끝까지 좁혀도 전압은 범위 안
            assert lim["lower_min"] <= rows[-1]["perf.mean_voltage_v"] <= lim["upper_max"]


# 공개 전위식(Chen 2020)으로 따로 계산해 설계 문서에 적은 값
@pytest.mark.parametrize("up,remain", [(4.15, 0.983), (4.10, 0.929), (4.00, 0.784), (3.90, 0.682)])
def test_ut161_upper_voltage_matches_published_ocp(up, remain):
    assert 1 - upper_cut(up, 1.10, "nmc811") == pytest.approx(remain, abs=0.03)
    assert rest_voltage(upper_cut(up, 1.10, "nmc811"), 1.10, "nmc811") == pytest.approx(up, abs=1e-6)
    ratio = fixed(upper_v=up)["perf.capacity_ah"] / fixed()["perf.capacity_ah"]
    assert ratio == pytest.approx(remain, abs=0.03)


@pytest.mark.parametrize("kind", KINDS, ids=lambda k: k[2] or k[1])
@pytest.mark.parametrize("mat", MATS)
def test_ut162_reachable_targets(kind, mat):
    ct, m, size = kind
    base = {"cell_type": ct, "stacking_method": m, "can_size": size, "cathode_material": mat}
    r = solve(base)["ranges"]
    for t in (0.1, 0.5, 0.9):
        want = r["wh_l"][0] + (r["wh_l"][1] - r["wh_l"][0]) * t
        # 셀 에너지 목표는 그 에너지밀도에서 닿을 수 있는 10~30층 범위 안에서 고른다
        w = solve({**base, "target_wh_l": want})["ranges"]["wh"]
        for wh in ((w[0] + 0.15 * (w[1] - w[0]), w[0] + 0.85 * (w[1] - w[0])) if ct == "pouch" else (None,)):
            s = solve({**base, "target_wh_l": want, "target_wh": wh})
            f = s["result"]["flat"]
            if t != 0.5 and ("density_max" in s["limits"] or "density_min" in s["limits"]):
                continue  # 층 수가 바뀌며 범위도 바뀐 경우
            assert f["perf.wh_per_l"] == pytest.approx(want, rel=0.005)
            if wh:
                assert not s["limits"]
                assert abs(f["perf.energy_wh"] - wh) <= 0.51 * f["perf.energy_wh"] / s["layers"]


def test_ut163_unreachable_targets():
    r = solve({"target_wh_l": 551, "target_wh": 111, "upper_v": 4.0})
    assert r["limits"] == ["density_max"] and r["style"] == 1.0
    assert r["result"]["flat"]["perf.wh_per_l"] == pytest.approx(r["ranges"]["wh_l"][1], rel=1e-6)
    assert solve({"target_wh_l": 600, "target_wh": 400})["limits"] == ["energy_max"]
    assert solve({"target_wh_l": 100, "target_wh": 1})["limits"] == ["density_min", "energy_min"]
    for bad in ({"upper_v": 4.3}, {"lower_v": 2.0}, {"cathode_material": "lfp", "upper_v": 4.2}):
        with pytest.raises(SimError):
            solve(bad)


@pytest.mark.parametrize("kind", KINDS, ids=lambda k: k[2] or k[1])
@pytest.mark.parametrize("mat", MATS)
def test_it160_machine_conditions_stay_default(kind, mat):
    ct, m, size = kind
    rows = {(a, b) for a, b, *_ in style_rows(ct, m, mat)}
    spec = {"cell_type": ct, "stacking_method": m, "can_size": size, "cathode_material": mat}
    lo, hi = solve(spec)["ranges"]["wh_l"]
    r = solve({**spec, "target_wh_l": lo + 0.8 * (hi - lo)})["result"]
    for step in build_steps(ct, m, mat):
        for s in step.input_specs():
            if (step.id, s.name) not in rows and s.name not in ("n_layers", "can_size"):
                assert r["state"].params[step.id][s.name] == s.default, f"{step.id}.{s.name}"
    assert not r["state"].warnings
    for e, key in (("cathode", "pos"), ("anode", "neg")):
        el = r["state"].electrodes[e]
        assert getattr(r["design"], f"{key}_thickness_um") == pytest.approx(el["loading_mg_cm2"] / el["density_g_cc"] * 10, rel=1e-3)


@pytest.mark.parametrize("mat", MATS)
def test_styles_equal_presets(mat):
    """성향의 양 끝은 이미 있는 고출력형·고에너지형 세트와 같다 (층 수만 20으로 맞춤)."""
    for style, name in ((-1.0, "high_power"), (1.0, "high_energy")):
        req = preset_request(_presets()[name], mat)
        req["conditions"]["lami_stack"] = {"n_layers": 20}
        want = run_full(req)["flat"]
        got = fixed(style, cathode_material=mat)
        assert got == pytest.approx(want, rel=1e-9)


@pytest.mark.parametrize("mat", MATS)
def test_it161_directions(mat):
    lim = SPEC["voltage"][mat]
    a, b = fixed(cathode_material=mat), fixed(cathode_material=mat, upper_v=lim["upper_min"])
    assert b["perf.capacity_ah"] < a["perf.capacity_ah"] and b["perf.energy_wh"] < a["perf.energy_wh"]
    lo, hi = solve({"cathode_material": mat})["ranges"]["wh_l"]
    x, y = (flat(cathode_material=mat, target_wh_l=lo + t * (hi - lo)) for t in (0.2, 0.9))
    assert y["design.pos_thickness_um"] > x["design.pos_thickness_um"]
    assert y["design.pos_porosity"] < x["design.pos_porosity"]
    assert y["perf.retention_2c_pct"] < x["perf.retention_2c_pct"]
    assert fixed(0.0, 25, cathode_material=mat)["perf.energy_wh"] > a["perf.energy_wh"]


@pytest.mark.parametrize("kind", KINDS, ids=lambda k: k[2] or k[1])
def test_breakdown_adds_up(kind):
    from sim.core.chain import mass_breakdown, volume_breakdown
    r = solve({"cell_type": kind[0], "stacking_method": kind[1], "can_size": kind[2]})["result"]
    mass, vol = mass_breakdown(r["state"]), volume_breakdown(r["state"])
    assert sum(mass.values()) == pytest.approx(r["design"].cell_mass_g)
    assert sum(vol.values()) == pytest.approx(r["design"].cell_volume_cm3)
    assert min(mass.values()) > 0 and min(vol.values()) > 0
