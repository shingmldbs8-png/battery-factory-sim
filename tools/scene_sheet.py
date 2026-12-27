"""StageCapture로 찍은 원통형 장면을 한 장에 모으고, 화면이 얼마나 비어 있는지 잰다 (docs/design/15_cylinder_realism.md).

    uv run --no-project --with pillow python tools/scene_sheet.py <촬영 폴더> <결과.png> [규격] [열 수]

빈 배경 = 무대 배경색(BACK)과 거의 같은 점의 비율. 모서리에 설비가 올 수 있어 모서리 색을 쓰지 않는다. 조립 장면(cyl_*)만 잰다.
규격 대신 pouch를 적으면 파우치 장면을 잰다. 적층 방식마다 같은 공정은 라미·스택 것만 쓴다 (18_pouch_zoom_realism.md).
finish를 적으면 원통형 활성화 장면(함침~품질검사)을 잰다 (19_cylinder_finish_realism.md).
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

W, BAR = 480, 18
BACK = (42, 51, 65)


def empty_share(im):
    base = BACK
    small = im.resize((240, 150)).tobytes()
    same = sum(max(abs(small[i + k] - base[k]) for k in range(3)) <= 4 for i in range(0, len(small), 3))
    return same / (len(small) // 3) * 100


def pouch_scenes(folder):
    """세 적층 방식의 그림에서 서로 다른 장면만 공정 순서대로 고른다."""
    own = {"lami_stack": None, "stack_fold": ("_fold_",), "azs": ("_zfold_", "_hotpress_")}
    files = []
    for method, steps in own.items():
        for f in folder.glob(f"{method}_*.png"):
            step = f.stem[len(method) + 1:]
            if step[:2] in ("90", "98", "99") or steps and not any(s in "_" + step for s in steps):
                continue
            files.append((step, f))
    return [f for _, f in sorted(files)]


FINISH = ("_wetting_", "_formation_", "_hot_aging_", "_rt_aging_", "_cycling_", "_grading_", "_inspection_")


def finish_scenes(folder):
    """원통형 활성화 장면. 98(라인 설비)은 뺀다."""
    return [f for f in sorted(folder.glob("[0-9]*.png"))
            if "_98_" not in f.name and any(s in f.name for s in FINISH)]


def main():
    folder, out = Path(sys.argv[1]), sys.argv[2]
    size = sys.argv[3] if len(sys.argv) > 3 else ""
    cols = int(sys.argv[4]) if len(sys.argv) > 4 else 4
    if size == "pouch":
        files = pouch_scenes(folder)
    elif size == "finish":
        files = finish_scenes(folder)
    else:
        files = [f for f in sorted(folder.glob(f"{size}*.png")) if "_cyl_" in f.name]
    if not files:
        sys.exit(f"조립 장면 그림이 없음: {folder}")
    with Image.open(files[0]) as first:
        tall = W * first.height // first.width   # 게임 창 비율(-shotView 992x944)로 찍은 그림도 눌리지 않게
    sheet = Image.new("RGB", (W * cols, (tall + BAR) * -(-len(files) // cols)))
    draw = ImageDraw.Draw(sheet)
    shares = []
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGB")
        shares.append(empty_share(im))
        x, y = i % cols * W, i // cols * (tall + BAR)
        sheet.paste(im.resize((W, tall)), (x, y + BAR))
        draw.text((x + 4, y + 3), f"{f.stem}  empty {shares[-1]:.0f}%", fill="white")
        print(f"{shares[-1]:5.1f}%  {f.stem}")
    sheet.save(out)
    print(f"빈 배경 평균 {sum(shares) / len(shares):.1f}%, 최대 {max(shares):.1f}% ({len(files)}장) → {out}")


if __name__ == "__main__":
    main()
