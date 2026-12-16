"""공정 모듈 레지스트리와 셀 형식별 체인 정의."""
from sim.core.constants import DEFAULT_CATHODE

from .aging_degassing import AgingDegassing
from .coating import Coating
from .filling import Filling
from .formation import Formation
from .grading import Grading
from .mixing import Mixing
from .notching_drying import NotchingDrying
from .packaging import Packaging
from .roll_slit import RollSlit
from .stacking import Azs, LamiStack, StackFold
from .tab_weld import TabWeld

ELECTRODE_STEPS = [
    ("cathode.mixing", Mixing, "cathode"), ("cathode.coating", Coating, "cathode"), ("cathode.rs", RollSlit, "cathode"),
    ("anode.mixing", Mixing, "anode"), ("anode.coating", Coating, "anode"), ("anode.rs", RollSlit, "anode"),
]



def _pouch(stack_id, stack_cls):
    """파우치 조립·활성화. 적층 방식만 다르고 나머지는 같다."""
    return [("nd", NotchingDrying, None), (stack_id, stack_cls, None), ("tab_weld", TabWeld, None),
            ("pkg", Packaging, None), ("filling", Filling, None), ("formation", Formation, None),
            ("aging_degassing", AgingDegassing, None), ("grading", Grading, None)]


# 셀 형식 → 적층 방식 → 조립·활성화 단계
CHAINS = {
    "pouch": {
        "lami_stack": _pouch("lami_stack", LamiStack),
        "stack_fold": _pouch("stack_fold", StackFold),
        "azs": _pouch("azs", Azs),
    },
    # 각형·원통형은 05_formats 단계에서 추가
}

SUPPORTED_CELL_TYPES = list(CHAINS)


def build_steps(cell_type: str = "pouch", stacking_method: str = "lami_stack", cathode: str = DEFAULT_CATHODE):
    spec = ELECTRODE_STEPS + CHAINS[cell_type][stacking_method]
    return [cls(step_id, pol, cathode) for step_id, cls, pol in spec]


def all_step_ids(cell_type: str = "pouch") -> list[str]:
    ids = [s[0] for s in ELECTRODE_STEPS]
    for chain in CHAINS[cell_type].values():
        for step_id, _, _ in chain:
            if step_id not in ids:
                ids.append(step_id)
    return ids


def all_steps(cell_type: str = "pouch", cathode: str = DEFAULT_CATHODE):
    """모든 적층 방식을 포함한 전체 공정 목록 (중복 제거)."""
    seen, out = set(), []
    for method in CHAINS[cell_type]:
        for s in build_steps(cell_type, method, cathode):
            if s.id not in seen:
                seen.add(s.id)
                out.append(s)
    return out
