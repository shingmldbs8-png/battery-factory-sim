import json
from pathlib import Path

import pytest

ROOT = Path(__file__).resolve().parents[1]


@pytest.fixture(scope="session")
def source_ids():
    data = json.loads((ROOT / "content" / "sources.json").read_text(encoding="utf-8"))
    return {s["id"] for s in data["sources"]}


def req(stacking="lami_stack", **conds):
    """조건 일부만 넣은 요청. 키 'cathode__rs' → 'cathode.rs'."""
    return {"cell_type": "pouch", "stacking_method": stacking,
            "conditions": {k.replace("__", "."): v for k, v in conds.items()}}
