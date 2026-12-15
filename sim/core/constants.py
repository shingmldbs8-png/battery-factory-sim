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

SRC_CHEN = ["pybamm_chen2020"]
SRC_PYBAMM = ["pybamm_sulzer2021", "pybamm_chen2020"]
