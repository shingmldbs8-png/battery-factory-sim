"""IT-3 API 스키마, UT-7 Metric 신뢰도·출처, UT-8 입력 검증, preview·compare·content."""
import json
from pathlib import Path

import pytest
from fastapi.testclient import TestClient

from sim.app import app

client = TestClient(app)
ROOT = Path(__file__).resolve().parents[1]


def walk_metrics(obj, path=""):
    """응답 안의 모든 Metric 모양 객체를 찾는다."""
    if isinstance(obj, dict):
        if {"value", "unit", "confidence", "sources"} <= set(obj):
            yield path, obj
        for k, v in obj.items():
            yield from walk_metrics(v, f"{path}.{k}")
    elif isinstance(obj, list):
        for i, v in enumerate(obj):
            yield from walk_metrics(v, f"{path}[{i}]")


def test_health():
    r = client.get("/health")
    assert r.status_code == 200
    body = r.json()
    assert body["status"] == "ok" and body["table_version"] == "perf_table_v1"


@pytest.mark.parametrize("level", ["beginner", "intermediate", "advanced"])
def test_steps_by_level(level):
    r = client.get("/steps", params={"level": level})
    assert r.status_code == 200
    steps = r.json()["steps"]
    assert {s["id"] for s in steps} >= {"cathode.mixing", "anode.rs", "nd", "lami_stack", "azs", "pkg",
                                         "filling", "formation", "aging_degassing", "stack_fold", "tab_weld", "grading"}
    for s in steps:
        if s["id"] == "grading":
            assert s["inputs"] == []
            continue
        assert s["inputs"] and all(level in i["levels"] for i in s["inputs"])
    if level == "beginner":
        assert sum(len(s["inputs"]) for s in steps) < sum(
            len(s["inputs"]) for s in client.get("/steps", params={"level": "advanced"}).json()["steps"])


def test_presets():
    r = client.get("/presets")
    assert r.status_code == 200
    assert [p["id"] for p in r.json()["presets"]] == ["balanced", "high_energy", "high_power"]


def test_it3_ut7_simulate_schema_and_confidence(source_ids):
    r = client.post("/simulate", json={"conditions": {}})
    assert r.status_code == 200, r.text
    body = r.json()
    metrics = list(walk_metrics(body))
    assert len(metrics) > 60
    for path, m in metrics:
        assert m["confidence"] in ("high", "medium", "trend"), path
        assert m["sources"] and set(m["sources"]) <= source_ids, (path, m["sources"])
    for risk in body["risks"]:
        assert set(risk["sources"]) <= source_ids
    for c in body["performance"]["curves"] + [body["performance"]["cycle_trend"]]:
        assert set(c["sources"]) <= source_ids
    assert len(body["performance"]["curves"]) == 3
    assert body["mode"] == "table"


def test_ut8_out_of_range():
    r = client.post("/simulate", json={"conditions": {"cathode.rs": {"line_load_n_mm": -5}}})
    assert r.status_code == 422
    err = r.json()["error"]
    assert err["code"] == "out_of_range" and err["field"] == "cathode.rs.line_load_n_mm"
    assert err["allowed"] == [0.0, 3000.0]


def test_invalid_request_format():
    r = client.post("/simulate", json={"level": "expert"})
    assert r.status_code == 422 and r.json()["error"]["code"] == "invalid_request"


def test_not_implemented_cell_type():
    r = client.post("/simulate", json={"cell_type": "prismatic"})
    assert r.status_code == 422 and r.json()["error"]["code"] == "not_implemented"


def test_preview():
    r = client.post("/preview", json={"base": {"conditions": {}},
                                      "change": {"step": "cathode.rs", "input": "line_load_n_mm", "value": 1100}})
    assert r.status_code == 200, r.text
    effects = {e["metric"]: e for e in r.json()["effects"]}
    assert effects["cathode.rs.porosity"]["direction"] == "down"
    assert effects["perf.wh_per_l"]["direction"] == "up"
    assert effects["perf.retention_2c_pct"]["direction"] == "down"
    ranks = [e["rank"] for e in r.json()["effects"]]
    assert ranks == sorted(ranks) and ranks[0] == 1


def test_compare():
    presets = {p["id"]: p["request"] for p in client.get("/presets").json()["presets"]}
    r = client.post("/compare", json={"a": presets["balanced"], "b": presets["high_energy"]})
    assert r.status_code == 200, r.text
    body = r.json()
    diff = {d["metric"]: d for d in body["diff"]}
    assert diff["perf.wh_per_l"]["direction"] == "up"
    assert diff["perf.retention_2c_pct"]["direction"] == "down"
    assert any(c["step"] == "cathode.coating" for c in body["changed_inputs"])


def test_content_not_ready_or_valid():
    r = client.get("/content/rs", params={"level": "beginner"})
    if (ROOT / "content" / "rs.json").exists():
        assert r.status_code == 200
    else:
        assert r.status_code == 404 and r.json()["error"]["code"] == "content_not_ready"
    assert client.get("/content/unknown").status_code == 422
