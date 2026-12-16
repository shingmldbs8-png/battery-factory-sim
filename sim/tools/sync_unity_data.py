"""Python이 만든 데이터를 Unity 프로젝트로 복사한다 (IT-10 해시 기록 포함).

실행: python -m sim.tools.sync_unity_data
대상: unity/BatteryFactory/Assets/Resources/SimData/ (게임 데이터)
      unity/BatteryFactory/Assets/Tests/Data/       (골든 벡터, 빌드 제외)
"""
from __future__ import annotations

import hashlib
import json
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "unity" / "BatteryFactory"
SIMDATA = PROJECT / "Assets" / "Resources" / "SimData"
TESTDATA = PROJECT / "Assets" / "Tests" / "Data"

FILES = [
    (ROOT / "sim/data/steps.json", SIMDATA / "steps.json"),
    (ROOT / "sim/data/presets.json", SIMDATA / "presets.json"),
    (ROOT / "sim/data/process_map.json", SIMDATA / "process_map.json"),
    (ROOT / "sim/data/tables/perf_table_v1.meta.json", SIMDATA / "perf_table_v1.meta.json"),
    # Unity는 .bytes 확장자만 TextAsset 바이너리로 읽는다
    (ROOT / "sim/data/tables/perf_table_v1.bin", SIMDATA / "perf_table_v1.bytes"),
    (ROOT / "sim/data/tables/perf_table_lfp_v1.meta.json", SIMDATA / "perf_table_lfp_v1.meta.json"),
    (ROOT / "sim/data/tables/perf_table_lfp_v1.bin", SIMDATA / "perf_table_lfp_v1.bytes"),
    (ROOT / "content/sources.json", SIMDATA / "content" / "sources.json"),
    (ROOT / "sim/data/golden/golden_vectors.json", TESTDATA / "golden_vectors.json"),
]


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def plan() -> list[tuple[Path, Path]]:
    files = list(FILES)
    for p in sorted((ROOT / "content").glob("*.json")):
        if p.name != "sources.json":
            files.append((p, SIMDATA / "content" / p.name))
    return files


def main() -> int:
    if not (PROJECT / "ProjectSettings").exists():
        print("Unity 프로젝트가 아직 없습니다. Unity Hub로 unity/BatteryFactory 를 먼저 만드세요 (docs/PC_SETUP_WINDOWS.md 9번).")
        return 1
    manifest = {}
    for src, dst in plan():
        if not src.exists():
            print(f"없음 (건너뜀): {src.relative_to(ROOT)}")
            continue
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(src, dst)
        manifest[str(dst.relative_to(PROJECT))] = {"source": str(src.relative_to(ROOT)), "sha256": sha256(src)}
    (SIMDATA / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"{len(manifest)}개 파일 동기화 완료 → {SIMDATA.relative_to(ROOT)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
