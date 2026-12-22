"""캔 조립 (원통형): 비딩 깊이·크림핑 압력 → 고정·밀봉 정도, 캔 균열·누액 리스크, 셀 외형과 부피."""
import math

from sim.core.constants import CAN_SIZES
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_CYL, S_CYL_GEOM


class CanAssembly(ProcessStep):
    module = "can_assembly"
    stage = "assembly"
    title = "캔 조립 (비딩·크림핑)"

    def input_specs(self):
        return [
            InputSpec("bead_depth_pct", "비딩 깊이", "%", 100.0, 50.0, 160.0, 85.0, 115.0, MID_UP,
                      description="추천 홈 깊이를 100%로 본 상대값"),
            InputSpec("crimp_pressure_pct", "크림핑 압력", "%", 100.0, 50.0, 150.0, 90.0, 110.0, ALL_LEVELS,
                      description="추천 압력을 100%로 본 상대값"),
        ]

    def trend_rows(self):
        return [
            TrendRow("bead_depth_pct", "can_assembly.bead_hold_idx", "up", "홈이 깊을수록 젤리롤과 캡을 단단히 받침", S_CYL, 0.6),
            TrendRow("bead_depth_pct", "risk.can_crack", "up", "홈에서 캔이 더 많이 변형됨", S_CYL, 0.6),
            TrendRow("crimp_pressure_pct", "can_assembly.seal_strength_idx", "up", "캔 끝이 캡을 더 꽉 물음", S_CYL, 0.7),
            TrendRow("crimp_pressure_pct", "risk.leak", "down", "캡과 캔 사이 틈이 줄어듦", S_CYL, 0.7),
        ]

    def explain_texts(self):
        return {
            "beginner": "젤리롤을 캔에 넣고, 목에 홈을 낸 뒤(비딩), 캔 끝을 안으로 말아 뚜껑을 꽉 물게(크림핑) 하는 공정이에요.",
            "intermediate": "비딩 홈은 젤리롤이 흔들리지 않게 잡고 뚜껑을 받쳐요. 너무 깊으면 캔이 갈라질 수 있어요. 크림핑이 약하면 틈이 남아 전해액이 새요.",
            "advanced": "밀봉 지수 = σ((압력−72)/7), 누액 = σ(8·(0.7−밀봉)), 캔 균열 = σ((깊이−135)/7). 부피는 규격의 원기둥으로 계산합니다. 계수는 학습용 가정입니다 (확인 필요).",
        }

    def compute(self, state, p):
        bead, crimp = float(p["bead_depth_pct"]), float(p["crimp_pressure_pct"])
        can = CAN_SIZES[state.assembly["can_size"]]
        d, h = can["diameter_mm"], can["height_mm"]
        volume = math.pi * d * d / 4.0 * h / 1000.0
        hold = sigmoid((bead - 70.0) / 12.0)
        seal = sigmoid((crimp - 72.0) / 7.0)
        state.assembly.update({"cell_thickness_mm": d, "cell_width_mm": d, "cell_length_mm": h, "cell_volume_cm3": volume,
                               "seal_strength": seal, "bead_depth": bead / 100.0})
        outputs = {
            "cell_diameter_mm": M(d, "mm", "medium", S_CYL_GEOM),
            "cell_height_mm": M(h, "mm", "medium", S_CYL_GEOM),
            "cell_volume_cm3": M(volume, "cm³", "medium", S_CYL_GEOM),
            "bead_hold_idx": M(hold, "", "trend", S_CYL),
            "seal_strength_idx": M(seal, "", "trend", S_CYL),
        }
        risks = [
            R("can_crack", sigmoid((bead - 135.0) / 7.0), "비딩 홈이 깊어 캔이 갈라짐", S_CYL),
            R("leak", sigmoid(8.0 * (0.7 - seal)), "크림핑이 약해 캡과 캔 사이에 틈이 남음", S_CYL),
        ]
        return outputs, risks
