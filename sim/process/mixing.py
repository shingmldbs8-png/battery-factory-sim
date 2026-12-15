"""믹싱: 조성·고형분·혼합 조건 → 슬러리 점도 경향, 분산도, 응집 리스크."""
import math

from sim.core.constants import CHEN, MATERIALS
from sim.core.electrochem import active_share
from sim.core.mathutil import clamp
from sim.core.step import ProcessStep
from sim.core.types import ADV, ALL_LEVELS, MID_UP, InputSpec, TrendRow
from .common import M, R, S_KD, S_OVERVIEW, S_PYBAMM, S_THICK, S_TEXT

SOLVENT_DENSITY = {"cathode": 1.03, "anode": 1.00}  # NMP, 물
PHI_MAX = 0.64  # 무작위 조밀 충전 분율 (Krieger-Dougherty)
INTRINSIC = 2.5  # 구형 입자 고유 점도


def kd_viscosity(phi: float) -> float:
    """Krieger-Dougherty 상대 점도."""
    phi = min(phi, 0.97 * PHI_MAX)
    return (1.0 - phi / PHI_MAX) ** (-INTRINSIC * PHI_MAX)


class Mixing(ProcessStep):
    module = "mixing"
    stage = "electrode"
    title = "믹싱"
    REF = {"cathode": {"solid": 70.0, "cond": 3.0, "binder": 3.0},
           "anode": {"solid": 50.0, "cond": 1.0, "binder": 4.0}}

    def input_specs(self):
        c = self.polarity == "cathode"
        specs = [
            InputSpec("solid_content_pct", "고형분", "%", 70.0 if c else 50.0, 50.0 if c else 35.0, 85.0 if c else 65.0,
                      65.0 if c else 45.0, 75.0 if c else 55.0, MID_UP,
                      description="슬러리 안 고체(활물질·도전재·바인더)의 무게 비율"),
            InputSpec("conductive_pct", "도전재 비율", "%", 3.0 if c else 1.0, 0.5 if c else 0.0, 10.0 if c else 5.0,
                      1.5 if c else 0.5, 5.0 if c else 2.0, MID_UP, description="고체 중 도전재(카본블랙) 무게 비율"),
            InputSpec("binder_pct", "바인더 비율", "%", 3.0 if c else 4.0, 0.5 if c else 1.0, 10.0,
                      2.0 if c else 2.5, 5.0, MID_UP,
                      description=f"고체 중 바인더({MATERIALS[self.polarity]['binder_name']}) 무게 비율. 활물질 = 100 - 도전재 - 바인더"),
            InputSpec("mix_time_min", "믹싱 시간", "min", 60.0, 5.0, 240.0, 30.0, 120.0, ALL_LEVELS),
            InputSpec("mix_speed_rpm", "믹싱 속도", "rpm", 1500.0, 200.0, 4000.0, 800.0, 2500.0, MID_UP),
        ]
        if c:
            specs.append(InputSpec("particle_d50_um", "활물질 입자 크기 D50", "µm", 10.4, 3.0, 20.0, 6.0, 15.0, ADV,
                                   description="양극 활물질 입자 지름 중앙값. 반지름 = D50/2"))
        return self.for_material(specs)

    def trend_rows(self):
        pre = self.id
        rows = [
            TrendRow("solid_content_pct", f"{pre}.slurry_viscosity_rel", "up",
                     "고체 부피 분율이 높아져 입자 간 거리가 줄어듦 (Krieger-Dougherty)", S_KD, 0.9),
            TrendRow("mix_time_min", f"{pre}.dispersion_idx", "up", "전단 에너지가 응집체를 풀어 줌 (일정 이상은 포화)", S_OVERVIEW, 0.6),
            TrendRow("mix_time_min", "risk.agglomeration", "down", "분산이 좋아져 응집 덩어리가 줄어듦", S_OVERVIEW, 0.6),
            TrendRow("mix_speed_rpm", f"{pre}.dispersion_idx", "up", "전단 속도가 커져 분산 에너지가 커짐", S_OVERVIEW, 0.5),
            TrendRow("binder_pct", "risk.coating_crack", "down", "결착력이 커져 건조 응력에 잘 버팀", S_TEXT, 0.6),
        ]
        if self.polarity == "cathode":
            rows += [
                TrendRow("conductive_pct", "perf.retention_2c_pct", "up",
                         "활물질이 줄어 같은 C-rate에서 전류 밀도가 낮아지고 전자 경로가 늘어남", S_THICK, 0.5),
                TrendRow("conductive_pct", "perf.wh_per_kg", "down", "용량을 내지 않는 비활성 질량이 늘어남", S_TEXT, 0.6),
                TrendRow("binder_pct", "perf.capacity_ah", "down", "같은 로딩에서 활물질 비율이 줄어듦", S_TEXT, 0.5),
                TrendRow("particle_d50_um", "perf.retention_2c_pct", "down", "입자가 크면 고체 내부 리튬 확산 거리가 길어짐",
                         S_PYBAMM, 0.6),
            ]
        else:
            rows += [
                TrendRow("binder_pct", "anode.coating.loading_mg_cm2", "up", "같은 N/P를 맞추려면 비활성 성분만큼 더 발라야 함", S_TEXT, 0.4),
            ]
        return rows

    def explain_texts(self):
        return {
            "beginner": "활물질·도전재·바인더 가루를 용매에 섞어 '전극 반죽(슬러리)'을 만드는 공정이에요. 골고루 잘 섞여야 나중에 전극 품질이 고르게 나와요.",
            "intermediate": "고형분이 높을수록 점도가 급격히 오르고, 믹싱 에너지(시간×속도)가 클수록 분산도가 좋아지다 포화돼요. 도전재는 표면적이 커서 분산이 어렵고 점도를 올려요.",
            "advanced": "상대 점도는 Krieger-Dougherty 식 η/η0 = (1 - φ/φm)^(-[η]φm) (φm=0.64, [η]=2.5)로, 분산도는 1 - exp(-E/E0) (E = 시간×속도 정규화)로 근사합니다.",
        }

    def compute(self, state, p):
        pol = self.polarity
        ref = self.REF[pol]
        cond, binder = float(p["conductive_pct"]), float(p["binder_pct"])
        active = 100.0 - cond - binder
        share, rho_s = active_share(pol, active, cond, binder, state.cathode_material)
        solid = float(p["solid_content_pct"])

        def phi_of(solid_pct, rho):
            v_s = solid_pct / rho
            v_l = (100.0 - solid_pct) / SOLVENT_DENSITY[pol]
            return v_s / (v_s + v_l)

        _, rho_ref = active_share(pol, 100 - ref["cond"] - ref["binder"], ref["cond"], ref["binder"],
                                  state.cathode_material)
        phi = phi_of(solid, rho_s)
        visc = kd_viscosity(phi) * math.exp(0.15 * (cond - ref["cond"]))
        visc_rel = visc / kd_viscosity(phi_of(ref["solid"], rho_ref))

        energy = float(p["mix_time_min"]) * float(p["mix_speed_rpm"]) / (60.0 * 1500.0)
        e0 = 0.5 * (1.0 + 0.15 * (cond - ref["cond"]))
        dispersion = 1.0 - math.exp(-energy / e0)
        agglo = clamp((1.0 - dispersion) * 2.2 + 0.3 * max(0.0, visc_rel - 2.5), 0.0, 1.0)

        e = state.electrodes[pol]
        e.update({"active_pct": active, "conductive_pct": cond, "binder_pct": binder, "active_share": share,
                  "solid_density": rho_s, "solid_content_pct": solid, "dispersion": dispersion, "viscosity_rel": visc_rel})
        if pol == "cathode":
            e["radius_um"] = float(p["particle_d50_um"]) / 2.0
        else:
            e["radius_um"] = CHEN["neg_radius_m"] * 1e6

        outputs = {
            "slurry_viscosity_rel": M(visc_rel, "배", "medium", S_KD, "기준 조성 대비 상대 점도"),
            "solid_volume_fraction": M(phi, "", "medium", S_KD),
            "dispersion_idx": M(dispersion, "", "trend", S_OVERVIEW, "0~1, 클수록 고르게 분산"),
            "active_pct": M(active, "%", "medium", S_TEXT),
        }
        risks = [R("agglomeration", agglo, "믹싱 에너지 부족 또는 점도 과다로 응집 덩어리가 남음", S_OVERVIEW)]
        return outputs, risks
