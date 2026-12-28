"""docs/api.md 스키마의 Pydantic 모델. C# DTO도 이 모양을 그대로 따른다."""
from __future__ import annotations

from typing import Any, Literal, Optional

from pydantic import BaseModel, Field

Level = Literal["beginner", "intermediate", "advanced"]
Confidence = Literal["high", "medium", "trend"]
Direction = Literal["up", "down", "flat"]


class SimulateRequest(BaseModel):
    cell_type: str = "pouch"
    level: Level = "intermediate"
    stacking_method: str | None = None  # 없으면 형식의 첫 방식 (pouch lami_stack, cylindrical winding)
    cathode_material: str = "nmc811"
    conditions: dict[str, dict[str, Any]] = Field(default_factory=dict)
    voltage_window: Optional["VoltageWindowIn"] = None  # 없으면 계산표 전체 범위


class VoltageWindowIn(BaseModel):
    upper_v: Optional[float] = None
    lower_v: Optional[float] = None


class CellSpec(BaseModel):
    """셀 스펙: 사용자가 정하는 값의 전부. 빈 값은 그 재료의 기본값."""
    cell_type: str = "pouch"
    level: Level = "beginner"
    stacking_method: str | None = None
    cathode_material: str = "nmc811"
    can_size: str | None = None
    upper_v: Optional[float] = None
    lower_v: Optional[float] = None
    target_wh_l: Optional[float] = None
    target_wh: Optional[float] = None


class MetricModel(BaseModel):
    value: float
    unit: str
    confidence: Confidence
    sources: list[str] = Field(min_length=1)
    note: str = ""


class RiskModel(BaseModel):
    id: str
    label: str
    score: float = Field(ge=0, le=1)
    level: Literal["low", "medium", "high"]
    cause: str
    confidence: Confidence
    sources: list[str] = Field(min_length=1)


class StepResultModel(BaseModel):
    step_id: str
    name: str
    outputs: dict[str, MetricModel]
    risks: list[RiskModel]


class CurveModel(BaseModel):
    c_rate: Optional[float] = None
    x_label: str
    y_label: str
    x: list[float]
    y: list[float]
    confidence: Confidence
    sources: list[str] = Field(min_length=1)


class RateRow(BaseModel):
    c_rate: float
    capacity_ah: MetricModel


class PerformanceOut(BaseModel):
    capacity_ah: MetricModel
    energy_wh: MetricModel
    mean_voltage_v: MetricModel
    wh_per_kg: MetricModel
    wh_per_l: MetricModel
    ice_pct: MetricModel
    retention_2c_pct: MetricModel
    dcir_mohm: MetricModel
    cycle_life_80: MetricModel
    rate_table: list[RateRow]
    curves: list[CurveModel]
    cycle_trend: CurveModel
    voltage_window: Optional["VoltageWindowOut"] = None


class VoltageWindowOut(BaseModel):
    upper_v: float
    lower_v: float
    start_ah: float
    end_ah: float
    full_curve: CurveModel


class SimulateResponse(BaseModel):
    run_id: str
    elapsed_ms: float
    cached: bool
    mode: Literal["table", "direct"]
    steps: list[StepResultModel]
    design: dict[str, MetricModel]
    performance: PerformanceOut
    risks: list[RiskModel]
    warnings: list[str]


class DesignRanges(BaseModel):
    wh_l: list[float]
    wh: list[float]


class Breakdown(BaseModel):
    mass_g: dict[str, float]
    volume_cm3: dict[str, float]


class DesignResponse(BaseModel):
    spec: CellSpec
    request: SimulateRequest
    style: float
    layers: Optional[int]
    ranges: DesignRanges
    limits: list[Literal["density_min", "density_max", "energy_min", "energy_max"]]
    breakdown: Breakdown
    response: SimulateResponse


class Change(BaseModel):
    step: str
    input: str
    value: Any


class PreviewRequest(BaseModel):
    base: SimulateRequest
    change: Change


class Effect(BaseModel):
    rank: int
    metric: str
    label: str
    direction: Direction
    magnitude: float = Field(ge=0, le=1)
    base: float
    value: float
    reason: str
    confidence: Confidence


class PreviewResponse(BaseModel):
    elapsed_ms: float
    effects: list[Effect]


class CompareRequest(BaseModel):
    a: SimulateRequest
    b: SimulateRequest
    labels: list[str] = Field(default_factory=lambda: ["A", "B"])


class DiffRow(BaseModel):
    metric: str
    label: str
    unit: str
    a: float
    b: float
    delta: float
    delta_pct: Optional[float]
    direction: Direction
    confidence: Confidence


class ChangedInput(BaseModel):
    step: str
    input: str
    a: Any
    b: Any


class CompareResponse(BaseModel):
    labels: list[str]
    a: SimulateResponse
    b: SimulateResponse
    diff: list[DiffRow]
    changed_inputs: list[ChangedInput]


class InputSpecModel(BaseModel):
    name: str
    label: str
    unit: str
    default: Any
    min: Optional[float]
    max: Optional[float]
    rec_min: Optional[float]
    rec_max: Optional[float]
    levels: list[Level]
    kind: Literal["float", "int", "choice"]
    choices: Optional[list[str]]
    description: str


class TrendRowModel(BaseModel):
    input: str
    metric: str
    direction: Direction
    reason: str
    sources: list[str]
    strength: float


class StepInfo(BaseModel):
    id: str
    module: str
    polarity: Optional[str]
    name: str
    stage: str
    inputs: list[InputSpecModel]
    trends: list[TrendRowModel]
    explain: str


class StepsResponse(BaseModel):
    steps: list[StepInfo]


class Preset(BaseModel):
    id: str
    name: str
    description: str
    request: SimulateRequest
    material_conditions: dict[str, dict[str, dict[str, Any]]] = Field(default_factory=dict)


class PresetsResponse(BaseModel):
    presets: list[Preset]


class HealthResponse(BaseModel):
    status: str
    api_version: str
    engine: str
    pybamm_version: str
    table_version: Optional[str]
    table_validated: bool
