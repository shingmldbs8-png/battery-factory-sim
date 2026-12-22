"""공정 모듈 공통 도우미와 출처 id 묶음."""
import math

from sim.core.types import Metric, Risk

# 출처 id (content/sources.json)
S_OVERVIEW = ["kwade2018", "heimes2018"]
S_KD = ["krieger1959"]
S_CAL = ["meyer2017"]
S_DRY = ["jaiser2016", "kwade2018"]
S_THICK = ["singh2015"]
S_PROC = ["wood2015", "kwade2018"]
S_SEI = ["an2016"]
S_MOIST = ["stich2018", "wood2015"]
S_LASER = ["lutey2015"]
S_TEXT = ["korthauer2018"]
S_WELD = ["brand2015", "shin2021"]
S_CYL = ["lges_cyl2023", "baazouzi2023"]
S_CYL_GEOM = ["baazouzi2023", "ank2023"]
S_TABLESS = ["ank2023", "baazouzi2023"]
S_HOT = ["kampker2023", "wood2015"]
S_DESIGN = ["lain2019", "korthauer2018"]
S_LIFE = ["ploehn2004", "an2016"]
S_PYBAMM = ["pybamm_sulzer2021", "pybamm_chen2020"]


def M(value: float, unit: str, confidence: str, sources: list[str], note: str = "", nd: int = 4) -> Metric:
    return Metric(round(float(value), nd), unit, confidence, list(sources), note)


def R(risk_id: str, score: float, cause: str, sources: list[str]) -> Risk:
    return Risk(risk_id, max(0.0, min(1.0, float(score))), cause, list(sources))


def residual_moisture_ppm(temp_c: float, hours: float) -> float:
    """진공 건조 뒤 남은 수분 [ppm] (지수 감소 경험식)."""
    m0 = 600.0
    m_eq = 50.0 * math.exp(-(temp_c - 110.0) / 40.0)
    tau = 5.0 * math.exp(-(temp_c - 110.0) / 30.0)
    return m_eq + (m0 - m_eq) * math.exp(-hours / tau)


def pol_ko(polarity: str) -> str:
    return {"cathode": "양극", "anode": "음극"}.get(polarity, "")
