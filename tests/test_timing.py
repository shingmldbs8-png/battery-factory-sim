"""UT-9 응답 시간 (측정값을 출력해 PROGRESS 보고에 쓴다)."""
import time

import pytest
from fastapi.testclient import TestClient

from sim.app import app
from sim.perf import performance

client = TestClient(app)


def timed(fn):
    t0 = time.perf_counter()
    r = fn()
    return r, time.perf_counter() - t0


def test_ut9_preview_fast():
    client.post("/preview", json={"base": {}, "change": {"step": "pkg", "input": "seal_temp_c", "value": 190}})
    r, sec = timed(lambda: client.post("/preview", json={
        "base": {}, "change": {"step": "cathode.rs", "input": "line_load_n_mm", "value": 900}}))
    print(f"\n/preview {sec * 1000:.1f} ms")
    assert r.status_code == 200 and sec <= 0.3


def test_ut9_simulate_table_fast():
    r, sec = timed(lambda: client.post("/simulate", json={"conditions": {"lami_stack": {"n_layers": 21}}}))
    print(f"\n/simulate (table) {sec * 1000:.1f} ms")
    assert r.status_code == 200 and sec <= 0.5


@pytest.mark.slow
def test_ut9_simulate_direct_and_cache():
    performance._direct_cache.clear()
    body = {"conditions": {"cathode.coating": {"target_loading_mg_cm2": 21.3}}}
    r1, miss = timed(lambda: client.post("/simulate", params={"mode": "direct"}, json=body))
    r2, hit = timed(lambda: client.post("/simulate", params={"mode": "direct"}, json=body))
    print(f"\n/simulate (direct) 캐시 미스 {miss:.2f} s, 캐시 히트 {hit * 1000:.1f} ms")
    assert r1.status_code == 200 and r2.json()["cached"] is True
    assert miss <= 3.0 and hit <= 0.1
