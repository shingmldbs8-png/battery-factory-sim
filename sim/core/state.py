"""공정 체인을 따라 흐르는 셀 상태와, 성능 모델에 넘기는 CellDesign."""
from __future__ import annotations

from dataclasses import dataclass, field, asdict
from typing import Any

from .constants import DEFAULT_CATHODE
from .types import Metric, Risk


def new_electrode(polarity: str) -> dict[str, Any]:
    return {"polarity": polarity}


@dataclass
class CellState:
    cell_type: str = "pouch"
    stacking_method: str = "lami_stack"
    cathode_material: str = DEFAULT_CATHODE
    electrodes: dict[str, dict[str, Any]] = field(
        default_factory=lambda: {"cathode": new_electrode("cathode"), "anode": new_electrode("anode")})
    assembly: dict[str, Any] = field(default_factory=dict)
    activation: dict[str, Any] = field(default_factory=dict)
    params: dict[str, dict[str, Any]] = field(default_factory=dict)  # 공정별 확정 조건
    outputs: dict[str, dict[str, Metric]] = field(default_factory=dict)  # 공정별 출력
    step_risks: dict[str, list[Risk]] = field(default_factory=dict)
    warnings: list[str] = field(default_factory=list)

    def merged_risks(self) -> list[Risk]:
        """같은 리스크 id는 가장 높은 점수 하나만 남긴다."""
        best: dict[str, Risk] = {}
        for risks in self.step_risks.values():
            for r in risks:
                if r.id not in best or r.score > best[r.id].score:
                    best[r.id] = r
        return sorted(best.values(), key=lambda r: -r.score)


@dataclass
class CellDesign:
    """PyBaMM 매핑과 에너지밀도 계산에 필요한 최종 설계값."""
    pos_thickness_um: float
    pos_porosity: float
    pos_active_share: float  # 고체 부피 중 활물질 비율
    pos_radius_um: float
    neg_thickness_um: float
    neg_porosity: float
    neg_active_share: float
    neg_radius_um: float
    np_ratio: float  # 음극 전체 용량 / 양극 사용 창 용량 (단위 면적)
    sheet_width_mm: float
    sheet_height_mm: float
    n_layers: int  # 양극 시트 수 (양면 코팅)
    ice_scale: float  # (ICE × 에이징 보정) / 기준 ICE
    cell_mass_g: float
    cell_volume_cm3: float
    cell_thickness_mm: float
    electrolyte_g: float
    cathode_material: str

    @property
    def area_m2(self) -> float:
        return self.sheet_width_mm * self.sheet_height_mm * 1e-6

    @property
    def pairs(self) -> int:
        """양극 한 면 = 전극쌍 1개. 양면 코팅이므로 2 × 시트 수."""
        return 2 * self.n_layers

    @property
    def pos_eps_act(self) -> float:
        return (1.0 - self.pos_porosity) * self.pos_active_share

    @property
    def neg_eps_act(self) -> float:
        return (1.0 - self.neg_porosity) * self.neg_active_share

    def table_point(self) -> dict[str, float]:
        """사전 계산표의 축 값 (축 1 = 수송 지표)."""
        from sim.perf.table import table_point
        return table_point(self.pos_thickness_um, self.pos_porosity, self.pos_active_share, self.np_ratio,
                           self.neg_porosity, self.pos_radius_um, self.cathode_material)

    def to_dict(self) -> dict:
        return asdict(self)
