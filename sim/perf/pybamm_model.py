"""PyBaMM DFN 직접 계산 (단위 면적 1 m2 전극쌍 기준).

SPMe 대신 DFN을 쓰는 이유: SPMe는 두꺼운·저공극 전극의 고율 방전에서 전해액 농도가 음수가 되며
용량이 계단처럼 무너진다(비물리적). DFN은 같은 계산 시간에 완만한 감소를 준다 (docs/models.md 5절).

결과는 (최대 방전 용량 Ah/m2, 균등 50점 전압 곡선 V)로 정규화한다. 계산표와 같은 형식이다.
"""
from __future__ import annotations

import logging
import threading

import numpy as np

from sim.core.constants import CHEN

N_POINTS = 40
MODEL_NAME = "DFN"
C_RATES = (0.2, 1.0, 2.0)

_lock = threading.Lock()
_model = None
_base = None


def _init():
    global _model, _base
    if _model is None:
        import pybamm
        pybamm.set_logging_level("ERROR")
        logging.getLogger("pybamm").setLevel(logging.ERROR)
        _model = pybamm.lithium_ion.DFN()
        _base = pybamm.ParameterValues("Chen2020")
    return _model, _base


def pybamm_version() -> str:
    import pybamm
    return pybamm.__version__


def _run(model, params, exp, solver=None):
    import pybamm
    sim = pybamm.Simulation(model, parameter_values=params, experiment=exp, solver=solver)
    sol = sim.solve()
    q = np.asarray(sol["Discharge capacity [A.h]"].entries, dtype=float)
    v = np.asarray(sol["Voltage [V]"].entries, dtype=float)
    return q, v, str(sol.termination)


def _complete(v: np.ndarray, termination: str) -> bool:
    """컷오프 전압 또는 시간 한도로 정상 종료했는가 (솔버 실패로 중간에 끊긴 결과 거르기)."""
    return len(v) > 2 and (v[-1] <= CHEN["lower_cutoff_v"] + 0.05 or "time" in termination.lower())


def solve_curve(overrides: dict, q_nom: float, c_rate: float) -> tuple[float, np.ndarray]:
    """한 C-rate 방전. 반환: (용량 Ah/m2, 전압 N_POINTS점).

    기본 솔버(IDAKLU)가 수렴 실패하면 허용오차를 조이거나(1e-7) 풀어서(1e-4) 다시 풀고,
    그래도 안 되면 CasadiSolver(safe)로 푼다.
    바로 컷오프에 닿는 경우는 용량 0.
    """
    import pybamm
    with _lock:
        model, base = _init()
        params = base.copy()
        params.update(overrides)
        current = c_rate * q_nom
        hours = 1.5 / c_rate + 0.5
        exp = pybamm.Experiment([f"Discharge at {current:.6g} A for {hours:.3g} hours or until {CHEN['lower_cutoff_v']} V"])
        q = v = None
        best = None  # 모든 솔버가 중간에 끊기면 가장 멀리 간 결과를 쓴다
        solvers = (None, pybamm.IDAKLUSolver(rtol=1e-7, atol=1e-9), pybamm.IDAKLUSolver(rtol=1e-4, atol=1e-6),
                   pybamm.CasadiSolver(mode="safe", dt_max=30))
        for solver in solvers:
            try:
                q, v, term = _run(model, params, exp, solver)
            except Exception:
                continue
            if _complete(v, term):
                best = (q, v)
                break
            if best is None or q[-1] > best[0][-1]:
                best = (q, v)
        q, v = best if best else (None, None)
    if q is None or len(q) < 3 or q[-1] <= 1e-9:
        return 0.0, np.full(N_POINTS, CHEN["lower_cutoff_v"])
    order = np.argsort(q)
    q, v = q[order], v[order]
    grid = np.linspace(0.0, q[-1], N_POINTS)
    return float(q[-1]), np.interp(grid, q, v)
