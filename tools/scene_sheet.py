"""StageCapture로 찍은 원통형 장면을 한 장에 모으고, 화면이 얼마나 비어 있는지 잰다 (docs/design/15_cylinder_realism.md).

    uv run --no-project --with pillow python tools/scene_sheet.py <촬영 폴더> <결과.png> [규격] [열 수]

빈 배경 = 무대 배경색(BACK)과 거의 같은 점의 비율. 모서리에 설비가 올 수 있어 모서리 색을 쓰지 않는다. 조립 장면(cyl_*)만 잰다.
"""
import sys
from pathlib import Path

from PIL import Image, ImageDraw

W, H, BAR = 480, 300, 18
BACK = (42, 51, 65)


def empty_share(im):
    base = BACK
    small = im.resize((240, 150)).tobytes()
    same = sum(max(abs(small[i + k] - base[k]) for k in range(3)) <= 4 for i in range(0, len(small), 3))
    return same / (len(small) // 3) * 100


def main():
    folder, out = Path(sys.argv[1]), sys.argv[2]
    size = sys.argv[3] if len(sys.argv) > 3 else ""
    cols = int(sys.argv[4]) if len(sys.argv) > 4 else 4
    files = [f for f in sorted(folder.glob(f"{size}*.png")) if "_cyl_" in f.name]
    if not files:
        sys.exit(f"조립 장면 그림이 없음: {folder}")
    sheet = Image.new("RGB", (W * cols, (H + BAR) * -(-len(files) // cols)))
    draw = ImageDraw.Draw(sheet)
    shares = []
    for i, f in enumerate(files):
        im = Image.open(f).convert("RGB")
        shares.append(empty_share(im))
        x, y = i % cols * W, i // cols * (H + BAR)
        sheet.paste(im.resize((W, H)), (x, y + BAR))
        draw.text((x + 4, y + 3), f"{f.stem}  empty {shares[-1]:.0f}%", fill="white")
        print(f"{shares[-1]:5.1f}%  {f.stem}")
    sheet.save(out)
    print(f"빈 배경 평균 {sum(shares) / len(shares):.1f}%, 최대 {max(shares):.1f}% ({len(files)}장) → {out}")


if __name__ == "__main__":
    main()
