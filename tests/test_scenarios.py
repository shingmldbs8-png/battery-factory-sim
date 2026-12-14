"""AT-2 경향 시나리오 TS-01~14 (docs/design/01_requirements.md)."""
import pytest

from sim.engine import run_full

UP, DOWN = "up", "down"

# (ID, 공정, 입력, 낮은 값, 높은 값, [(지표, 방향)], 적층 방식)
SCENARIOS = [
    ("TS-01", "cathode.rs", "line_load_n_mm", 400, 1100,
     [("cathode.rs.porosity", DOWN), ("perf.wh_per_l", UP), ("perf.retention_2c_pct", DOWN)], "lami_stack"),
    ("TS-02", "cathode.coating", "target_loading_mg_cm2", 15, 25,
     [("perf.capacity_ah", UP), ("perf.retention_2c_pct", DOWN)], "lami_stack"),
    ("TS-03", "lami_stack", "align_tol_mm", 0.1, 0.9,
     [("lami_stack.overhang_margin_mm", DOWN), ("risk.short_circuit", UP)], "lami_stack"),
    ("TS-04", "nd", "vacuum_dry_time_h", 4, 24,
     [("nd.residual_moisture_ppm", DOWN), ("formation.gas_idx", DOWN)], "lami_stack"),
    ("TS-05", "cathode.coating", "drying_temp_c", 90, 140,
     [("risk.binder_migration", UP), ("risk.coating_crack", UP)], "lami_stack"),
    ("TS-06", "cathode.mixing", "solid_content_pct", 65, 78,
     [("cathode.mixing.slurry_viscosity_rel", UP)], "lami_stack"),
    ("TS-07", "cathode.mixing", "mix_time_min", 20, 120,
     [("cathode.mixing.dispersion_idx", UP), ("risk.agglomeration", DOWN)], "lami_stack"),
    ("TS-08", "cathode.mixing", "conductive_pct", 1.5, 5.0,
     [("perf.retention_2c_pct", UP), ("perf.wh_per_kg", DOWN)], "lami_stack"),
    ("TS-09", "cathode.mixing", "binder_pct", 2.0, 5.0,
     [("risk.coating_crack", DOWN), ("perf.capacity_ah", DOWN)], "lami_stack"),
    ("TS-10", "formation", "c_rate", 0.05, 0.5,
     [("formation.ice_pct", DOWN), ("formation.gas_idx", UP), ("perf.cycle_life_80", DOWN)], "lami_stack"),
    ("TS-11", "filling", "electrolyte_g_ah", 1.3, 2.2,
     [("filling.wetting_idx", UP), ("perf.cycle_life_80", UP), ("perf.wh_per_kg", DOWN)], "lami_stack"),
    ("TS-12", "lami_stack", "n_layers", 10, 30,
     [("perf.capacity_ah", UP), ("pkg.cell_thickness_mm", UP)], "lami_stack"),
    ("TS-13", "pkg", "seal_temp_c", 160, 185,  # 낮은 값 → 높은 값 (추천 범위 아래에서 올림)
     [("pkg.seal_strength_idx", UP), ("risk.leak", DOWN)], "lami_stack"),
    ("TS-14", "cathode.coating", "coating_speed_m_min", 10, 45,
     [("cathode.coating.loading_cv_pct", UP), ("risk.residual_solvent", UP)], "lami_stack"),
    # 추가: AZS 체인에서도 같은 경향
    ("TS-15", "azs", "align_tol_mm", 0.1, 0.9, [("risk.short_circuit", UP)], "azs"),
    ("TS-16", "anode.rs", "line_load_n_mm", 200, 800,
     [("anode.rs.porosity", DOWN), ("perf.wh_per_l", UP), ("risk.lithium_plating", UP)], "lami_stack"),
]


def flat(method, step, name, value):
    return run_full({"stacking_method": method, "conditions": {step: {name: value}}})["flat"]


@pytest.mark.parametrize("sid,step,name,lo,hi,checks,method", SCENARIOS, ids=[s[0] for s in SCENARIOS])
def test_trend_scenario(sid, step, name, lo, hi, checks, method):
    a, b = flat(method, step, name, lo), flat(method, step, name, hi)
    for metric, direction in checks:
        if direction == UP:
            assert b[metric] > a[metric], f"{sid} {metric}: {a[metric]} → {b[metric]} (기대 ↑)"
        else:
            assert b[metric] < a[metric], f"{sid} {metric}: {a[metric]} → {b[metric]} (기대 ↓)"
