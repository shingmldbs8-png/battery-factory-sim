"""라미·스택, 라미·폴딩, AZS(Z-스태킹 + 히트프레스) 공통 계산."""
from sim.core.constants import CELL
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_OVERVIEW, S_TEXT


def short_risk(state, align_tol: float) -> float:
    """정렬 불량 + 버 + 분진을 독립 사건으로 합친 단락 리스크."""
    p_align = sigmoid((align_tol - 0.9) / 0.12)
    burrs = [state.electrodes["cathode"].get("burr", 0.0), state.electrodes["anode"].get("burr", 0.0),
             state.assembly.get("notch_burr", 0.0)]
    keep = 1.0 - p_align
    for b in burrs:
        keep *= 1.0 - 0.3 * b
    keep *= 1.0 - 0.2 * state.assembly.get("notch_dust", 0.0)
    return 1.0 - keep


class StackBase(ProcessStep):
    stage = "assembly"
    temp_key = "lami_temp_c"
    press_key = "lami_pressure_mpa"

    def common_specs(self, default_tol: float):
        return [
            InputSpec("n_layers", "양극 적층 수", "장", 20, 1, 60, 10, 30, ALL_LEVELS, kind="int",
                      description="양면 코팅 양극 시트 수. 음극은 한 장 더 많음"),
            InputSpec("align_tol_mm", "정렬 공차", "mm", default_tol, 0.05, 1.5, 0.1, 0.5, MID_UP,
                      description="양극과 음극 가장자리 위치가 흔들리는 폭 (설계 오버행 1.0 mm)"),
        ]

    def common_trends(self):
        sid = self.id
        return [
            TrendRow("n_layers", "perf.capacity_ah", "up", "전극 면적이 병렬로 늘어남", S_TEXT, 0.9),
            TrendRow("n_layers", "pkg.cell_thickness_mm", "up", "쌓은 만큼 두꺼워짐", S_TEXT, 0.9),
            TrendRow("align_tol_mm", f"{sid}.overhang_margin_mm", "down", "흔들림만큼 설계 여유가 줄어듦", S_TEXT, 0.9),
            TrendRow("align_tol_mm", "risk.short_circuit", "up", "음극이 양극을 덮지 못하면 가장자리 접촉·리튬 석출", S_OVERVIEW, 0.8),
            TrendRow(self.temp_key, f"{sid}.adhesion_idx", "up", "분리막 코팅 바인더가 녹아 전극에 붙음", S_OVERVIEW, 0.6),
            TrendRow(self.temp_key, "risk.separator_damage", "up", "분리막 기공이 막히거나 수축", S_TEXT, 0.5),
            TrendRow(self.press_key, f"{sid}.adhesion_idx", "up", "눌러 붙이는 힘이 커짐", S_OVERVIEW, 0.5),
        ]

    def stack_compute(self, state, p, temp: float, press: float):
        n = int(round(float(p["n_layers"])))
        tol = float(p["align_tol_mm"])
        margin = CELL["design_overhang_mm"] - tol
        adhesion = sigmoid((temp - 75.0) / 8.0) * sigmoid((press - 0.4) / 0.25)
        sep_damage = 1.0 - (1.0 - sigmoid((temp - 118.0) / 5.0)) * (1.0 - sigmoid((press - 3.0) / 0.4))
        plating_oh = sigmoid((0.3 - margin) / 0.1)
        state.assembly.update({"n_layers": n, "align_tol_mm": tol, "overhang_margin_mm": margin,
                               "adhesion": adhesion, "plating_overhang": plating_oh})
        outputs = {
            "n_layers": M(n, "장", "medium", S_TEXT),
            "overhang_margin_mm": M(margin, "mm", "medium", S_TEXT),
            "adhesion_idx": M(adhesion, "", "trend", S_OVERVIEW),
        }
        risks = [
            R("misalignment", sigmoid((tol - 0.6) / 0.12), "정렬 공차가 큼", S_OVERVIEW),
            R("short_circuit", short_risk(state, tol), "정렬 불량·버·분진이 겹침", S_OVERVIEW),
            R("lithium_plating", plating_oh, "오버행 마진 부족 (가장자리 리튬 석출)", S_TEXT),
            R("separator_damage", sep_damage, "라미·히트프레스 온도 또는 압력 과다", S_TEXT),
        ]
        return outputs, risks


