"""재료·셀 상수. 모두 공개 자료의 대표값이며 출처 id는 content/sources.json에 있다.

정확한 수치보다 경향 재현이 목적이다. 제조사 내부 값은 쓰지 않는다.
"""

F = 96485.33212  # 패러데이 상수 [C/mol]

# PyBaMM Chen2020 (LG M50, NMC811 / 흑연-SiOx) 파라미터에서 가져온 값
CHEN = {
    "cmax_p": 63104.0,  # 양극 최대 리튬 농도 [mol/m3]
    "cmax_n": 33133.0,  # 음극 최대 리튬 농도 [mol/m3]
    "x100": 17038.0 / 63104.0,  # 만충 양극 화학량론 (PyBaMM 초기 농도 기준)
    "x0": 0.9084,  # 완방 양극 화학량론 (Chen 2020 논문)
    "y100": 29866.0 / 33133.0,  # 만충 음극 화학량론
    "y0": 0.0279,  # 완방 음극 화학량론
    "pos_thickness_m": 75.6e-6,
    "neg_thickness_m": 85.2e-6,
    "pos_eps_act": 0.665,
    "neg_eps_act": 0.75,
    "pos_radius_m": 5.22e-6,
    "neg_radius_m": 5.86e-6,
    "lower_cutoff_v": 2.5,
    "upper_cutoff_v": 4.2,
}

# 재료 밀도 [g/cm3] — 교과서·리뷰 대표값
MATERIALS = {
    "cathode": {
        "active_name": "NMC811",
        "active_density": 4.75,
        "conductive_density": 1.95,  # 카본블랙
        "binder_density": 1.78,  # PVDF
        "binder_name": "PVDF",
        "solvent": "NMP",
        "coat_porosity_dry": 0.50,  # 압연 전 건조 코팅 공극률
        "min_porosity": 0.18,  # 압연으로 도달 가능한 최소 공극률 (Meyer 2017 형태)
        "press_gamma_n_mm": 600.0,  # 압연 지수 감쇠 상수 [N/mm]
    },
    "anode": {
        "active_name": "흑연",
        "active_density": 2.26,
        "conductive_density": 1.95,
        "binder_density": 1.30,  # CMC/SBR 평균 근사
        "binder_name": "CMC/SBR",
        "solvent": "물",
        "coat_porosity_dry": 0.50,
        "min_porosity": 0.20,
        "press_gamma_n_mm": 400.0,
    },
}

