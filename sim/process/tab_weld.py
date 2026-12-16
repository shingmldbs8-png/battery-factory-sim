"""탭 용접: 여러 장의 탭을 모아 바깥 리드에 붙인다. 용접 에너지 → 접합 저항 배율, 용접 손상 리스크.

경향용 식이다. 100%(추천값)에서 저항이 가장 낮고, 계수 크기는 학습용 가정이다 (확인 필요).
"""
from sim.core.mathutil import clamp, sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, InputSpec, TrendRow
from .common import M, R, S_WELD

UNDER_GAIN = 0.6  # 덜 붙었을 때 저항 증가 (에너지 부족 비율의 제곱에 곱함)
OVER_GAIN = 0.2   # 과하게 붙였을 때 저항 증가


def resistance_factor(energy_pct: float) -> float:
    """DCIR에 곱하는 배율. 100%에서 정확히 1."""
    under = max(0.0, 100.0 - energy_pct) / 100.0
    over = max(0.0, energy_pct - 100.0) / 100.0
    return 1.0 + UNDER_GAIN * under * under + OVER_GAIN * over * over


class TabWeld(ProcessStep):
    module = "tab_weld"
    stage = "assembly"
    title = "탭 용접"

    def input_specs(self):
        return [
            InputSpec("weld_energy_pct", "용접 에너지", "%", 100.0, 50.0, 150.0, 90.0, 110.0, ALL_LEVELS,
                      description="추천 에너지를 100%로 본 상대값. 실제 조건은 호일 두께·장 수·장비마다 다름"),
        ]

    def trend_rows(self):
        return [
            TrendRow("weld_energy_pct", "tab_weld.weld_area_idx", "up", "에너지가 클수록 붙는 면적이 넓어짐", S_WELD, 0.7),
            TrendRow("weld_energy_pct", "perf.dcir_mohm", "down",
                     "붙은 면적이 넓어 전류가 잘 지나감 (100%를 넘으면 호일이 상해 다시 조금 커짐)", S_WELD, 0.4),
            TrendRow("weld_energy_pct", "risk.weld_damage", "up", "에너지가 지나치면 얇은 호일이 찢어지거나 갈라짐", S_WELD, 0.6),
        ]

    def explain_texts(self):
        return {
            "beginner": "여러 장의 얇은 탭을 한 묶음으로 모아 두꺼운 리드에 붙이는 공정이에요. 잘 붙어야 전기가 막힘 없이 나가요.",
            "intermediate": "용접 에너지가 모자라면 붙은 면적이 작아 저항이 커지고, 지나치면 얇은 호일이 찢어지거나 갈라져요. 그래서 알맞은 구간이 있어요.",
            "advanced": "저항 배율 = 1 + 0.6·(부족 비율)² + 0.2·(과다 비율)², 100%에서 1. 손상 리스크 = σ((E−125)/6). 부족·과다에 알맞은 구간이 있다는 경향만 공개 논문에서 가져왔고 계수는 학습용 가정입니다.",
        }

    def compute(self, state, p):
        energy = float(p["weld_energy_pct"])
        factor = resistance_factor(energy)
        area = clamp(sigmoid((energy - 70.0) / 12.0), 0.0, 1.0)
        state.assembly["weld_factor"] = factor
        outputs = {
            "weld_area_idx": M(area, "", "trend", S_WELD, "1에 가까울수록 고르게 붙음"),
            "weld_resistance_rel": M(factor, "배", "trend", S_WELD, "1 = 추천 에너지로 용접한 셀"),
        }
        risks = [R("weld_damage", sigmoid((energy - 125.0) / 6.0), "용접 에너지가 지나쳐 탭 호일이 상함", S_WELD)]
        return outputs, risks
