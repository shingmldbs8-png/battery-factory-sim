"""충방전(용량 측정)·그레이딩·품질검사: 성능 계산이 끝난 뒤 결과를 정리한다 (입력 없음).

등급 경계는 학습용 기준이며 업체 기준이 아니다. 품질검사는 앞에서 계산한 리스크를 다시 쓴다.
"""
from sim.core.step import ProcessStep
from .common import M, S_TEXT

# 등급: (최소 용량 비율 %, 최대 저항 배율). 둘 다 만족해야 그 등급
GRADE_A = (96.0, 1.05)
GRADE_B = (90.0, 1.15)
QC_LIMIT = 0.33  # 리스크 '보통' 이상이면 주의
QC_RISKS = {
    "qc_voltage": ("short_circuit",),
    "qc_resistance": ("weld_damage", "poor_wetting"),
    "qc_thickness": ("gas",),
    "qc_visual": ("seal_insulation",),
    "qc_leak": ("leak",),
}
NOTE = "학습용 기준 (업체 기준 아님)"


# 캔은 실링부가 없으므로 외관 검사에서 비딩 홈의 균열을 본다
QC_RISKS_CAN = {**QC_RISKS, "qc_visual": ("can_crack",)}


def grade_of(capacity_ratio_pct: float, weld_factor: float) -> int:
    """3 = A, 2 = B, 1 = C."""
    for grade, (cap, res) in ((3, GRADE_A), (2, GRADE_B)):
        if capacity_ratio_pct >= cap and weld_factor <= res:
            return grade
    return 1


class Grading(ProcessStep):
    module = "grading"
    stage = "activation"
    title = "충방전·그레이딩·품질검사"
    after_performance = True

    def input_specs(self):
        return []

    def explain_texts(self):
        return {
            "beginner": "방전했다가 다시 충전하며 실제 용량을 재고, 비슷한 셀끼리 등급을 나눈 뒤 마지막으로 이상이 없는지 검사해요.",
            "intermediate": "용량과 저항으로 등급을 나누면 비슷한 셀끼리 묶어 쓸 수 있어요. 검사에서는 전압·저항·두께·외관·누액을 봐요. 등급 경계는 학습용 기준이에요.",
            "advanced": "용량 비율 = ICE 보정 × 에이징 보정 (손실이 없는 기준 설계 = 100%). A: 96% 이상이고 저항 1.05배 이하, B: 90% 이상이고 1.15배 이하, 나머지 C. 검사 항목은 관련 리스크가 0.33 미만이면 통과. 모두 학습용 기준입니다.",
        }

    def compute(self, state, p):
        return {}, []  # 성능 계산 뒤에 finish()가 채운다

    def finish(self, state, design, capacity) -> None:
        ratio = design.ice_scale * 100.0
        weld = state.assembly.get("weld_factor", 1.0)
        scores = {r.id: r.score for r in state.merged_risks()}
        out = {
            "measured_capacity_ah": M(capacity.value, "Ah", capacity.confidence, capacity.sources, capacity.note),
            "capacity_ratio_pct": M(ratio, "%", "trend", S_TEXT, "손실이 없는 기준 설계 대비"),
            "grade": M(grade_of(ratio, weld), "", "trend", S_TEXT, "3 = A, 2 = B, 1 = C. " + NOTE),
        }
        passed = 0
        for key, ids in (QC_RISKS_CAN if state.cell_type == "cylindrical" else QC_RISKS).items():
            ok = all(scores.get(i, 0.0) < QC_LIMIT for i in ids)
            if key == "qc_resistance" and weld > GRADE_A[1]:
                ok = False  # 용접이 덜 붙어 저항이 커진 셀
            passed += ok
            out[key] = M(1.0 if ok else 0.0, "", "trend", S_TEXT, "1 = 통과, 0 = 주의. " + NOTE)
        out["qc_pass_count"] = M(passed, "개", "trend", S_TEXT, NOTE)
        state.outputs[self.id] = out