# 양극재 묶음 (docs/design/09_cathode_material.md 9.4). 양극재만 바뀌고 음극·전해액·분리막은 같다.
# input_overrides: 재료마다 범위·기본값이 다른 입력. switch_trends: 다른 재료에서 이 재료로 바꿨을 때의 방향표.
DEFAULT_CATHODE = "nmc811"
CATHODES = {
    "nmc811": {
        "label": "NMC811",
        "summary": "니켈이 많은 층상 산화물. 에너지밀도가 높아 멀리 가는 전기차에 많이 써요",
        "active_density": MATERIALS["cathode"]["active_density"],
        "min_porosity": MATERIALS["cathode"]["min_porosity"],
        "cmax_p": CHEN["cmax_p"],
        "x100": CHEN["x100"],
        "x0": CHEN["x0"],
        "upper_cutoff_v": CHEN["upper_cutoff_v"],
        "life_k_factor": 1.0,
        "table": "perf_table_v1",
        "confidence_cap": "high",
        "perf_note": "",
        "perf_sources": ["pybamm_sulzer2021", "pybamm_chen2020"],
        "life_sources": ["ploehn2004", "an2016"],
        "input_overrides": {},
        "switch_trends": [
            {"metric": "perf.mean_voltage_v", "direction": "up", "reason": "NMC811은 LFP보다 높은 전압에서 반응함",
             "sources": ["pybamm_chen2020", "afshar2017"]},
            {"metric": "perf.capacity_ah", "direction": "up", "reason": "같은 무게에 리튬을 더 많이 담음",
             "sources": ["pybamm_chen2020", "prada2013"]},
            {"metric": "perf.wh_per_kg", "direction": "up", "reason": "용량과 전압이 모두 높음",
             "sources": ["pybamm_chen2020", "prada2013"]},
            {"metric": "perf.wh_per_l", "direction": "up", "reason": "활물질 밀도까지 높아 전극이 얇아짐",
             "sources": ["pybamm_chen2020", "prada2013", "lmfp_review2024"]},
            {"metric": "perf.cycle_life_80", "direction": "down",
             "reason": "상용 셀 비교에서 LFP보다 수명이 짧은 경향 (조건에 따라 다름)", "sources": ["preger2020"]},
        ],
    },
    "lfp": {
        "label": "LFP",
        "summary": "철과 인산으로 만든 양극재. 에너지밀도는 낮지만 오래 쓰고 전압이 평평해요",
        "active_density": 3.6,  # 교과서 대표값 (확인 필요). 이론 용량 약 170 mAh/g과 맞음
        "min_porosity": 0.27,  # 최대 전극 밀도 약 2.5 g/cm³ (lmfp_review2024)에 맞춤
        "cmax_p": 22806.0,  # Prada2013
        "x100": 0.0038,  # Prada2013 초기 농도
        "x0": 1.0,  # 가정: 완방에서 양극이 모두 채워짐
        "upper_cutoff_v": 3.6,  # Prada2013
        "life_k_factor": 0.7,  # 방향(LFP가 더 김)만 근거 있음. 크기는 학습용 값 (확인 필요)
        "table": "perf_table_lfp_v1",
        "confidence_cap": "medium",  # 여러 논문을 합친 자료이고 PyBaMM 관리자도 검증하지 않음
        "perf_note": "LFP 자료는 여러 논문 값을 합친 것이라 신뢰도를 보통까지만 표시",
        "perf_sources": ["pybamm_sulzer2021", "pybamm_chen2020", "prada2013", "afshar2017", "kashkooli2017"],
        "life_sources": ["ploehn2004", "an2016", "preger2020"],
        "input_overrides": {
            "cathode.mixing": {"particle_d50_um": {
                "default": 0.10, "min": 0.05, "max": 0.30, "rec_min": 0.08, "rec_max": 0.20,
                "description": "LFP 1차 입자(뭉치기 전 알갱이) 지름. 리튬이 느리게 움직여 아주 작게 만든다. 반지름 = D50/2"}},
            "cathode.rs": {"target_density_g_cc": {
                "default": 2.2, "min": 1.7, "max": 2.45, "rec_min": 2.0, "rec_max": 2.4}},
            # 같은 Ah에 기공이 약 1.48배라, NMC811과 같은 충전비(기공 채움)가 되도록 g/Ah를 키움 (우리 모델로 계산한 값)
            "filling": {"electrolyte_g_ah": {
                "default": 2.5, "min": 0.9, "max": 5.2, "rec_min": 1.9, "rec_max": 3.0,
                "description": "셀 용량 1 Ah당 넣는 전해액 무게. LFP는 같은 용량에 전극이 두꺼워 채울 구멍이 더 많다 (확인 필요)"}},
            "formation": {"cutoff_v": {"default": 3.6, "min": 3.4, "max": 3.8, "rec_min": 3.5, "rec_max": 3.65}},
        },
        "switch_trends": [
            {"metric": "perf.mean_voltage_v", "direction": "down", "reason": "LFP의 반응 전압이 약 3.4 V(리튬 기준)로 낮음",
             "sources": ["afshar2017"]},
            {"metric": "perf.capacity_ah", "direction": "down", "reason": "같은 무게에 담는 리튬이 적음",
             "sources": ["prada2013", "pybamm_chen2020"]},
            {"metric": "perf.wh_per_kg", "direction": "down", "reason": "용량과 전압이 모두 낮음",
             "sources": ["prada2013", "pybamm_chen2020"]},
            {"metric": "perf.wh_per_l", "direction": "down", "reason": "활물질 밀도까지 낮아 전극이 두꺼워짐",
             "sources": ["prada2013", "lmfp_review2024"]},
            {"metric": "perf.cycle_life_80", "direction": "up",
             "reason": "상용 셀 비교에서 LFP가 더 오래가는 경향 (조건에 따라 다름)", "sources": ["preger2020"]},
        ],
    },
}

