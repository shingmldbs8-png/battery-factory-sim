"""작은 수학 도우미 (C# 이식 때 같은 식을 쓰도록 단순하게 유지)."""
import math


def clamp(x: float, lo: float, hi: float) -> float:
    return max(lo, min(hi, x))


def sigmoid(x: float) -> float:
    if x < -60:
        return 0.0
    if x > 60:
        return 1.0
    return 1.0 / (1.0 + math.exp(-x))
