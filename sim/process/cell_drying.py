"""셀 진공 건조 (캔형): 주액 전에 젤리롤 속 수분을 뺀다. 식은 N·D의 진공 건조와 같다."""
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_MOIST, S_TEXT, residual_moisture_ppm


class CellDrying(ProcessStep):
    module = "cell_drying"
    stage = "assembly"
    title = "셀 진공 건조"

    def input_specs(self):
        return [
            InputSpec("dry_temp_c", "건조 온도", "°C", 90.0, 40.0, 110.0, 80.0, 100.0, MID_UP),
            InputSpec("dry_time_h", "건조 시간", "h", 24.0, 2.0, 48.0, 12.0, 36.0, ALL_LEVELS),
        ]

    def trend_rows(self):
        return [
            TrendRow("dry_time_h", "cell_drying.residual_moisture_ppm", "down", "시간이 길수록 수분이 더 빠져나감", S_MOIST, 0.9),
            TrendRow("dry_time_h", "formation.gas_idx", "down", "수분이 LiPF6와 반응해 만드는 가스가 줄어듦", S_MOIST, 0.6),
            TrendRow("dry_temp_c", "cell_drying.residual_moisture_ppm", "down", "온도가 높을수록 수분이 빨리 빠짐", S_MOIST, 0.8),
            TrendRow("dry_temp_c", "risk.separator_damage", "up", "분리막이 견디는 온도에 가까워짐", S_TEXT, 0.5),
        ]

    def explain_texts(self):
        return {
            "beginner": "전해액을 넣기 전에 캔 속 젤리롤을 진공으로 말리는 공정이에요. 물기가 남으면 전해액과 만나 가스가 생겨요.",
            "intermediate": "분리막이 이미 함께 감겨 있어서 전극만 말릴 때보다 온도를 낮게 잡고 오래 말려요. 너무 뜨거우면 분리막이 줄어들 수 있어요.",
            "advanced": "잔류 수분 = M_eq + (600−M_eq)·exp(−t/τ), τ = 5h·exp(−(T−110)/30), M_eq = 50·exp(−(T−110)/40) ppm. 분리막 수축 = σ((T−105)/3). 감긴 상태의 확산 지연은 넣지 않은 경향용 식입니다.",
        }

    def compute(self, state, p):
        temp, hours = float(p["dry_temp_c"]), float(p["dry_time_h"])
        moisture = residual_moisture_ppm(temp, hours)
        state.activation["moisture_ppm"] = moisture
        return {"residual_moisture_ppm": M(moisture, "ppm", "trend", S_MOIST)}, [
            R("moisture", sigmoid((moisture - 300.0) / 60.0), "셀 건조 부족으로 수분 잔류", S_MOIST),
            R("separator_damage", sigmoid((temp - 105.0) / 3.0), "건조 온도가 높아 분리막이 수축", S_TEXT),
        ]
