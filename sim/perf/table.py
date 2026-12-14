"""사전 계산표 읽기와 다선형 보간 (C# PerfTableInterpolator와 같은 알고리즘)."""
from __future__ import annotations

import json
from pathlib import Path

import numpy as np

TABLE_DIR = Path(__file__).resolve().parents[1] / "data" / "tables"
TABLE_NAME = "perf_table_v1"

# 축 1은 두께 대신 수송 지표(sim.core.electrochem.transport_index). 고율 급감 구간(2C ≈ 2~4, 1C ≈ 5~7)을 촘촘히.
AXES = [
    ("transport_index", [0.09, 0.4, 0.8, 1.2, 1.6, 1.9, 2.2, 2.5, 2.8, 3.1, 3.4, 3.8, 4.3, 4.9, 5.5, 6.2, 7.0,
                         8.5, 11.0, 14.0]),
    ("pos_porosity", [0.18, 0.25, 0.33, 0.42, 0.50]),
    ("pos_active_share", [0.70, 0.84, 0.98]),
    ("np_ratio", [0.95, 1.10, 1.25, 1.40]),
    ("neg_porosity", [0.20, 0.30, 0.50]),
    ("pos_radius_um", [1.5, 3.0, 5.0, 7.5, 10.0]),
]


def table_point(pos_thickness_um: float, pos_porosity: float, pos_active_share: float, np_ratio: float,
                neg_porosity: float, pos_radius_um: float) -> dict[str, float]:
    """물리 설계값 → 계산표 축 값."""
    from sim.core.electrochem import transport_index
    return {"transport_index": transport_index(pos_thickness_um, pos_porosity, pos_active_share),
            "pos_porosity": pos_porosity, "pos_active_share": pos_active_share, "np_ratio": np_ratio,
            "neg_porosity": neg_porosity, "pos_radius_um": pos_radius_um}


class PerfTable:
    def __init__(self, meta: dict, data: np.ndarray):
        self.meta = meta
        self.axes = [np.asarray(a["values"], dtype=float) for a in meta["axes"]]
        self.axis_names = [a["name"] for a in meta["axes"]]
        self.c_rates = list(meta["c_rates"])
        self.points = int(meta["points"])
        shape = [len(a) for a in self.axes] + [len(self.c_rates), self.points + 1]
        self.data = data.reshape(shape)

    @classmethod
    def load(cls, directory: Path = TABLE_DIR, name: str = TABLE_NAME) -> "PerfTable":
        meta = json.loads((directory / f"{name}.meta.json").read_text(encoding="utf-8"))
        data = np.fromfile(directory / f"{name}.bin", dtype="<f4").astype(float)
        return cls(meta, data)

    def interpolate(self, point: dict[str, float]) -> tuple[np.ndarray, bool]:
        """반환: (배열[C-rate, 1+점수]: 0번 = 이용률(용량/공칭), 나머지 = 전압), 범위 밖 여부."""
        idx, frac, clamped = [], [], False
        for name, ax in zip(self.axis_names, self.axes):
            x = float(point[name])
            if x < ax[0] - 1e-9 or x > ax[-1] + 1e-9:
                clamped = True
            x = min(max(x, ax[0]), ax[-1])
            i = int(np.searchsorted(ax, x, side="right") - 1)
            i = min(max(i, 0), len(ax) - 2)
            t = (x - ax[i]) / (ax[i + 1] - ax[i])
            idx.append(i)
            frac.append(t)
        out = np.zeros(self.data.shape[-2:])
        n = len(idx)
        for corner in range(1 << n):
            w = 1.0
            sel = []
            for d in range(n):
                bit = (corner >> d) & 1
                w *= frac[d] if bit else (1.0 - frac[d])
                sel.append(idx[d] + bit)
            if w > 0.0:
                out += w * self.data[tuple(sel)]
        return out, clamped


_cache: PerfTable | None = None


def get_table() -> PerfTable | None:
    global _cache
    if _cache is None:
        try:
            _cache = PerfTable.load()
        except FileNotFoundError:
            return None
    return _cache


def reset_cache():
    global _cache
    _cache = None
