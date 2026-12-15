"""RS (롤프레스·슬리팅): 선압 또는 목표 밀도 → 두께·공극률·밀도, 입자 깨짐·버 리스크."""
import math

from sim.core.constants import CATHODES, MATERIALS
from sim.core.mathutil import clamp, sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_CAL, S_OVERVIEW, S_PYBAMM, S_TEXT, S_THICK


class RollSlit(ProcessStep):
    module = "roll_slit"
    stage = "electrode"
    title = "RS (롤프레스·슬리팅)"

    def input_specs(self):
        c = self.polarity == "cathode"
        return self.for_material([
            InputSpec("press_mode", "압연 입력 방식", "", "line_load", levels=ADV, kind="choice",
                      choices=["line_load", "density"], description="line_load: 선압 입력 / density: 목표 전극 밀도 입력"),
            InputSpec("line_load_n_mm", "압연 선압", "N/mm", 600.0 if c else 400.0, 0.0, 3000.0 if c else 2000.0,
                      300.0 if c else 200.0, 1200.0 if c else 800.0, ALL_LEVELS,
                      description="롤이 전극 폭 1 mm당 누르는 힘"),
            InputSpec("target_density_g_cc", "목표 전극 밀도", "g/cm³", 3.1 if c else 1.55, 2.3 if c else 1.1,
                      3.55 if c else 1.75, 2.9 if c else 1.4, 3.4 if c else 1.7, ADV,
                      description="press_mode가 density일 때만 사용"),
            InputSpec("slit_blade_wear_pct", "슬리터 칼날 마모", "%", 20.0, 0.0, 100.0, 0.0, 50.0, MID_UP),
        ])

    def trend_rows(self):
        pre = self.id
        rows = [
            TrendRow("line_load_n_mm", f"{pre}.porosity", "down", "압밀로 기공이 줄어듦 (지수 감쇠형 압연 모델)", S_CAL, 0.9),
            TrendRow("line_load_n_mm", f"{pre}.density_g_cc", "up", "같은 무게가 더 얇게 눌림", S_CAL, 0.9),
            TrendRow("line_load_n_mm", "perf.wh_per_l", "up", "전극이 얇아져 셀 부피가 줄어듦", S_CAL, 0.6),
            TrendRow("line_load_n_mm", "risk.particle_crack", "up", "최소 공극률에 가까워질수록 입자에 응력 집중", S_CAL, 0.6),
            TrendRow("slit_blade_wear_pct", "risk.burr", "up", "무뎌진 칼날이 금속박을 찢으며 버를 만듦", S_OVERVIEW, 0.8),
        ]
        if self.polarity == "cathode":
            rows.append(TrendRow("line_load_n_mm", "perf.retention_2c_pct", "down",
                                 "기공이 줄어 전해액 이온 이동이 어려워짐 (Bruggeman)", S_PYBAMM + S_THICK, 0.7))
        else:
            rows.append(TrendRow("line_load_n_mm", "risk.lithium_plating", "up",
                                 "음극 기공이 줄면 충전 때 리튬 이온 공급이 늦어 석출 위험", S_THICK, 0.5))
        return rows

    def explain_texts(self):
        return {
            "beginner": "말린 전극을 두 롤 사이로 눌러 얇고 단단하게 만드는 공정이에요(압연). 그다음 원하는 폭으로 잘라요(슬리팅). 세게 누르면 같은 부피에 더 많이 담기지만 빨리 충방전하기는 어려워져요.",
            "intermediate": "선압↑ → 공극률↓·밀도↑ → 체적 에너지밀도↑, 하지만 이온 통로가 좁아져 고율 특성↓. 너무 세게 누르면 입자가 깨져요. 칼날이 마모되면 버가 생겨 단락 위험이 커져요.",
            "advanced": "공극률 ε(q) = ε_min + (ε0 - ε_min)·exp(-q/γ) (Meyer 2017 형태, 양극 γ=600 N/mm, 음극 400 N/mm). 두께 = 로딩 / (ρ_solid·(1-ε)).",
        }

    def compute(self, state, p):
        pol = self.polarity
        mat = MATERIALS[pol]
        e = state.electrodes[pol]
        eps0, gamma = e["coat_porosity"], mat["press_gamma_n_mm"]
        eps_min = CATHODES[state.cathode_material]["min_porosity"] if pol == "cathode" else mat["min_porosity"]
        rho_s = e["solid_density"]
        if p["press_mode"] == "density" and p.get("target_density_g_cc") is not None:
            eps = clamp(1.0 - float(p["target_density_g_cc"]) / rho_s, eps_min + 0.005, eps0)
            q = -gamma * math.log((eps - eps_min) / (eps0 - eps_min))
        else:
            q = float(p["line_load_n_mm"])
            eps = eps_min + (eps0 - eps_min) * math.exp(-q / gamma)
        thickness = e["loading_mg_cm2"] / rho_s / (1.0 - eps) * 10.0
        density = rho_s * (1.0 - eps)
        compaction = (eps0 - eps) / (eps0 - eps_min)
        crack = sigmoid(12.0 * (compaction - 0.85))
        burr = clamp(0.05 + 0.6 * float(p["slit_blade_wear_pct"]) / 100.0 + 0.1 * thickness / 100.0, 0.0, 1.0)

        e.update({"porosity": eps, "thickness_um": thickness, "density_g_cc": density, "burr": burr})
        outputs = {
            "thickness_um": M(thickness, "µm", "medium", S_CAL),
            "porosity": M(eps, "", "medium", S_CAL),
            "density_g_cc": M(density, "g/cm³", "medium", S_CAL),
            "equiv_line_load_n_mm": M(q, "N/mm", "medium", S_CAL),
            "compaction_ratio": M(compaction, "", "trend", S_CAL, "0: 압연 전, 1: 최소 공극률"),
        }
        risks = [
            R("particle_crack", crack, "과도한 압연으로 입자에 균열", S_CAL),
            R("burr", burr, "슬리터 칼날 마모·두꺼운 전극", S_OVERVIEW),
        ]
        return outputs, risks
