"""게임에 넣을 한글 글꼴을 만든다: Noto Sans KR(가변, SIL OFL 1.1) → 굵기 400 고정 + 자주 쓰는 글자만.

실행: uv run --no-project --with fonttools python sim/tools/build_font.py [원본 ttf]
다음 단계: Unity 메뉴 BatteryFactory > 한글 글꼴 만들기 (글자 그림을 미리 만들어 Resources/Fonts에 저장)
"""
import sys
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont

OUT = Path(__file__).resolve().parents[2] / "unity/BatteryFactory/Assets/Fonts/NotoSansKR-Regular.ttf"
# 영문·숫자, 라틴 보충, 그리스, 문장 부호·첨자·단위·화살표·수학, 도형, 한글 자모, 전각
RANGES = [(0x20, 0x7F), (0xA0, 0x180), (0x370, 0x400), (0x2000, 0x2300), (0x2500, 0x2700), (0x3000, 0x3190), (0xFF01, 0xFF5F)]


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else "C:/Windows/Fonts/NotoSansKR-VF.ttf"
    font = instantiateVariableFont(TTFont(src), {"wght": 400})
    # KS X 1001 완성형 한글 2,350자
    codes = {ord(bytes((a, b)).decode("euc-kr")) for a in range(0xB0, 0xC9) for b in range(0xA1, 0xFF)}
    for lo, hi in RANGES:
        codes |= set(range(lo, hi))
    opt = subset.Options()
    opt.layout_features = []
    opt.name_IDs = ["*"]
    opt.hinting = False
    sub = subset.Subsetter(opt)
    sub.populate(unicodes=codes)
    sub.subset(font)
    # 줄 높이를 기존 화면 배치에 맞춘다 (Noto 원래 값은 줄 간격이 넓어 칸을 넘친다)
    em = font["head"].unitsPerEm
    asc, desc = round(em * 1.09), round(em * 0.24)
    font["hhea"].ascent, font["hhea"].descent, font["hhea"].lineGap = asc, -desc, 0
    os2 = font["OS/2"]
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = asc, -desc, 0
    os2.usWinAscent, os2.usWinDescent = asc, desc
    OUT.parent.mkdir(parents=True, exist_ok=True)
    font.save(OUT)
    print(OUT, OUT.stat().st_size // 1024, "KB", len(font.getGlyphOrder()), "glyphs")


if __name__ == "__main__":
    main()
