"""docs/models.md 의 '방향표' 부분을 Python 정의에서 다시 만든다.

실행: python -m sim.tools.export_models_doc
"""
from pathlib import Path

from sim.core.labels import metric_label
from sim.process.registry import all_steps

DOC = Path(__file__).resolve().parents[2] / "docs" / "models.md"
START, END = "<!-- TRENDS:START -->", "<!-- TRENDS:END -->"
ARROW = {"up": "↑", "down": "↓", "flat": "→"}


def render() -> str:
    lines = [START, ""]
    for s in all_steps("pouch"):
        specs = {i.name: i for i in s.input_specs()}
        lines += [f"#### {s.name} (`{s.id}`)", "", "| 조건 ↑ | 지표 | 방향 | 근거 | 출처 |", "|---|---|---|---|---|"]
        for t in s.trends():
            lines.append(f"| {specs[t.input].label} | {metric_label(t.metric)} (`{t.metric}`) | {ARROW[t.direction]} | "
                         f"{t.reason} | {', '.join(t.sources)} |")
        lines.append("")
    lines.append(END)
    return "\n".join(lines)


def main():
    text = DOC.read_text(encoding="utf-8")
    a, b = text.index(START), text.index(END) + len(END)
    DOC.write_text(text[:a] + render() + text[b:], encoding="utf-8")
    print("docs/models.md 방향표 갱신")


if __name__ == "__main__":
    main()
