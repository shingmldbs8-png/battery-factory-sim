"""전압 범위 → 0.2C~2C 방전 곡선 가운데 쓰는 구간 (docs/design/21_cell_spec.md 21.4).

계산표는 충전 상한 4.2 V(LFP 3.6 V)에서 하한 2.5 V까지 방전한 곡선이다. 범위를 좁히면 이 곡선의 앞과 뒤를 잘라 쓴다.
- 앞(충전 상한): 쉬는 전압(공개 전위식)이 상한과 같아지는 자리까지 덜 채운다
- 뒤(방전 하한): 곡선이 하한 전압에 닿는 자리에서 멈춘다
범위를 넓히는 쪽은 계산표가 없어 다루지 않는다.
"""
from __future__ import annotations

from math import exp, tanh

import numpy as np

from sim.core.constants import CATHODES, CHEN
from sim.core.electrochem import cyclable_ah_m2, neg_y100, q_pos_window_ah_m2


def ocp_negative(y: float) -> float:
    """흑연-SiOx 전위 [V] (Chen 2020)."""
    return (1.9793 * exp(-39.3631 * y) + 0.2482 - 0.0909 * tanh(29.8538 * (y - 0.1234))
            - 0.04478 * tanh(14.9159 * (y - 0.2769)) - 0.0205 * tanh(30.4444 * (y - 0.6103)))


def ocp_positive(x: float, cathode: str) -> float:
    """양극 전위 [V]. NMC811은 Chen 2020, LFP는 Afshar 2017."""
    if cathode == "lfp":
        return 3.4077 - 0.020269 * x + 0.5 * exp(-150.0 * x) - 0.9 * exp(-30.0 * (1.0 - x))
    return (-0.8090 * x + 4.4875 - 0.0428 * tanh(18.5138 * (x - 0.5542))
            - 17.7326 * tanh(15.7890 * (x - 0.3117)) + 17.5842 * tanh(15.9308 * (x - 0.3120)))


def rest_voltage(q_frac: float, np_ratio: float, cathode: str) -> float:
    """만충에서 가역 용량의 q_frac만큼 방전한 뒤 쉬는 전압 [V]. 두께와 상관없는 비율로만 계산한다."""
    m = CATHODES[cathode]
    qpw = q_pos_window_ah_m2(100.0, 0.6, cathode)
    q = q_frac * cyclable_ah_m2(100.0, 0.6, np_ratio, cathode)
    x = m["x100"] + q / qpw * (m["x0"] - m["x100"])
    y = neg_y100(np_ratio)[0] - q / (qpw * np_ratio)
    return ocp_positive(x, cathode) - ocp_negative(y)


def upper_cut(upper_v: float, np_ratio: float, cathode: str) -> float:
    """충전 상한을 낮출 때 덜 채우는 양 (가역 용량 대비 0~1)."""
    top = CATHODES[cathode]["upper_cutoff_v"]
    if upper_v >= top - 1e-9:
        return 0.0
    if upper_v >= rest_voltage(0.0, np_ratio, cathode):
        return 0.0  # 계산표의 만충 상태가 쉴 때 전압(약 4.18 V)이 이미 상한보다 낮다
    lo, hi = 0.0, 0.95
    for _ in range(40):
        mid = (lo + hi) / 2.0
        if rest_voltage(mid, np_ratio, cathode) > upper_v:
            lo = mid
        else:
            hi = mid
    return (lo + hi) / 2.0


def lower_cut(v: np.ndarray, lower_v: float) -> float:
    """곡선이 하한 전압에 닿는 자리 (곡선 전체 길이 대비 0~1)."""
    n = len(v)
    v = [float(x) for x in v]
    for i in range(1, n):
        if v[i] < lower_v:
            if v[i - 1] <= lower_v:
                return (i - 1) / (n - 1)
            return (i - 1 + (v[i - 1] - lower_v) / (v[i - 1] - v[i])) / (n - 1)
    return 1.0


def value_at(v: np.ndarray, pos: float) -> float:
    """균등 간격 곡선의 pos(0~1) 자리 전압."""
    n = len(v)
    u = pos * (n - 1)
    i = min(n - 2, int(u))
    return float(v[i] + (v[i + 1] - v[i]) * (u - i))


def cut_curve(v: np.ndarray, start: float, end: float) -> tuple[np.ndarray, float]:
    """쓰는 구간만 남긴 곡선 (점 수는 같음)과 평균 전압. 평균은 원래 점을 모두 지나는 꺾은선으로 정확히 적분한다."""
    n = len(v)
    out = np.array([value_at(v, start + (end - start) * i / (n - 1)) for i in range(n)])
    if end - start <= 1e-12:
        return out, float(out[0])
    xs = [start] + [i / (n - 1) for i in range(n) if start < i / (n - 1) < end] + [end]
    ys = [value_at(v, x) for x in xs]
    area = 0.0
    for i in range(len(xs) - 1):
        area += (ys[i] + ys[i + 1]) * 0.5 * (xs[i + 1] - xs[i])
    return out, area / (end - start)


def resolve(window: dict | None, cathode: str) -> tuple[float, float] | None:
    """요청의 voltage_window → (상한, 하한). 비었거나 기본 범위면 None."""
    if not window:
        return None
    from sim.core.chain import SimError
    from sim.core.constants import SPEC
    lim = SPEC["voltage"][cathode]
    up = window.get("upper_v")
    lo = window.get("lower_v")
    up = lim["upper_max"] if up is None else float(up)
    lo = lim["lower_min"] if lo is None else float(lo)
    for key, value, a, b, label in (("upper_v", up, lim["upper_min"], lim["upper_max"], "충전 상한 전압"),
                                    ("lower_v", lo, lim["lower_min"], lim["lower_max"], "방전 하한 전압")):
        if not a - 1e-9 <= value <= b + 1e-9:
            raise SimError("out_of_range", f"{label}이(가) 허용 범위 밖입니다", f"voltage_window.{key}", [a, b])
    if up >= lim["upper_max"] - 1e-9 and lo <= CHEN["lower_cutoff_v"] + 1e-9:
        return None
    return up, lo