# 셀 부품 (공개 리뷰의 대표 두께·밀도)
CELL = {
    "al_foil_um": 15.0,
    "al_density": 2.70,
    "cu_foil_um": 8.0,
    "cu_density": 8.96,
    "separator_um": 16.0,
    "separator_density": 0.95,  # PE
    "separator_porosity": 0.40,
    "electrolyte_density": 1.20,  # [g/cm3]
    "pouch_foil_mm": 0.15,
    "pouch_density": 1.7,  # 알루미늄 라미네이트 평균 근사
    "seal_width_mm": 5.0,
    "design_overhang_mm": 1.0,  # 음극이 양극보다 큰 설계 여유 (한쪽)
    "tab_mass_g_per_cm2_sheet": 0.0125,  # 탭·리드 질량을 시트 면적에 비례해 근사 (M 크기 약 2.5 g)
    "tab_space_mm": 10.0,  # 파우치 안 탭 연결 공간 (탭이 나오는 끝마다)
    "tab_ends": 2,  # 탭이 나오는 끝의 수: 2 = 양방향(양극·음극 탭이 반대쪽 끝), 1 = 단방향
    "pouch_clearance_mm": 1.0,  # 전극 적층체와 파우치 사이 여유 (한쪽)
    "ice_ref": 0.88,  # 계산표(Chen2020 셀)가 대표하는 기준 초기 효율
}

# 셀 크기 (일반 규격 예시, 특정 제품 아님): 양극 시트 가로 × 세로 [mm]
SHEET_SIZES = {
    "S": (60.0, 80.0),
    "M": (100.0, 200.0),
    "L": (100.0, 300.0),
}

# 원통형 (docs/design/14_cylindrical.md 14.4). 외형: 이름 = 지름·높이. 벽 두께·집전판: batterydesign, ank2023
# height_loss_mm: 셀 높이 − 양극 높이. 21700은 Chen2020 전극 높이 65 mm, 46시리즈는 젤리롤 71 mm에서 접힌 끝단을 뺀 가정
# 캡 무게와 46시리즈 바닥 두께, 18650·21700의 틈은 가정 (확인 필요)
def _can(d, h, wall, base, loss, gap, cap, disc, tabless):
    return {"diameter_mm": d, "height_mm": h, "wall_mm": wall, "base_mm": base, "height_loss_mm": loss, "gap_mm": gap,
            "cap_g": cap, "disc_mm": disc, "tabless": tabless}


CAN_SIZES = {
    "18650": _can(18.0, 65.0, 0.22, 0.3, 5.0, 0.20, 1.5, 0.0, False),
    "21700": _can(21.0, 70.0, 0.22, 0.3, 5.0, 0.20, 2.0, 0.0, False),
    "4680": _can(46.0, 80.0, 0.5, 0.6, 13.0, 0.25, 10.0, 0.2, True),
    "4695": _can(46.0, 95.0, 0.5, 0.6, 13.0, 0.25, 10.0, 0.2, True),
    "46120": _can(46.0, 120.0, 0.5, 0.6, 13.0, 0.25, 10.0, 0.2, True),
}
CYLINDER = {
    "can_density": 7.9,  # 니켈 도금 강 [g/cm3]
    "overhang_mm": 0.5,  # 음극 > 양극, 분리막 > 음극 (한쪽)
    "al_resistivity": 1.0 / 36914000.0,  # [Ω·m] PyBaMM Chen2020 집전체 전도도의 역수
    "cu_resistivity": 1.0 / 58411000.0,
}

# 셀 스펙 조절 범위 (docs/design/21_cell_spec.md 21.4). 충전 상한은 계산표가 있는 전압까지만, 층 수는 파우치 입력의 추천 범위 안
SPEC = {
    "voltage": {
        "nmc811": {"upper_min": 3.9, "upper_max": 4.2, "lower_min": 2.5, "lower_max": 3.2},
        "lfp": {"upper_min": 3.4, "upper_max": 3.6, "lower_min": 2.5, "lower_max": 3.0},
    },
    "layers_min": 10,
    "layers_max": 30,
    "layers_default": 20,
}

SRC_CHEN = ["pybamm_chen2020"]
SRC_PYBAMM = ["pybamm_sulzer2021", "pybamm_chen2020"]
