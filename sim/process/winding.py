"""와인딩 (원통형): 띠 네 겹을 감아 젤리롤을 만든다. 규격 → 감는 길이·감은 수·전극 면적·호일 저항, 장력·정렬 리스크.

설계: docs/design/14_cylindrical.md 14.4. 리스크 계수는 학습용 가정이고 방향만 근거가 있다 (확인 필요).
"""
import math

from sim.core.constants import CAN_SIZES, CELL, CYLINDER
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_CYL, S_CYL_GEOM, S_LASER, S_OVERVIEW, S_TABLESS, S_TEXT


def spiral_length(outer_mm: float, core_mm: float, layer_mm: float) -> float:
    """평균 바깥지름 outer, 빈 곳 core를 두께 layer로 채우는 띠 길이 [mm] (아르키메데스 나선)."""
    return math.pi * (outer_mm ** 2 - core_mm ** 2) / (4.0 * layer_mm)


def layer_thickness_mm(state) -> float:
    """감긴 한 겹 = 양극(양면) + 음극(양면) + 분리막 2장."""
    c, a = state.electrodes["cathode"], state.electrodes["anode"]
    return (2 * c["thickness_um"] + CELL["al_foil_um"] + 2 * a["thickness_um"] + CELL["cu_foil_um"]
            + 2 * CELL["separator_um"]) / 1000.0


def roll_diameter_mm(can: dict) -> float:
    return can["diameter_mm"] - 2 * can["wall_mm"] - 2 * can["gap_mm"]


def _strip(resistivity: float, length_mm: float, height_mm: float, foil_um: float) -> float:
    """호일 띠를 길이 방향으로 끝까지 지나는 저항 [mΩ]."""
    return resistivity * length_mm / (height_mm * foil_um * 1e-6) * 1000.0


def tab_resistance_mohm(len_c: float, h_c: float, len_a: float, h_a: float) -> float:
    """탭 방식: 양극 탭은 띠 가운데(1/12), 음극 탭은 띠 끝(1/3). 전류가 전극에서 고르게 나온다고 본 근사."""
    return (_strip(CYLINDER["al_resistivity"], len_c, h_c, CELL["al_foil_um"]) / 12.0
            + _strip(CYLINDER["cu_resistivity"], len_a, h_a, CELL["cu_foil_um"]) / 3.0)


def tabless_resistance_mohm(len_c: float, h_c: float, len_a: float, h_a: float, share: float) -> float:
    """탭리스: 노칭한 구간은 높이 방향으로 바로 나가고, 노칭하지 않은 양 끝은 호일을 따라 돌아 나간다."""
    out = 0.0
    for rho, length, h, foil in ((CYLINDER["al_resistivity"], len_c, h_c, CELL["al_foil_um"]),
                                 (CYLINDER["cu_resistivity"], len_a, h_a, CELL["cu_foil_um"])):
        out += _strip(rho, length, h, foil) * (1.0 - share) ** 3 / 12.0 + _strip(rho, h, length * share, foil) / 3.0
    return out


