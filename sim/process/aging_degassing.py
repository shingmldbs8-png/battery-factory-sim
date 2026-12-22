"""고온·상온 에이징과 디개싱: 기간·온도 → 최종 함침도, OCV 선별 신뢰도, 잔류 가스, 용량 보정."""
import math

from sim.core.constants import CELL
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_HOT, S_PROC, S_TEXT


def wet_more(w: float, days: float, temp: float) -> float:
    """기간·온도만큼 더 스며든 함침도."""
    tau = 3.0 * math.exp(-(temp - 25.0) / 20.0)
    return w + (1.0 - w) * (1.0 - math.exp(-days / tau))


def sei_loss(days: float, temp: float) -> float:
    """보관 중 SEI가 자라 줄어드는 용량 비율."""
    return 0.0015 * days * math.exp((temp - 25.0) / 15.0)


class AgingDegassing(ProcessStep):
    module = "aging_degassing"
    stage = "activation"
    title = "에이징·디개싱"

    @property
    def is_can(self) -> bool:
        return self.cell_type == "cylindrical"

    @property
    def name(self) -> str:
        return "에이징 (밀봉 상태)" if self.is_can else self.title

    def input_specs(self):
        return [
            InputSpec("hot_days", "고온 에이징 기간", "일", 1.0, 0.0, 3.0, 0.0, 2.0, MID_UP,
                      description="따뜻한 곳에 먼저 두는 기간. 0이면 고온 에이징을 건너뜀"),
            InputSpec("hot_temp_c", "고온 에이징 온도", "°C", 45.0, 30.0, 60.0, 35.0, 50.0, ADV),
            InputSpec("aging_days", "상온 에이징 기간", "일", 7.0, 1.0, 30.0, 3.0, 14.0, ALL_LEVELS),
            InputSpec("aging_temp_c", "상온 에이징 온도", "°C", 25.0, 15.0, 60.0, 25.0, 45.0, MID_UP),
        ]

    def trend_rows(self):
        return [
            TrendRow("hot_days", "aging_degassing.wetting_final_idx", "up", "따뜻하면 전해액이 묽어져 더 빨리 스며듦", S_HOT, 0.4),
            TrendRow("hot_days", "perf.capacity_ah", "down", "고온에서 SEI가 더 자라 리튬이 조금 더 소모됨", S_TEXT, 0.3),
            TrendRow("hot_temp_c", "aging_degassing.wetting_final_idx", "up", "온도가 높을수록 전해액이 묽어짐", S_HOT, 0.3),
            TrendRow("hot_temp_c", "perf.capacity_ah", "down", "온도가 높을수록 SEI가 빨리 자람", S_TEXT, 0.3),
            TrendRow("aging_days", "aging_degassing.wetting_final_idx", "up", "시간이 지나며 남은 기공까지 전해액이 스며듦", S_PROC, 0.6),
            TrendRow("aging_days", "aging_degassing.ocv_screen_idx", "up", "오래 둘수록 자가방전 불량 셀을 전압 변화로 가려내기 쉬움", S_PROC, 0.7),
            TrendRow("aging_temp_c", "aging_degassing.wetting_final_idx", "up", "전해액 점도가 낮아져 함침이 빨라짐", S_PROC, 0.5),
            TrendRow("aging_temp_c", "perf.capacity_ah", "down", "고온에서 SEI가 더 자라 리튬이 조금 더 소모됨", S_TEXT, 0.3),
        ]

    def explain_texts(self):
        if self.is_can:
            return {
                "beginner": "첫 충전 뒤 셀을 따뜻한 곳과 상온에 며칠 보관하며 안정시키는 공정이에요. 캔은 이미 막혀 있어서 가스를 따로 빼지 않아요. 전압이 이상하게 떨어지는 불량 셀도 골라내요.",
                "intermediate": "에이징이 길수록 함침이 완성되고 불량 선별이 정확해지지만 생산 시간이 늘어요. 파우치처럼 가스를 빼는 단계가 없어서, 앞에서 수분을 잘 말리고 천천히 충전해 가스를 적게 만드는 것이 중요해요.",
                "advanced": "함침도와 용량 보정 식은 파우치와 같습니다. 캔 속 가스 지수 = 포메이션 가스 지수 (빼내는 단계가 없어 줄이지 않음). 실제 포메이션과 밀봉의 앞뒤는 회사마다 다를 수 있습니다 (확인 필요).",
            }
        return {
            "beginner": "첫 충전 뒤 셀을 따뜻한 곳과 상온에 며칠 보관(에이징)하며 안정시키고, 첫 충전 때 생긴 가스를 빼내고 다시 밀봉(디개싱)하는 공정이에요. 이때 전압이 이상하게 떨어지는 불량 셀도 골라내요.",
            "intermediate": "에이징이 길수록 함침이 완성되고 불량 선별이 정확해지지만 생산 시간이 늘어요. 고온 에이징은 빠르지만 SEI가 더 자라 용량이 조금 줄 수 있어요.",
            "advanced": "함침도 = w + (1−w)(1−exp(−일/τ)), τ = 3일·exp(−(T−25)/20)을 고온·상온 순서로 두 번 적용. 용량 보정 = 1 − Σ 0.0015·일·exp((T−25)/15). OCV 선별 신뢰도 = 1 − exp(−일/5). (경향용 경험식)",
        }

    def compute(self, state, p):
        days, temp = float(p["aging_days"]), float(p["aging_temp_c"])
        w = state.activation.get("wetting", 1.0)
        hot_days, hot_temp = float(p["hot_days"]), float(p["hot_temp_c"])
        w_hot = wet_more(w, hot_days, hot_temp)  # 고온 → 상온 순서
        w_final = wet_more(w_hot, days, temp)
        screen = 1.0 - math.exp(-days / 5.0)
        loss = sei_loss(days, temp) + sei_loss(hot_days, hot_temp)
        wet_factor = 1.0 - 0.5 * max(0.0, 0.97 - w_final)
        cap_factor = (1.0 - loss) * wet_factor
        gas_key = "can_gas_idx" if self.is_can else "residual_gas_idx"
        residual_gas = state.activation.get("gas", 0.5) * (1.0 if self.is_can else 0.15)  # 캔은 가스를 빼지 않는다
        ice = state.activation.get("ice", CELL["ice_ref"])
        ice_scale = ice / CELL["ice_ref"] * cap_factor
        state.activation.update({"wetting_final": w_final, "ocv_screen": screen, "aging_factor": cap_factor,
                                 "ice_scale": ice_scale, "residual_gas": residual_gas})
        outputs = {
            "wetting_final_idx": M(w_final, "", "trend", S_PROC),
            "ocv_screen_idx": M(screen, "", "trend", S_PROC),
            gas_key: M(residual_gas, "", "trend", S_TEXT),
            "aging_capacity_factor_pct": M(cap_factor * 100.0, "%", "trend", S_TEXT),
        }
        risks = [R("poor_wetting", sigmoid((0.85 - w_final) / 0.05), "에이징 후에도 함침이 덜 됨", S_PROC)]
        return outputs, risks
