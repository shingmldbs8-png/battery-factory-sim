"""개발용 FastAPI 서버 (게임은 Unity 내장 엔진으로 오프라인 동작, 이 서버는 결과 대조용).

실행: uvicorn sim.app:app --port 8000
"""
from __future__ import annotations

import json
from pathlib import Path
from typing import Literal

from fastapi import FastAPI, Query, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse

from sim import engine
from sim.api.schemas import (CellSpec, CompareRequest, CompareResponse, DesignResponse, HealthResponse, PresetsResponse, PreviewRequest,
                             PreviewResponse, SimulateRequest, SimulateResponse, StepsResponse)
from sim.core.chain import SimError

API_VERSION = "0.4"
ROOT = Path(__file__).resolve().parents[1]
PRESETS_PATH = ROOT / "sim" / "data" / "presets.json"
CONTENT_DIR = ROOT / "content"
CONTENT_PROCESSES = ["materials", "mixing", "coating", "rs", "nd", "lami_stack", "stack_fold", "azs", "tab_weld", "pkg", "filling",
                     "formation_aging", "grading", "evaluation"]

app = FastAPI(title="배터리 공정 시뮬레이션 (개발 서버)", version=API_VERSION)


@app.exception_handler(SimError)
async def sim_error_handler(_: Request, exc: SimError):
    status = 404 if exc.code == "content_not_ready" else 422
    return JSONResponse(status_code=status, content=exc.to_dict())


@app.exception_handler(RequestValidationError)
async def validation_handler(_: Request, exc: RequestValidationError):
    first = exc.errors()[0] if exc.errors() else {}
    field = ".".join(str(x) for x in first.get("loc", []) if x != "body")
    return JSONResponse(status_code=422, content={"error": {"code": "invalid_request", "field": field,
                                                            "message": first.get("msg", "잘못된 요청"),
                                                            "allowed": None}})


@app.get("/health", response_model=HealthResponse)
def health():
    from sim.perf.pybamm_model import pybamm_version
    from sim.perf.table import get_table
    t = get_table()
    return {"status": "ok", "api_version": API_VERSION, "engine": "python", "pybamm_version": pybamm_version(),
            "table_version": t.meta["version"] if t else None,
            "table_validated": bool(t and t.meta.get("validation", {}).get("passed"))}


@app.get("/steps", response_model=StepsResponse)
def steps(level: Literal["beginner", "intermediate", "advanced"] = "advanced", cell_type: str = "pouch",
          cathode_material: str = "nmc811"):
    from sim.core.constants import CATHODES
    from sim.process.registry import CHAINS
    if cell_type not in CHAINS:
        raise SimError("not_implemented", f"'{cell_type}' 형식은 아직 준비 중입니다", "cell_type", list(CHAINS))
    if cathode_material not in CATHODES:
        raise SimError("unknown_input", f"양극재 '{cathode_material}'을(를) 모릅니다", "cathode_material", list(CATHODES))
    return {"steps": engine.steps_info(level, cell_type, cathode_material)}


@app.get("/presets", response_model=PresetsResponse)
def presets(cell_type: str = "pouch"):
    data = json.loads(PRESETS_PATH.read_text(encoding="utf-8"))
    return {"presets": [p for p in data["presets"] if p["request"].get("cell_type", "pouch") == cell_type]}


@app.post("/simulate", response_model=SimulateResponse)
def simulate(req: SimulateRequest, mode: Literal["table", "direct"] = Query("table")):
    return engine.simulate(req.model_dump(), mode)


@app.post("/design", response_model=DesignResponse)
def design(req: CellSpec):
    from sim.spec_solver import design as run_design
    return run_design(req.model_dump())


@app.post("/preview", response_model=PreviewResponse)
def preview(req: PreviewRequest):
    return engine.preview(req.base.model_dump(), req.change.model_dump())


@app.post("/compare", response_model=CompareResponse)
def compare(req: CompareRequest, mode: Literal["table", "direct"] = Query("table")):
    return engine.compare(req.a.model_dump(), req.b.model_dump(), req.labels, mode)


@app.get("/content/{process}")
def content(process: str, level: Literal["beginner", "intermediate", "advanced"] = "beginner"):
    if process not in CONTENT_PROCESSES:
        raise SimError("unknown_step", f"콘텐츠 주제 '{process}'을(를) 모릅니다", "process", CONTENT_PROCESSES)
    path = CONTENT_DIR / f"{process}.json"
    if not path.exists():
        raise SimError("content_not_ready", "학습 콘텐츠는 03_content 단계에서 추가됩니다", "process", None)
    data = json.loads(path.read_text(encoding="utf-8"))
    return {"process": process, "level": level,
            "cards": [c for c in data.get("cards", []) if c.get("level") == level],
            "quizzes": [q for q in data.get("quizzes", []) if q.get("level") == level]}