class WindingBase(ProcessStep):
    stage = "assembly"
    tabless = False

    def sizes(self) -> list[str]:
        return [k for k, v in CAN_SIZES.items() if v["tabless"] == self.tabless]

    def common_specs(self, default_size: str, core: tuple):
        return [
            InputSpec("can_size", "셀 규격", "", default_size, levels=ALL_LEVELS, kind="choice", choices=self.sizes(),
                      description="앞 두 자리는 지름, 뒤는 높이(mm). 예: 21700 = 지름 21, 높이 70"),
            InputSpec("tension_pct", "권취 장력", "%", 100.0, 40.0, 180.0, 85.0, 115.0, ALL_LEVELS,
                      description="추천 장력을 100%로 본 상대값. 실제 값은 전극 폭·두께·장비마다 다름"),
            InputSpec("align_tol_mm", "정렬 공차", "mm", 0.2, 0.05, 0.8, 0.1, 0.3, MID_UP,
                      description="감는 동안 띠 가장자리가 흔들리는 폭 (설계 오버행 0.5 mm)"),
            InputSpec("speed_pct", "권취 속도", "%", 100.0, 50.0, 200.0, 80.0, 120.0, MID_UP,
                      description="추천 속도를 100%로 본 상대값"),
            InputSpec("core_mm", "가운데 빈 곳 지름", "mm", core[0], core[1], core[2], core[3], core[4], ADV,
                      description="심(맨드릴)을 빼고 남는 구멍의 지름"),
        ]

    def common_trends(self):
        sid = self.id
        return [
            TrendRow("tension_pct", "risk.electrode_break", "up", "얇은 호일이 더 세게 당겨짐", S_CYL, 0.6),
            TrendRow("tension_pct", "risk.separator_wrinkle", "down", "띠가 팽팽해져 덜 흔들림", S_CYL, 0.6),
            TrendRow("align_tol_mm", f"{sid}.overhang_margin_mm", "down", "흔들림만큼 음극이 양극을 덮는 여유가 줄어듦", S_TEXT, 0.9),
            TrendRow("align_tol_mm", "risk.misalignment", "up", "감을수록 끝면이 원뿔처럼 튀어나옴", S_CYL, 0.8),
            TrendRow("align_tol_mm", "risk.short_circuit", "up", "음극이 양극을 덮지 못하면 가장자리가 닿음", S_OVERVIEW, 0.7),
            TrendRow("speed_pct", "risk.misalignment", "up", "빠를수록 어긋남을 바로잡을 시간이 짧음", S_CYL, 0.5),
            TrendRow("core_mm", "perf.capacity_ah", "down", "가운데가 비어 감을 자리가 줄어듦", S_CYL_GEOM, 0.6),
        ]

    def wind(self, state, p, resistance) -> tuple[dict, list]:
        can = CAN_SIZES[p["can_size"]]
        t, core = layer_thickness_mm(state), float(p["core_mm"])
        roll = roll_diameter_mm(can)
        len_a = spiral_length(roll, core, t)
        len_c = len_a - math.pi * roll  # 음극이 바깥에서 한 바퀴 더 덮는다
        turns = (roll - core) / (2.0 * t)
        h_c = can["height_mm"] - can["height_loss_mm"]
        h_a = h_c + 2 * CYLINDER["overhang_mm"]
        h_s = h_a + 2 * CYLINDER["overhang_mm"]
        tension, speed = float(p["tension_pct"]), float(p["speed_pct"])
        tol = float(p["align_tol_mm"]) * (1.0 + 0.3 * (speed / 100.0 - 1.0))
        margin = CYLINDER["overhang_mm"] - tol
        res = resistance(len_c, h_c, len_a, h_a)
        s = state.assembly
        s.update({"can_size": p["can_size"], "sheet_width_mm": len_c, "sheet_height_mm": h_c, "anode_width_mm": len_a,
                  "anode_height_mm": h_a, "separator_height_mm": h_s, "n_layers": 1, "n_turns": turns,
                  "roll_diameter_mm": roll, "core_mm": core, "layer_mm": t, "align_tol_mm": tol,
                  "overhang_margin_mm": margin, "foil_resistance_mohm": res,
                  "plating_overhang": sigmoid((0.15 - margin) / 0.05)})
        p_align = sigmoid((tol - 0.55) / 0.07)
        keep = 1.0 - p_align
        for b in (state.electrodes["cathode"].get("burr", 0.0), state.electrodes["anode"].get("burr", 0.0),
                  s.get("notch_burr", 0.0)):
            keep *= 1.0 - 0.3 * b
        keep *= 1.0 - 0.2 * s.get("notch_dust", 0.0)
        outputs = {
            "cathode_length_mm": M(len_c, "mm", "medium", S_CYL_GEOM),
            "anode_length_mm": M(len_a, "mm", "medium", S_CYL_GEOM),
            "cathode_height_mm": M(h_c, "mm", "medium", S_CYL_GEOM),
            "n_turns": M(turns, "바퀴", "medium", S_CYL_GEOM),
            "roll_diameter_mm": M(roll, "mm", "medium", S_CYL_GEOM),
            "overhang_margin_mm": M(margin, "mm", "medium", S_TEXT),
            "foil_resistance_mohm": M(res, "mΩ", "trend", S_CYL_GEOM, "전류가 전극에서 고르게 나온다고 본 근사"),
        }
        risks = [
            R("electrode_break", sigmoid((tension - 150.0) / 10.0), "권취 장력이 지나쳐 전극이 끊어지거나 갈라짐", S_CYL),
            R("separator_wrinkle", sigmoid((62.0 - tension) / 7.0), "권취 장력이 낮아 띠가 흔들리고 주름짐", S_CYL),
            R("misalignment", sigmoid((tol - 0.4) / 0.06), "감는 동안 띠가 옆으로 밀려 끝면이 튀어나옴", S_CYL),
            R("short_circuit", 1.0 - keep, "정렬 불량·버·분진이 겹침", S_OVERVIEW),
            R("lithium_plating", s["plating_overhang"], "오버행 마진 부족 (가장자리 리튬 석출)", S_TEXT),
        ]
        return outputs, risks


