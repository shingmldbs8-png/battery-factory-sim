"""지표 이름 → 화면 라벨 (Python·C# 공용, steps.json으로 내보냄)."""

OUTPUT_LABELS = {
    # 믹싱
    "slurry_viscosity_rel": "슬러리 점도 (기준 대비)",
    "solid_volume_fraction": "슬러리 고체 부피 분율",
    "dispersion_idx": "분산도 지수",
    "active_pct": "활물질 비율",
    # 코팅·건조
    "loading_mg_cm2": "로딩",
    "wet_thickness_um": "습윤 코팅 두께",
    "dry_thickness_um": "건조 코팅 두께",
    "loading_cv_pct": "로딩 편차 (CV)",
    "drying_rate_rel": "건조 속도 (기준 대비)",
    # RS
    "thickness_um": "압연 후 두께 (한 면)",
    "porosity": "공극률",
    "density_g_cc": "전극 밀도",
    "equiv_line_load_n_mm": "압연 선압",
    "compaction_ratio": "압밀 정도",
    # N·D
    "sheet_width_mm": "양극 시트 가로",
    "sheet_height_mm": "양극 시트 세로",
    "residual_moisture_ppm": "잔류 수분",
    # 적층
    "n_layers": "양극 적층 수",
    "overhang_margin_mm": "오버행 마진",
    "adhesion_idx": "전극-분리막 접착력 지수",
    # 와인딩 (원통형)
    "cathode_length_mm": "양극 길이",
    "anode_length_mm": "음극 길이",
    "cathode_height_mm": "양극 높이",
    "n_turns": "감은 수",
    "roll_diameter_mm": "젤리롤 지름",
    "foil_resistance_mohm": "호일 저항",
    # 캔 조립 (원통형)
    "cell_diameter_mm": "셀 지름",
    "cell_height_mm": "셀 높이",
    "bead_hold_idx": "비딩 고정 지수",
    # 탭 용접
    "weld_area_idx": "용접 면적 지수",
    "weld_resistance_rel": "접합 저항 (추천 용접 대비)",
    # PKG
    "seal_strength_idx": "실링 강도 지수",
    "cell_thickness_mm": "셀 두께",
    "cell_width_mm": "셀 가로",
    "cell_length_mm": "셀 세로",
    "cell_volume_cm3": "셀 부피",
    # 주액
    "electrolyte_g": "전해액량",
    "fill_ratio": "기공 대비 전해액 비율",
    "wetting_idx": "함침도",
    # 포메이션
    "ice_pct": "초기 효율 (ICE)",
    "sei_quality_idx": "SEI 품질 지수",
    "gas_idx": "가스 발생 지수",
    # 에이징·디개싱
    "wetting_final_idx": "최종 함침도",
    "ocv_screen_idx": "OCV 불량 선별 신뢰도",
    "residual_gas_idx": "디개싱 후 잔류 가스 지수",
    "can_gas_idx": "캔 속 가스 지수",
    "aging_capacity_factor_pct": "에이징 후 용량 보정",
    # 충방전·그레이딩·품질검사
    "measured_capacity_ah": "측정 용량 (0.2C)",
    "capacity_ratio_pct": "기준 설계 대비 용량",
    "grade": "등급 (A=3 · B=2 · C=1)",
    "qc_voltage": "전압 검사",
    "qc_resistance": "저항 검사",
    "qc_thickness": "두께 검사",
    "qc_visual": "외관 검사",
    "qc_leak": "누액 검사",
    "qc_pass_count": "통과한 검사 (5개 중)",
}

DESIGN_LABELS = {
    "pos_thickness_um": "양극 두께 (한 면)",
    "pos_porosity": "양극 공극률",
    "pos_active_share": "양극 고체 중 활물질 부피비",
    "pos_radius_um": "양극 입자 반경",
    "neg_thickness_um": "음극 두께 (한 면)",
    "neg_porosity": "음극 공극률",
    "neg_active_share": "음극 고체 중 활물질 부피비",
    "neg_radius_um": "음극 입자 반경",
    "np_ratio": "N/P 비",
    "n_layers": "양극 적층 수",
    "cell_mass_g": "셀 무게",
    "cell_volume_cm3": "셀 부피",
    "cell_thickness_mm": "셀 두께",
    "electrolyte_g": "전해액량",
}

PERF_LABELS = {
    "capacity_ah": "용량 (0.2C)",
    "energy_wh": "에너지 (0.2C)",
    "mean_voltage_v": "평균 전압 (0.2C)",
    "wh_per_kg": "무게 에너지밀도",
    "wh_per_l": "체적 에너지밀도",
    "ice_pct": "초기 효율 (ICE)",
    "retention_2c_pct": "2C 용량 유지율",
    "dcir_mohm": "직류 내부저항 (경향)",
    "cycle_life_80": "수명 (80% 도달 사이클, 경향)",
}


def metric_label(key: str) -> str:
    """평탄화된 지표 키(cathode.rs.porosity, perf.wh_per_l, risk.short_circuit)의 라벨."""
    from .types import RISK_LABELS
    parts = key.split(".")
    name = parts[-1]
    if parts[0] == "perf":
        return PERF_LABELS.get(name, name)
    if parts[0] == "risk":
        return RISK_LABELS.get(name, name) + " 리스크"
    if parts[0] == "design":
        return DESIGN_LABELS.get(name, name)
    prefix = {"cathode": "양극 ", "anode": "음극 "}.get(parts[0], "")
    return prefix + OUTPUT_LABELS.get(name, name)
