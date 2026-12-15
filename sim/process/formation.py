"""포메이션: 첫 충방전 C-rate·컷오프·온도 → ICE, SEI 품질, 가스량 경향."""
import math

from sim.core.constants import CATHODES, CELL
from sim.core.mathutil import clamp, sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_LIFE, S_MOIST, S_SEI, S_TEXT


class Formation(ProcessStep):
    module = "formation"
    stage = "activation"
    title = "포메이션 (첫 충방전)"

    def input_specs(self):
        return self.for_material([
            InputSpec("c_rate", "포메이션 C-rate", "C", 0.1, 0.02, 1.0, 0.05, 0.2, ALL_LEVELS,
                      description="첫 충전 전류. 0.1C = 10시간에 다 채우는 속도"),
            InputSpec("cutoff_v", "충전 컷오프 전압", "V", 4.2, 3.9, 4.4, 4.1, 4.2, ADV),
            InputSpec("temp_c", "포메이션 온도", "°C", 25.0, 15.0, 60.0, 25.0, 45.0, MID_UP),
        ])

    def trend_rows(self):
        return [
            TrendRow("c_rate", "formation.ice_pct", "down",
                     "빠르게 만든 SEI는 덜 치밀해 리튬을 더 소모하는 경향 (논문마다 차이, 확인 필요)", S_SEI, 0.6),
            TrendRow("c_rate", "formation.gas_idx", "up", "빠른 전해액 환원 반응으로 가스가 늘어남", S_SEI, 0.5),
            TrendRow("c_rate", "perf.cycle_life_80", "down", "SEI 품질이 낮아 사이클 중 리튬 소모가 큼", S_LIFE, 0.5),
            TrendRow("temp_c", "formation.gas_idx", "up", "온도가 높을수록 부반응이 빨라짐", S_SEI, 0.4),
            TrendRow("cutoff_v", "formation.gas_idx", "up", "높은 전압에서 전해액 산화", S_TEXT, 0.4),
        ]

    def explain_texts(self):
        return {
            "beginner": "처음으로 천천히 충전해 음극 표면에 얇은 보호막(SEI)을 만드는 공정이에요. 이 막이 잘 만들어져야 오래 쓰는 배터리가 돼요.",
            "intermediate": "첫 충전에서 리튬 일부가 SEI를 만드는 데 쓰여 돌아오지 않아요. 그래서 첫 방전 용량/첫 충전 용량(ICE)이 100%보다 낮아요. 천천히 할수록 ICE와 수명에 유리한 경향이 있지만 시간이 오래 걸려요.",
            "advanced": "ICE = 0.88 − 0.025·log2(C/0.1) − 0.10·(1−함침도) − 0.02·(수분/100−1) − 0.0008·(T−25) − 0.1·max(0, V−기준 전압). 기준 전압은 NMC811 4.2 V, LFP 3.6 V. 기준 0.88은 계산표(Chen2020 셀)의 기준값으로 둔 가정입니다.",
        }

    def compute(self, state, p):
        c_rate, vcut, temp = float(p["c_rate"]), float(p["cutoff_v"]), float(p["temp_c"])
        v_ref = CATHODES[state.cathode_material]["upper_cutoff_v"]  # 이 전압을 넘으면 부반응이 급증
        wetting = state.activation.get("wetting", 1.0)
        moisture = state.activation.get("moisture_ppm", 100.0)
        ice = (CELL["ice_ref"] - 0.025 * math.log2(c_rate / 0.1) - 0.10 * (1.0 - wetting)
               - 0.02 * (moisture / 100.0 - 1.0) - 0.0008 * (temp - 25.0) - 0.1 * max(0.0, vcut - v_ref))
        ice = clamp(ice, 0.6, 0.95)
        sei = clamp(1.0 - 0.12 * math.log2(c_rate / 0.1) - 0.3 * (1.0 - wetting), 0.3, 1.3)
        gas = (0.2 * math.sqrt(c_rate / 0.1) + 0.3 * moisture / 100.0 + 0.01 * (temp - 25.0)
               + (0.5 if vcut > v_ref else 0.1) * (vcut - v_ref) / 0.1)
        state.activation.update({"ice": ice, "sei_quality": sei, "gas": gas})
        outputs = {
            "ice_pct": M(ice * 100.0, "%", "trend", S_SEI),
            "sei_quality_idx": M(sei, "", "trend", S_SEI, "1 = 기준 조건"),
            "gas_idx": M(gas, "", "trend", S_SEI + S_MOIST, "0.5 = 기준 조건"),
        }
        risks = [R("gas", sigmoid((gas - 0.9) / 0.15), "빠른 포메이션·수분·높은 온도로 가스 증가", S_SEI)]
        return outputs, risks