class LamiStack(StackBase):
    module = "lami_stack"
    title = "라미·스택"

    def input_specs(self):
        return self.common_specs(0.3) + [
            InputSpec("lami_temp_c", "라미네이션 온도", "°C", 90.0, 40.0, 140.0, 70.0, 110.0, ADV),
            InputSpec("lami_pressure_mpa", "라미네이션 압력", "MPa", 1.0, 0.1, 4.0, 0.5, 2.0, ADV),
        ]

    def trend_rows(self):
        return self.common_trends()

    def explain_texts(self):
        return {
            "beginner": "양극-분리막-음극을 열과 압력으로 붙여 한 묶음(셀 단위)으로 만든 뒤 차곡차곡 쌓는 방식이에요. 정확히 맞춰 쌓아야 단락이 안 생겨요.",
            "intermediate": "라미네이션으로 전극과 분리막을 미리 붙여 두면 쌓을 때 미끄러짐이 적어 정렬이 좋아요. 적층 수를 늘리면 용량이 늘고 셀이 두꺼워져요.",
            "advanced": "오버행 마진 = 설계 여유(1.0 mm) − 정렬 공차. 단락 리스크 = 1 − (1−p_정렬)·Π(1−0.3·버)·(1−0.2·분진), p_정렬 = σ((공차−0.9)/0.12).",
        }

    def compute(self, state, p):
        return self.stack_compute(state, p, float(p["lami_temp_c"]), float(p["lami_pressure_mpa"]))


class StackFold(LamiStack):
    """폴딩: 라미·스택과 같은 식을 쓴다. 두 방식의 성능 차이를 정한 공개 근거가 없어 차이를 지어내지 않는다."""
    module = "stack_fold"
    title = "라미·폴딩"

    def explain_texts(self):
        return {
            "beginner": "열로 붙인 작은 묶음(단위 셀)을 긴 분리막 띠 위에 나란히 놓고, 띠째로 말아 접어 한 덩어리로 만드는 방식이에요.",
            "intermediate": "단위 셀을 긴 분리막 위에 올려 접기 때문에 분리막이 층 사이를 감싸요. 접는 간격이 어긋나면 층이 틀어져요. 이 게임에서는 성능 계산식을 라미·스택과 같게 둬요.",
            "advanced": "정렬·접착·단락 식은 라미·스택과 같습니다. 폴딩과 스택의 성능 차이를 정량화한 공개 자료를 찾지 못해 차이를 두지 않았습니다 (확인 필요).",
        }


class Azs(StackBase):
    module = "azs"
    title = "AZS (Z-스태킹 + 히트프레스)"
    temp_key = "heat_press_temp_c"
    press_key = "heat_press_pressure_mpa"

    def input_specs(self):
        return self.common_specs(0.25) + [
            InputSpec("heat_press_temp_c", "히트프레스 온도", "°C", 85.0, 40.0, 130.0, 70.0, 100.0, ADV),
            InputSpec("heat_press_pressure_mpa", "히트프레스 압력", "MPa", 1.5, 0.1, 5.0, 0.8, 2.5, ADV),
            InputSpec("separator_tension_n", "분리막 장력", "N", 5.0, 1.0, 15.0, 3.0, 8.0, ADV),
        ]

    def trend_rows(self):
        return self.common_trends() + [
            TrendRow("separator_tension_n", "risk.separator_wrinkle", "down", "분리막이 팽팽해 접힐 때 주름이 덜 생김", S_OVERVIEW, 0.5),
        ]

    def explain_texts(self):
        return {
            "beginner": "긴 분리막을 지그재그(Z)로 접으면서 그 사이에 양극·음극을 한 장씩 끼워 넣고, 마지막에 뜨겁게 눌러 모양을 고정하는 방식이에요.",
            "intermediate": "Z-스태킹은 분리막이 한 줄로 이어져 있어 전극 가장자리를 잘 감싸요. 분리막 장력이 너무 낮으면 주름, 너무 높으면 늘어남이 생겨요. 히트프레스로 접착력을 만들어요.",
            "advanced": "주름 리스크 σ((4−장력)/0.8), 장력 과다 시 분리막 손상 σ((장력−10)/1)을 기존 분리막 손상과 합칩니다. 정렬·단락 식은 라미·스택과 같습니다.",
        }

    def compute(self, state, p):
        outputs, risks = self.stack_compute(state, p, float(p["heat_press_temp_c"]), float(p["heat_press_pressure_mpa"]))
        tension = float(p["separator_tension_n"])
        risks.append(R("separator_wrinkle", sigmoid((4.0 - tension) / 0.8), "분리막 장력이 낮아 주름 발생", S_OVERVIEW))
        stretch = sigmoid((tension - 10.0) / 1.0)
        for r in risks:
            if r.id == "separator_damage":
                r.score = 1.0 - (1.0 - r.score) * (1.0 - stretch)
        return outputs, risks
