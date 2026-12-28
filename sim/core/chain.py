"""ProcessChain: 공정 조건 → 공정별 결과 + CellDesign."""
from __future__ import annotations

import math
from typing import Any

from .constants import CAN_SIZES, CATHODES, CELL, CYLINDER, DEFAULT_CATHODE
from .electrochem import q_neg_total_ah_m2, q_pos_window_ah_m2
from .state import CellDesign, CellState


class SimError(Exception):
    """API 오류 형식(docs/api.md Error)으로 바로 바꿀 수 있는 예외."""

    def __init__(self, code: str, message: str, field: str | None = None, allowed: Any = None):
        super().__init__(message)
        self.code, self.message, self.field, self.allowed = code, message, field, allowed

    def to_dict(self) -> dict:
        return {"error": {"code": self.code, "field": self.field, "message": self.message, "allowed": self.allowed}}


class ProcessChain:
    def __init__(self, cell_type: str = "pouch", stacking_method: str | None = None,
                 cathode_material: str = DEFAULT_CATHODE):
        from sim.process.registry import CHAINS, all_step_ids, build_steps
        if cell_type not in CHAINS:
            raise SimError("not_implemented", f"'{cell_type}' 형식은 아직 준비 중입니다 (05_formats 단계)", "cell_type",
                           list(CHAINS))
        stacking_method = stacking_method or next(iter(CHAINS[cell_type]))  # 형식의 첫 방식이 기본값
        if stacking_method not in CHAINS[cell_type]:
            raise SimError("unknown_step", f"적층 방식 '{stacking_method}'을(를) 모릅니다", "stacking_method",
                           list(CHAINS[cell_type]))
        if cathode_material not in CATHODES:
            raise SimError("unknown_input", f"양극재 '{cathode_material}'을(를) 모릅니다", "cathode_material", list(CATHODES))
        self.cathode_material = cathode_material
        self.cell_type = cell_type
        self.stacking_method = stacking_method
        self.steps = build_steps(cell_type, stacking_method, cathode_material)
        self.known_ids = set(all_step_ids(cell_type))

    # ---------- 검증 ----------
    def resolve(self, conditions: dict[str, dict[str, Any]] | None) -> tuple[dict[str, dict[str, Any]], list[str]]:
        """기본값을 채우고 하드 한계를 검사한다. 추천 범위 밖은 경고로 돌려준다."""
        conditions = conditions or {}
        for sid in conditions:
            if sid not in self.known_ids:
                raise SimError("unknown_step", f"공정 '{sid}'을(를) 모릅니다", sid, sorted(self.known_ids))
        resolved, warnings = {}, []
        for step in self.steps:
            given = conditions.get(step.id, {}) or {}
            specs = {s.name: s for s in step.input_specs()}
            for key in given:
                if key not in specs:
                    raise SimError("unknown_input", f"{step.name}에 '{key}' 조건이 없습니다", f"{step.id}.{key}",
                                   sorted(specs))
            p = {}
            for name, spec in specs.items():
                v = given.get(name)
                if v is None:
                    p[name] = spec.default
                    continue
                field = f"{step.id}.{name}"
                if spec.kind == "choice":
                    if v not in spec.choices:
                        raise SimError("out_of_range", f"{spec.label}은(는) {spec.choices} 중 하나여야 합니다", field,
                                       spec.choices)
                    p[name] = v
                    continue
                try:
                    num = float(v)
                except (TypeError, ValueError):
                    raise SimError("out_of_range", f"{spec.label}은(는) 숫자여야 합니다", field, [spec.min, spec.max])
                if num < spec.min or num > spec.max:
                    raise SimError("out_of_range", f"{spec.label}이(가) 허용 범위 밖입니다", field, [spec.min, spec.max])
                if spec.kind == "int":
                    num = int(round(num))
                p[name] = num
                if spec.rec_min is not None and not (spec.rec_min <= num <= spec.rec_max):
                    warnings.append(f"{step.name} {spec.label}이(가) 추천 범위({spec.rec_min}~{spec.rec_max} {spec.unit}) 밖입니다")
            resolved[step.id] = p
        return resolved, warnings

    # ---------- 실행 ----------
    def run(self, conditions: dict[str, dict[str, Any]] | None) -> CellState:
        resolved, warnings = self.resolve(conditions)
        state = CellState(cell_type=self.cell_type, stacking_method=self.stacking_method,
                          cathode_material=self.cathode_material)
        state.warnings.extend(warnings)
        for step in self.steps:
            step.run(state, resolved[step.id])
        state.step_risks["cell"] = cell_risks(state, self.to_design(state))
        return state

    @staticmethod
    def to_design(state: CellState) -> CellDesign:
        c, a = state.electrodes["cathode"], state.electrodes["anode"]
        s, act = state.assembly, state.activation
        pos_eps_act = (1 - c["porosity"]) * c["active_share"]
        neg_eps_act = (1 - a["porosity"]) * a["active_share"]
        np_ratio = q_neg_total_ah_m2(a["thickness_um"], neg_eps_act) / q_pos_window_ah_m2(
            c["thickness_um"], pos_eps_act, state.cathode_material)
        return CellDesign(
            pos_thickness_um=c["thickness_um"], pos_porosity=c["porosity"], pos_active_share=c["active_share"],
            pos_radius_um=c["radius_um"], neg_thickness_um=a["thickness_um"], neg_porosity=a["porosity"],
            neg_active_share=a["active_share"], neg_radius_um=a["radius_um"], np_ratio=np_ratio,
            sheet_width_mm=s["sheet_width_mm"], sheet_height_mm=s["sheet_height_mm"], n_layers=s["n_layers"],
            ice_scale=act["ice_scale"], cell_mass_g=cell_mass_g(state), cell_volume_cm3=s["cell_volume_cm3"],
            cell_thickness_mm=s["cell_thickness_mm"], electrolyte_g=act["electrolyte_g"],
            cathode_material=state.cathode_material,
        )