class Winding(WindingBase):
    module = "winding"
    title = "와인딩 (탭 방식)"

    def input_specs(self):
        return self.common_specs("21700", (4.0, 2.0, 8.0, 3.0, 5.0))

    def trend_rows(self):
        return self.common_trends()

    def explain_texts(self):
        return {
            "beginner": "양극·분리막·음극·분리막 네 겹을 심에 물려 김밥처럼 돌돌 마는 공정이에요. 이렇게 만든 원통 뭉치를 젤리롤이라고 해요.",
            "intermediate": "장력이 약하면 주름지고 세면 전극이 끊어질 수 있어요. 띠가 옆으로 밀리지 않게 계속 재고 바로잡아요. 전류는 전극에 붙인 탭 하나씩으로 나가요.",
            "advanced": "감는 길이 L = π(D²−d²)/4t, 감은 수 = (D−d)/2t. 호일 저항 = ρL/12ws(양극 탭 가운데) + ρL/3ws(음극 탭 끝). 정렬 공차에는 속도 보정 1+0.3·(속도−1)을 곱합니다. 리스크 계수는 학습용 가정입니다.",
        }

    def compute(self, state, p):
        return self.wind(state, p, tab_resistance_mohm)


class WindingTabless(WindingBase):
    module = "winding_tabless"
    title = "와인딩 (탭리스)"
    tabless = True

    def input_specs(self):
        return self.common_specs("4680", (5.0, 3.0, 8.0, 4.0, 6.0)) + [
            InputSpec("notch_share_pct", "노칭 구간 비율", "%", 75.0, 40.0, 100.0, 65.0, 100.0, MID_UP,
                      description="전극 길이 중 끝단을 조각 탭으로 자른 구간. 나머지는 전류가 돌아 나감"),
        ]

    def trend_rows(self):
        sid = self.id
        return self.common_trends() + [
            TrendRow("notch_share_pct", f"{sid}.foil_resistance_mohm", "down", "전류가 호일을 길게 돌아가지 않음", S_TABLESS, 0.7),
            TrendRow("notch_share_pct", "perf.dcir_mohm", "down", "전류가 나가는 길이 짧아짐", S_TABLESS, 0.5),
        ]

    def explain_texts(self):
        return {
            "beginner": "전극 끝을 잘게 잘라 탭처럼 쓰고 네 겹을 돌돌 마는 공정이에요. 전기가 나가는 길이 아주 짧아서 큰 배터리도 덜 뜨거워져요.",
            "intermediate": "46시리즈는 전극이 몇 미터나 되어 탭 하나로는 저항이 너무 커요. 그래서 코팅하지 않은 끝단 전체를 탭으로 써요. 노칭한 구간이 길수록 저항이 줄어요.",
            "advanced": "호일 저항 = ρL(1−p)³/12ws + ρw/3pLs, p = 노칭 구간 비율. 공개된 4680 분해 논문에서 노칭하지 않은 구간은 양극 25%, 음극 30%였습니다. 용접부와 단자의 저항은 넣지 않았습니다.",
        }

    def compute(self, state, p):
        share = float(p["notch_share_pct"]) / 100.0
        state.assembly.update({"notch_burr": 0.12, "notch_dust": 0.30, "notch_share": share})  # 레이저 노칭과 같은 값
        out, risks = self.wind(state, p, lambda *a: tabless_resistance_mohm(*a, share))
        risks.append(R("dust", 0.30, "레이저 절단 스패터", S_LASER))
        return out, risks
