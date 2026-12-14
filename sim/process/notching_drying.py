"""N·D (노칭·진공건조): 시트 크기·노칭 방식·진공 건조 → 버·분진 리스크, 잔류 수분."""
import math

from sim.core.constants import CELL, SHEET_SIZES
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_LASER, S_MOIST, S_OVERVIEW, S_TEXT


class NotchingDrying(ProcessStep):
    module = "notching_drying"
    stage = "assembly"
    title = "N·D (노칭·진공건조)"

    def input_specs(self):
        return [
            InputSpec("sheet_size", "셀 크기", "", "M", levels=ALL_LEVELS, kind="choice", choices=list(SHEET_SIZES),
                      description="양극 시트 가로×세로: S 60×80, M 100×200, L 100×300 mm (일반 예시 규격)"),
            InputSpec("notching_method", "노칭 방식", "", "laser", levels=MID_UP, kind="choice", choices=["laser", "die"],
                      description="laser: 레이저 절단 / die: 금형 타발"),
            InputSpec("vacuum_dry_temp_c", "진공 건조 온도", "°C", 110.0, 60.0, 150.0, 90.0, 130.0, MID_UP),
            InputSpec("vacuum_dry_time_h", "진공 건조 시간", "h", 12.0, 1.0, 48.0, 6.0, 24.0, ALL_LEVELS),
        ]

    def trend_rows(self):
        return [
            TrendRow("vacuum_dry_time_h", "nd.residual_moisture_ppm", "down", "시간이 길수록 전극 속 수분이 더 빠져나감", S_MOIST, 0.9),
            TrendRow("vacuum_dry_time_h", "formation.gas_idx", "down", "수분이 LiPF6와 반응해 HF·가스를 만드는 양이 줄어듦", S_MOIST, 0.6),
            TrendRow("vacuum_dry_temp_c", "nd.residual_moisture_ppm", "down", "온도가 높을수록 수분 확산·증발이 빠름", S_MOIST, 0.8),
            TrendRow("vacuum_dry_temp_c", "risk.binder_damage", "up", "바인더 내열 한계에 가까워짐", S_TEXT, 0.5),
        ]

    def explain_texts(self):
        return {
            "beginner": "전극을 셀 모양대로 오려내고(노칭), 진공 오븐에서 남은 물기를 완전히 말리는 공정이에요. 물이 남으면 전해액과 반응해 가스가 생겨요.",
            "intermediate": "레이저 노칭은 칼날 마모가 없어 버가 적지만 열·스패터가 생기고, 금형은 빠르지만 금형이 닳으면 버가 늘어요. 진공 건조는 온도와 시간을 늘릴수록 수분이 줄지만 너무 뜨거우면 바인더가 상해요.",
            "advanced": "잔류 수분 M(t) = M_eq + (M0 - M_eq)·exp(-t/τ), τ = 5h·exp(-(T-110)/30), M_eq = 50ppm·exp(-(T-110)/40), M0 = 600 ppm (경험식, 경향용).",
        }

    def compute(self, state, p):
        temp = float(p["vacuum_dry_temp_c"])
        hours = float(p["vacuum_dry_time_h"])
        m0 = 600.0
        m_eq = 50.0 * math.exp(-(temp - 110.0) / 40.0)
        tau = 5.0 * math.exp(-(temp - 110.0) / 30.0)
        moisture = m_eq + (m0 - m_eq) * math.exp(-hours / tau)
        laser = p["notching_method"] == "laser"
        burr = 0.12 if laser else 0.30
        dust = 0.30 if laser else 0.15
        w, h = SHEET_SIZES[p["sheet_size"]]
        oh = CELL["design_overhang_mm"]
        state.assembly.update({"sheet_width_mm": w, "sheet_height_mm": h, "anode_width_mm": w + 2 * oh,
                               "anode_height_mm": h + 2 * oh, "notch_burr": burr, "notch_dust": dust,
                               "sheet_size": p["sheet_size"]})
        state.activation["moisture_ppm"] = moisture
        outputs = {
            "sheet_width_mm": M(w, "mm", "medium", S_TEXT),
            "sheet_height_mm": M(h, "mm", "medium", S_TEXT),
            "residual_moisture_ppm": M(moisture, "ppm", "trend", S_MOIST),
        }
        risks = [
            R("burr", burr, "레이저 노칭은 버가 적음" if laser else "금형 타발 단면에 버 발생", S_LASER),
            R("dust", dust, "레이저 절단 스패터" if laser else "타발 분진", S_LASER),
            R("binder_damage", sigmoid((temp - 140.0) / 4.0), "진공 건조 온도가 바인더 내열 한계에 가까움", S_TEXT),
            R("moisture", sigmoid((moisture - 300.0) / 60.0), "진공 건조 부족으로 수분 잔류", S_MOIST),
        ]
        return outputs, risks