def mass_breakdown(state: CellState) -> dict[str, float]:
    """셀 무게 구성 [g]. 합이 셀 무게다. case = 외장(파우치·탭, 원통형은 캔·캡·집전판)."""
    c, a, s = state.electrodes["cathode"], state.electrodes["anode"], state.assembly
    um = 1e-4  # cm
    area_c = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0  # cm2
    area_a = s["anode_width_mm"] * s["anode_height_mm"] / 100.0
    if state.cell_type == "cylindrical":  # 전극은 양면 띠 한 장씩
        can = CAN_SIZES[s["can_size"]]
        n_c = n_a = 1
        area_s, n_s = s["anode_width_mm"] * s["separator_height_mm"] / 100.0, 2
        ro = can["diameter_mm"] / 2.0
        ri = ro - can["wall_mm"]
        shell = math.pi * (ro ** 2 - ri ** 2) * can["height_mm"] + math.pi * ro ** 2 * can["base_mm"]  # mm3
        discs = math.pi * (s["roll_diameter_mm"] / 2.0) ** 2 * can["disc_mm"] * (CELL["al_density"] + CELL["cu_density"]) / 1000.0
        case = shell * CYLINDER["can_density"] / 1000.0 + can["cap_g"] + discs
    else:
        n_c, n_a = s["n_layers"], s["n_layers"] + 1
        area_s, n_s = area_a, 2 * n_c + 2
        pouch_area = s["cell_width_mm"] * s["cell_length_mm"] / 100.0
        case = CELL["tab_mass_g_per_cm2_sheet"] * area_c + 2 * pouch_area * CELL["pouch_foil_mm"] / 10.0 * CELL["pouch_density"]
    return {
        "cathode_coat": c["loading_mg_cm2"] * area_c * 2 * n_c / 1000.0,
        "anode_coat": a["loading_mg_cm2"] * area_a * 2 * n_a / 1000.0,
        "foils": (CELL["al_foil_um"] * um * CELL["al_density"] * area_c * n_c
                  + CELL["cu_foil_um"] * um * CELL["cu_density"] * area_a * n_a),
        "separator": CELL["separator_um"] * um * (1 - CELL["separator_porosity"]) * CELL["separator_density"] * area_s * n_s,
        "electrolyte": state.activation["electrolyte_g"],
        "case": case,
    }


def volume_breakdown(state: CellState) -> dict[str, float]:
    """셀 외형 부피 구성 [cm3]. case = 외장과 빈 공간(나머지). 전해액은 전극과 분리막의 구멍 안에 있어 따로 세지 않는다."""
    c, a, s = state.electrodes["cathode"], state.electrodes["anode"], state.assembly
    um = 1e-4
    area_c = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0
    area_a = s["anode_width_mm"] * s["anode_height_mm"] / 100.0
    if state.cell_type == "cylindrical":
        n_c = n_a = 1
        area_s, n_s = s["anode_width_mm"] * s["separator_height_mm"] / 100.0, 2
    else:
        n_c, n_a = s["n_layers"], s["n_layers"] + 1
        area_s, n_s = area_a, 2 * n_c + 2
    out = {
        "cathode_coat": c["thickness_um"] * um * area_c * 2 * n_c,
        "anode_coat": a["thickness_um"] * um * area_a * 2 * n_a,
        "foils": CELL["al_foil_um"] * um * area_c * n_c + CELL["cu_foil_um"] * um * area_a * n_a,
        "separator": CELL["separator_um"] * um * area_s * n_s,
    }
    out["case"] = s["cell_volume_cm3"] - sum(out.values())
    return out


def cell_mass_g(state: CellState) -> float:
    return sum(mass_breakdown(state).values())


def flatten_state(state: CellState) -> dict[str, float]:
    """공정 출력과 리스크를 평탄화: 'cathode.rs.porosity', 'risk.short_circuit'."""
    flat = {}
    for sid, outs in state.outputs.items():
        for name, m in outs.items():
            flat[f"{sid}.{name}"] = m.value
    for r in state.merged_risks():
        flat[f"risk.{r.id}"] = r.score
    return flat


def cell_risks(state: CellState, design: CellDesign) -> list:
    """셀 전체 설계로 판단하는 리스크: 리튬 석출 (N/P, 음극 공극률, 오버행)."""
    from sim.core.mathutil import sigmoid
    from sim.core.types import Risk
    p_np = sigmoid((1.02 - design.np_ratio) / 0.025)
    p_por = sigmoid((0.24 - design.neg_porosity) / 0.02)
    p_oh = state.assembly.get("plating_overhang", 0.0)
    score = 1.0 - (1.0 - p_np) * (1.0 - p_por) * (1.0 - p_oh)
    causes = [c for c, v in (("N/P 비 부족", p_np), ("음극 공극률 낮음", p_por), ("오버행 마진 부족", p_oh)) if v > 0.2]
    return [Risk("lithium_plating", score, ", ".join(causes) or "N/P·음극 공극률·오버행 종합", ["korthauer2018", "singh2015"])]
