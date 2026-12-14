"""에이징·디개싱: 기간·온도 → 최종 함침도, OCV 선별 신뢰도, 잔류 가스, 용량 보정."""
import math

from sim.core.constants import CELL
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_PROC, S_TEXT


class AgingDegassing(ProcessStep):
    module = "aging_degassing"
    stage = "activation"
    title = "에이징·디개싱"

    def input_specs(self):
        return [
            InputSpec("aging_days", "에이징 기간", "일", 7.0, 1.0, 30.0, 3.0, 14.0, ALL_LEVELS),
            InputSpec("aging_temp_c", "에이징 온도", "°C", 25.0, 15.0, 60.0, 25.0, 45.0, MID_UP),
        ]

    def trend_rows(self):
        return [
            TrendRow("aging_days", "aging_degassing.wetting_final_idx", "up", "시간이 지나며 남은 기공까지 전해액이 스며듦", S_PROC, 0.6),
            TrendRow("aging_days", "aging_degassing.ocv_screen_idx", "up", "오래 둘수록 자가방전 불량 셀을 전압 변화로 가려내기 쉬움", S_PROC, 0.7),
            TrendRow("aging_temp_c", "aging_degassing.wetting_final_idx", "up", "전해액 점도가 낮아져 함침이 빨라짐", S_PROC, 0.5),
            TrendRow("aging_temp_c", "perf.capacity_ah", "down", "고온에서 SEI가 더 자라 리튬이 조금 더 소모됨", S_TEXT, 0.3),
        ]

    def explain_texts(self):
        return {
            "beginner": "포메이션 후 셀을 며칠 보관(에이징)하며 안정시키고, 첫 충전 때 생긴 가스를 빼내고 다시 밀봉(디개싱)하는 공정이에요. 이때 전압이 이상하게 떨어지는 불량 셀도 골라내요.",
            "intermediate": "에이징이 길수록 함침이 완성되고 불량 선별이 정확해지지만 생산 시간이 늘어요. 고온 에이징은 빠르지만 SEI가 더 자라 용량이 조금 줄 수 있어요.",
            "advanced": "최종 함침도 = w + (1−w)(1−exp(−일/τ)), τ = 3일·exp(−(T−25)/20). 용량 보정 = 1 − 0.0015·일·exp((T−25)/15). OCV 선별 신뢰도 = 1 − exp(−일/5). (경향용 경험식)",
        }

    def compute(self, state, p):
        days, temp = float(p["aging_days"]), float(p["aging_temp_c"])
        w = state.activation.get("wetting", 1.0)
        tau = 3.0 * math.exp(-(temp - 25.0) / 20.0)
        w_final = w + (1.0 - w) * (1.0 - math.exp(-days / tau))
        screen = 1.0 - math.exp(-days / 5.0)
        loss = 0.0015 * days * math.exp((temp - 25.0) / 15.0)
        wet_factor = 1.0 - 0.5 * max(0.0, 0.97 - w_final)
        cap_factor = (1.0 - loss) * wet_factor
        residual_gas = state.activation.get("gas", 0.5) * 0.15
        ice = state.activation.get("ice", CELL["ice_ref"])
        ice_scale = ice / CELL["ice_ref"] * cap_factor
        state.activation.update({"wetting_final": w_final, "ocv_screen": screen, "aging_factor": cap_factor,
                                 "ice_scale": ice_scale, "residual_gas": residual_gas})
        outputs = {
            "wetting_final_idx": M(w_final, "", "trend", S_PROC),
            "ocv_screen_idx": M(screen, "", "trend", S_PROC),
            "residual_gas_idx": M(residual_gas, "", "trend", S_TEXT),
            "aging_capacity_factor_pct": M(cap_factor * 100.0, "%", "trend", S_TEXT),
        }
        risks = [R("poor_wetting", sigmoid((0.85 - w_final) / 0.05), "에이징 후에도 함침이 덜 됨", S_PROC)]
        return outputs, risks
