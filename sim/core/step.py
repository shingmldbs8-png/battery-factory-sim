"""공정 모듈 공통 인터페이스 ProcessStep."""
from __future__ import annotations

from dataclasses import replace
from typing import Any

from .constants import CATHODES, DEFAULT_CATHODE
from .state import CellState
from .types import InputSpec, Metric, Risk, TrendRow


class ProcessStep:
    """모든 공정 모듈의 부모 클래스.

    하위 클래스는 input_specs(), trend_rows(), explain_texts(), compute()를 구현한다.
    양극·음극을 같은 모듈로 처리할 때는 polarity에 'cathode' 또는 'anode'를 넣는다.
    """

    module: str = ""
    stage: str = ""  # electrode | assembly | activation
    title: str = ""
    after_performance: bool = False  # 성능 계산 뒤에 결과를 채우는 공정 (grading)

    def __init__(self, step_id: str, polarity: str | None = None, cathode: str = DEFAULT_CATHODE,
                 cell_type: str = "pouch"):
        self.id = step_id
        self.polarity = polarity
        self.cell_type = cell_type  # 형식마다 설명·방향이 다른 공정에 쓴다
        self.cathode = cathode  # 양극재 id. 범위·기본값이 재료마다 다른 입력에 쓴다

    # --- 하위 클래스가 구현 ---
    def input_specs(self) -> list[InputSpec]:
        raise NotImplementedError

    def trend_rows(self) -> list[TrendRow]:
        return []

    def explain_texts(self) -> dict[str, str]:
        return {}

    def compute(self, state: CellState, p: dict[str, Any]) -> tuple[dict[str, Metric], list[Risk]]:
        raise NotImplementedError

    def for_material(self, specs: list[InputSpec]) -> list[InputSpec]:
        """재료마다 다른 입력의 범위·기본값을 바꿔 준다 (constants.CATHODES input_overrides)."""
        over = CATHODES[self.cathode]["input_overrides"].get(self.id, {})
        return [replace(s, **over[s.name]) if s.name in over else s for s in specs]

    # --- 공통 동작 ---
    @property
    def name(self) -> str:
        if self.polarity == "cathode":
            return f"양극 {self.title}"
        if self.polarity == "anode":
            return f"음극 {self.title}"
        return self.title

    @property
    def inputs(self) -> list[InputSpec]:
        return self.input_specs()

    def defaults(self) -> dict[str, Any]:
        return {s.name: s.default for s in self.input_specs()}

    def run(self, state: CellState, params: dict[str, Any]) -> CellState:
        p = {**self.defaults(), **(params or {})}
        state.params[self.id] = p
        outputs, risks = self.compute(state, p)
        state.outputs[self.id] = outputs
        state.step_risks[self.id] = risks
        return state

    def trends(self) -> list[TrendRow]:
        return self.trend_rows()

    def explain(self, level: str) -> str:
        return self.explain_texts().get(level, "")

    def risks(self, state: CellState) -> list[Risk]:
        return state.step_risks.get(self.id, [])

    def to_spec(self) -> dict:
        """steps.json 한 항목 (Python·C# 공용)."""
        return {
            "id": self.id,
            "module": self.module,
            "polarity": self.polarity,
            "name": self.name,
            "stage": self.stage,
            "inputs": [s.to_dict() for s in self.input_specs()],
            "trends": [t.to_dict() for t in self.trend_rows()],
            "explain": self.explain_texts(),
        }
