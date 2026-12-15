"""PKG (파우치 실링): 실링 온도·시간 → 실링 강도 경향, 누액 리스크, 셀 외형 치수."""
import math

from sim.core.constants import CELL
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, InputSpec, TrendRow
from .common import M, R, S_TEXT


def stack_thickness_mm(state) -> float:
    c, a = state.electrodes["cathode"], state.electrodes["anode"]
    n = state.assembly["n_layers"]
    um = (n * (2 * c["thickness_um"] + CELL["al_foil_um"])
          + (n + 1) * (2 * a["thickness_um"] + CELL["cu_foil_um"])
          + (2 * n + 2) * CELL["separator_um"])
    return um / 1000.0


class Packaging(ProcessStep):
    module = "packaging"
    stage = "assembly"
    title = "PKG (파우치 실링)"

    def input_specs(self):
        return [
            InputSpec("seal_temp_c", "실링 온도", "°C", 185.0, 130.0, 240.0, 170.0, 200.0, ALL_LEVELS),
            InputSpec("seal_time_s", "실링 시간", "s", 3.0, 0.5, 10.0, 2.0, 5.0, ADV),
        ]

    def trend_rows(self):
        return [
            TrendRow("seal_temp_c", "pkg.seal_strength_idx", "up", "실란트(PP)가 충분히 녹아 융착 (너무 높으면 다시 약해짐)", S_TEXT, 0.7),
            TrendRow("seal_temp_c", "risk.leak", "down", "융착이 충분해 틈이 줄어듦", S_TEXT, 0.7),
            TrendRow("seal_time_s", "pkg.seal_strength_idx", "up", "열이 실란트 층까지 충분히 전달됨", S_TEXT, 0.5),
        ]

    def explain_texts(self):
        return {
            "beginner": "쌓은 전극 묶음을 알루미늄 파우치에 넣고 가장자리를 뜨겁게 눌러 붙여 밀봉하는 공정이에요. 덜 붙으면 전해액이 새요.",
            "intermediate": "실링 온도가 너무 낮으면 실란트가 덜 녹아 누액, 너무 높으면 실란트가 밀려나 알루미늄층이 드러나 절연 불량이 생길 수 있어요. 적정 구간이 있어요.",
            "advanced": "실링 강도 = σ((T−165)/6)·(1−0.7·σ((T−215)/6))·(1−exp(−t/1.2)). 셀 두께 = Σ(전극·집전체·분리막) + 파우치 두 겹. 셀 길이 = 음극 세로 + 탭 공간 × 2(양방향 탭) + 실링 폭 × 2 + 여유. (정성 경향, 확인 필요)",
        }

    def compute(self, state, p):
        temp, t = float(p["seal_temp_c"]), float(p["seal_time_s"])
        strength = sigmoid((temp - 165.0) / 6.0) * (1.0 - 0.7 * sigmoid((temp - 215.0) / 6.0)) * (1.0 - math.exp(-t / 1.2))
        leak = sigmoid(8.0 * (0.7 - strength))
        a = state.assembly
        clear = CELL["pouch_clearance_mm"]
        seal = CELL["seal_width_mm"]
        thickness = stack_thickness_mm(state) + 2 * CELL["pouch_foil_mm"]
        width = a["anode_width_mm"] + 2 * clear + 2 * seal
        length = a["anode_height_mm"] + 2 * clear + CELL["tab_ends"] * CELL["tab_space_mm"] + 2 * seal
        volume = width * length * thickness / 1000.0
        a.update({"cell_thickness_mm": thickness, "cell_width_mm": width, "cell_length_mm": length,
                  "cell_volume_cm3": volume, "seal_strength": strength})
        outputs = {
            "seal_strength_idx": M(strength, "", "trend", S_TEXT),
            "cell_thickness_mm": M(thickness, "mm", "medium", S_TEXT),
            "cell_width_mm": M(width, "mm", "medium", S_TEXT),
            "cell_length_mm": M(length, "mm", "medium", S_TEXT),
            "cell_volume_cm3": M(volume, "cm³", "medium", S_TEXT),
        }
        risks = [
            R("leak", leak, "실링 강도 부족", S_TEXT),
            R("seal_insulation", sigmoid((temp - 210.0) / 5.0), "실링 온도가 높아 실란트가 밀려남", S_TEXT),
        ]
        return outputs, risks
