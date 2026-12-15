"""코팅·건조: 목표 로딩·속도·건조 온도 → 두께, 편차, 바인더 마이그레이션·크랙·잔류 용매 리스크."""
import math

from sim.core.constants import CATHODES, MATERIALS
from sim.core.mathutil import sigmoid
from sim.core.step import ProcessStep
from sim.core.types import ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_DRY, S_OVERVIEW, S_PROC, S_TEXT, S_THICK

SOLVENT_DENSITY = {"cathode": 1.03, "anode": 1.00}
DRYER_LENGTH_M = 30.0


class Coating(ProcessStep):
    module = "coating"
    stage = "electrode"
    title = "코팅·건조"
    REF = {"cathode": {"loading": 20.0, "temp": 110.0, "solid": 70.0},
           "anode": {"loading": 12.5, "temp": 90.0, "solid": 50.0}}

    def input_specs(self):
        c = self.polarity == "cathode"
        if c:
            amount = InputSpec("target_loading_mg_cm2", "목표 로딩 (한 면)", "mg/cm²", 20.0, 8.0, 36.0, 15.0, 25.0,
                               ALL_LEVELS, description="집전체 한 면에 올라가는 건조 코팅 무게")
        else:
            amount = InputSpec("target_np_ratio", "목표 N/P 비", "배", 1.10, 0.95, 1.40, 1.05, 1.20, ALL_LEVELS,
                               description="음극 용량 / 양극 용량. 음극 로딩은 양극 로딩과 이 값으로 계산 (실제 설계 방식)")
        return [
            amount,
            InputSpec("coating_speed_m_min", "코팅 속도", "m/min", 20.0, 2.0, 80.0, 10.0, 40.0, MID_UP),
            InputSpec("drying_temp_c", "건조 온도", "°C", 110.0 if c else 90.0, 60.0 if c else 50.0, 160.0 if c else 140.0,
                      90.0 if c else 70.0, 130.0 if c else 110.0, ALL_LEVELS),
        ]

    def trend_rows(self):
        pre = self.id
        rows = [
            TrendRow("target_loading_mg_cm2", f"{pre}.dry_thickness_um", "up", "올린 무게만큼 코팅이 두꺼워짐", S_TEXT, 0.9),
            TrendRow("drying_temp_c", "risk.binder_migration", "up", "용매가 빨리 증발하며 바인더가 표면으로 끌려감", S_DRY, 0.8),
            TrendRow("drying_temp_c", "risk.coating_crack", "up", "빠른 건조로 수축 응력이 커짐", S_DRY, 0.6),
            TrendRow("coating_speed_m_min", f"{pre}.loading_cv_pct", "up", "고속에서 코팅 두께 균일도 유지가 어려움", S_PROC, 0.5),
            TrendRow("coating_speed_m_min", "risk.residual_solvent", "up", "건조로 통과 시간이 짧아짐", S_PROC, 0.7),
        ]
        if self.polarity == "cathode":
            rows += [
                TrendRow("target_loading_mg_cm2", "perf.capacity_ah", "up", "단위 면적당 활물질이 늘어남", S_THICK, 0.9),
                TrendRow("target_loading_mg_cm2", "perf.retention_2c_pct", "down",
                         "두꺼운 전극에서 전해액 속 리튬 이온 이동 거리가 길어짐", S_THICK, 0.8),
            ]
        else:
            rows = [r for r in rows if r.input != "target_loading_mg_cm2"] + [
                TrendRow("target_np_ratio", f"{pre}.loading_mg_cm2", "up", "음극을 더 두껍게 발라야 함", S_TEXT, 0.9),
                TrendRow("target_np_ratio", "design.np_ratio", "up", "음극 용량이 양극보다 더 커짐", S_TEXT, 0.9),
                TrendRow("target_np_ratio", "risk.lithium_plating", "down", "음극이 리튬을 받아들일 여유가 커짐", S_TEXT, 0.7),
                TrendRow("target_np_ratio", "perf.wh_per_kg", "down", "용량은 그대로인데 음극 무게가 늘어남", S_TEXT, 0.5),
            ]
        return rows

    def explain_texts(self):
        if self.polarity == "anode":
            return {
                "beginner": "음극 슬러리를 구리박에 바르고 말리는 공정이에요. 음극은 양극보다 리튬을 조금 더 받아들일 수 있게(N/P 비 1보다 크게) 넉넉히 발라요. 모자라면 리튬이 금속으로 쌓여 위험해요.",
                "intermediate": "N/P 비를 올리면 리튬 석출 위험은 줄지만 음극 무게·두께가 늘어 에너지밀도가 떨어져요. 보통 1.05~1.2 사이로 설계해요. 건조 온도·속도의 영향은 양극과 같아요.",
                "advanced": "음극 활물질 로딩 = N/P × Q_p / (F·c_max,n/ρ_흑연), Q_p = F·c_max,p·(x0−x100)·(양극 활물질 로딩/ρ_양극재). 단위 면적 용량은 공극률과 무관하게 활물질 양으로 정해집니다.",
            }
        return {
            "beginner": "슬러리를 얇은 금속박(양극 알루미늄, 음극 구리)에 고르게 바르고 오븐에서 말리는 공정이에요. 두껍게 바르면 용량은 늘지만 빨리 충방전하기 어려워져요.",
            "intermediate": "로딩은 용량과 고율 특성의 트레이드오프예요. 건조 온도를 올리면 생산은 빨라지지만 바인더가 표면으로 몰려(마이그레이션) 접착력이 떨어지고 크랙이 생기기 쉬워요.",
            "advanced": "건조 속도는 exp(0.03·ΔT)로, 바인더 마이그레이션 리스크는 건조 속도 × √(로딩/기준)의 시그모이드로 근사합니다 (Jaiser 2016의 정성 경향). 잔류 용매는 필요 건조량 / (건조 속도 × 체류 시간)으로 판단합니다.",
        }

    def compute(self, state, p):
        pol = self.polarity
        ref = self.REF[pol]
        e = state.electrodes[pol]
        mat = MATERIALS[pol]
        loading = float(p["target_loading_mg_cm2"]) if pol == "cathode" else anode_loading_for_np(state, float(p["target_np_ratio"]))
        speed = float(p["coating_speed_m_min"])
        temp = float(p["drying_temp_c"])
        solid = e["solid_content_pct"]
        rho_s = e["solid_density"]
        sps = (100.0 - solid) / solid  # 고체 1 g당 용매 g
        sps_ref = (100.0 - ref["solid"]) / ref["solid"]

        dry_thk = loading / (rho_s * (1.0 - mat["coat_porosity_dry"])) * 10.0
        wet_thk = (loading / rho_s + loading * sps / SOLVENT_DENSITY[pol]) * 10.0
        rate_rel = math.exp(0.03 * (temp - ref["temp"]))
        residence = DRYER_LENGTH_M / speed
        demand = (loading * sps) / (ref["loading"] * sps_ref) / (rate_rel * residence / 1.5)
        residual = sigmoid(6.0 * (demand - 1.6))
        load_rel = loading / ref["loading"]
        migration = sigmoid(3.5 * (rate_rel * math.sqrt(load_rel) - 1.6))
        crack = sigmoid(3.0 * (rate_rel * load_rel * math.sqrt(Mbinder(pol) / e["binder_pct"]) - 1.7))
        cv = 0.8 + 0.02 * speed + 1.5 * (1.0 - e["dispersion"]) + 0.5 * max(0.0, e["viscosity_rel"] - 2.0)

        e.update({"loading_mg_cm2": loading, "coat_thickness_um": dry_thk, "coat_porosity": mat["coat_porosity_dry"],
                  "binder_migration": migration})
        outputs = {
            "loading_mg_cm2": M(loading, "mg/cm²", "medium", S_TEXT),
            "wet_thickness_um": M(wet_thk, "µm", "medium", S_TEXT),
            "dry_thickness_um": M(dry_thk, "µm", "medium", S_TEXT, "압연 전, 건조 공극률 50% 가정"),
            "loading_cv_pct": M(cv, "%", "trend", S_PROC),
            "drying_rate_rel": M(rate_rel, "배", "trend", S_DRY),
        }
        risks = [
            R("binder_migration", migration, "건조가 빨라 바인더가 표면으로 이동", S_DRY),
            R("coating_crack", crack, "두꺼운 코팅·빠른 건조·바인더 부족", S_DRY),
            R("residual_solvent", residual, "건조로 통과 시간 대비 용매가 많음", S_PROC),
        ]
        return outputs, risks


def Mbinder(pol: str) -> float:
    """크랙 식의 기준 바인더 비율."""
    return {"cathode": 3.0, "anode": 4.0}[pol]


def anode_loading_for_np(state, np_ratio: float) -> float:
    """목표 N/P 비를 만드는 음극 로딩 [mg/cm2]. 단위 면적 용량은 활물질 양으로만 정해진다."""
    from sim.core.electrochem import q_neg_total_ah_m2, q_pos_window_ah_m2
    c, a = state.electrodes["cathode"], state.electrodes["anode"]
    c_act = c["loading_mg_cm2"] * c["active_pct"] / 100.0
    mat = state.cathode_material
    qp = q_pos_window_ah_m2(c_act * 10.0 / CATHODES[mat]["active_density"], 1.0, mat)
    act_um = np_ratio * qp / q_neg_total_ah_m2(1.0, 1.0)  # ε_act·L [µm]
    a_act = act_um * MATERIALS["anode"]["active_density"] / 10.0
    return a_act / (a["active_pct"] / 100.0)
