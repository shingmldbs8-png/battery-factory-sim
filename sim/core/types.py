"""공통 데이터 타입: 입력 사양, 방향표 행, 결과 값(Metric), 리스크."""
from __future__ import annotations

from dataclasses import dataclass, field, asdict
from typing import Any

LEVELS = ("beginner", "intermediate", "advanced")
CONFIDENCES = ("high", "medium", "trend")
DIRECTIONS = ("up", "down", "flat")
ALL_LEVELS = list(LEVELS)
MID_UP = ["intermediate", "advanced"]
ADV = ["advanced"]


@dataclass
class InputSpec:
    """조건 하나의 사양. kind가 choice면 choices 중 하나를 고른다."""
    name: str
    label: str
    unit: str
    default: Any
    min: float | None = None
    max: float | None = None
    rec_min: float | None = None
    rec_max: float | None = None
    levels: list[str] = field(default_factory=lambda: list(ALL_LEVELS))
    kind: str = "float"  # float | int | choice
    choices: list[str] | None = None
    description: str = ""

    def to_dict(self) -> dict:
        return asdict(self)


@dataclass
class TrendRow:
    """방향표 한 줄: 입력을 올리면 지표가 어느 방향으로 가는가."""
    input: str
    metric: str
    direction: str
    reason: str
    sources: list[str]
    strength: float = 0.5

    def to_dict(self) -> dict:
        return asdict(self)


@dataclass
class Metric:
    value: float
    unit: str
    confidence: str
    sources: list[str]
    note: str = ""

    def to_dict(self) -> dict:
        return {"value": self.value, "unit": self.unit, "confidence": self.confidence,
                "sources": list(self.sources), "note": self.note}


RISK_LABELS = {
    "agglomeration": "슬러리 응집",
    "binder_migration": "바인더 마이그레이션",
    "coating_crack": "코팅 크랙",
    "residual_solvent": "잔류 용매",
    "particle_crack": "입자 깨짐",
    "burr": "버(burr)",
    "dust": "분진·스패터",
    "binder_damage": "바인더 열손상",
    "misalignment": "적층 정렬 불량",
    "short_circuit": "내부 단락",
    "lithium_plating": "리튬 석출",
    "separator_damage": "분리막 기공 막힘·수축",
    "separator_wrinkle": "분리막 주름",
    "weld_damage": "탭 용접 손상",
    "electrode_break": "전극 끊어짐",
    "can_crack": "캔 균열",
    "leak": "누액",
    "seal_insulation": "실링부 절연 손상",
    "poor_wetting": "함침 부족",
    "gas": "가스 발생",
    "moisture": "수분 잔류",
}


def risk_level(score: float) -> str:
    if score < 0.33:
        return "low"
    if score < 0.66:
        return "medium"
    return "high"


@dataclass
class Risk:
    id: str
    score: float
    cause: str
    sources: list[str]
    confidence: str = "trend"

    @property
    def label(self) -> str:
        return RISK_LABELS.get(self.id, self.id)

    @property
    def level(self) -> str:
        return risk_level(self.score)

    def to_dict(self) -> dict:
        return {"id": self.id, "label": self.label, "score": round(self.score, 4), "level": self.level,
                "cause": self.cause, "confidence": self.confidence, "sources": list(self.sources)}
