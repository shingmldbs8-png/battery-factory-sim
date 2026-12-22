"""슬리팅 확대 무대용 무늬·반사 이미지 만들기 (docs/design/13_visual_pilot.md 13.4).

    py tools/build_textures.py

외부 그림을 쓰지 않고 계산으로만 만든다(저작권 문제 없음). 표준 라이브러리만 사용.
값은 보기 좋게 정한 화면용이며 측정값이 아니다.
"""
import math
import random
import struct
import zlib
from pathlib import Path

UNITY = Path(__file__).resolve().parent.parent / "unity" / "BatteryFactory" / "Assets"
ART = UNITY / "Art" / "Stage"
ENV = UNITY / "Resources" / "Stage"
N = 512


def write_png(path, w, h, rgb):
    raw = b"".join(b"\0" + bytes(rgb[y * w * 3:(y + 1) * w * 3]) for y in range(h))

    def chunk(tag, data):
        return struct.pack(">I", len(data)) + tag + data + struct.pack(">I", zlib.crc32(tag + data))

    path.write_bytes(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
                     + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def tile_noise(cells_x, cells_y, rnd):
    """가로세로가 이어지는 부드러운 잡음 (0~1)."""
    grid = [[rnd.random() for _ in range(cells_x)] for _ in range(cells_y)]

    def at(x, y):
        fx, fy = x * cells_x / N, y * cells_y / N
        ix, iy = int(fx), int(fy)
        tx, ty = fx - ix, fy - iy
        tx, ty = tx * tx * (3 - 2 * tx), ty * ty * (3 - 2 * ty)
        a, b = grid[iy % cells_y], grid[(iy + 1) % cells_y]
        x0, x1 = ix % cells_x, (ix + 1) % cells_x
        return (a[x0] * (1 - tx) + a[x1] * tx) * (1 - ty) + (b[x0] * (1 - tx) + b[x1] * tx) * ty
    return at


def height(layers):
    return [[sum(w * f(x, y) for w, f in layers) for x in range(N)] for y in range(N)]


def normal_map(h, strength):
    out = bytearray()
    for y in range(N):
        up, dn = h[(y + 1) % N], h[y - 1]
        row = h[y]
        for x in range(N):
            dx = (row[(x + 1) % N] - row[x - 1]) * strength
            dy = (up[x] - dn[x]) * strength
            k = 1 / math.sqrt(dx * dx + dy * dy + 1)
            # PNG는 위에서 아래로 쌓이므로 y 방향을 뒤집는다
            out += bytes((int((-dx * k * .5 + .5) * 255), int((dy * k * .5 + .5) * 255), int((k * .5 + .5) * 255)))
    return out


def write_hdr(path, w, h, px):
    out = bytearray(f"#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y {h} +X {w}\n".encode())
    for r, g, b in px:
        m = max(r, g, b)
        if m < 1e-6:
            out += b"\0\0\0\0"
            continue
        f, e = math.frexp(m)
        s = f * 256 / m
        out += bytes((int(r * s), int(g * s), int(b * s), e + 128))
    path.write_bytes(out)


def studio():
    """사진 스튜디오 같은 반사 환경: 어두운 방 + 넓은 조명판 셋."""
    w, h = 512, 256
    # (방위각, 고도, 폭, 높이, 밝기, 색)  각도는 도
    boxes = [(-60, 60, 44, 18, 5.0, (1.0, .99, .97)), (115, 35, 18, 46, 2.4, (.95, .98, 1.0)),
             (20, 24, 80, 5, 1.6, (1.0, .99, .97))]
    px = []
    for y in range(h):
        el = 90 - (y + .5) / h * 180
        base = .05 + .13 * max(0., min(1., (el + 20) / 110))
        # 눈높이의 밝은 벽: 앞을 보는 금속 면이 죽지 않게 한다
        base += .24 * math.exp(-((el - 2) / 26) ** 2)
        for x in range(w):
            az = (x + .5) / w * 360 - 180
            r, g, b = base * .97, base * .99, base * 1.02
            glow = 1 + .35 * math.cos(math.radians(az * 3))
            r, g, b = r * glow, g * glow, b * glow
            for a, e, bw, bh, power, col in boxes:
                da = abs((az - a + 180) % 360 - 180) - bw / 2
                de = abs(el - e) - bh / 2
                edge = max(0., min(1., 1 - max(da, de) / 5))   # 가장자리 5도는 부드럽게
                edge = edge * edge * (3 - 2 * edge)
                r, g, b = r + power * edge * col[0], g + power * edge * col[1], b + power * edge * col[2]
            px.append((r, g, b))
    return w, h, px


def main():
    ART.mkdir(parents=True, exist_ok=True)
    ENV.mkdir(parents=True, exist_ok=True)
    rnd = random.Random(13)
    # 금속 결: 가로로 길고 세로로 촘촘한 줄
    brushed = height([(.6, tile_noise(3, 256, rnd)), (.4, tile_noise(8, 128, rnd))])
    write_png(ART / "metal_brushed_n.png", N, N, normal_map(brushed, .55))
    # 코팅 입자: 고운 알갱이 두 크기
    grain = height([(.55, tile_noise(170, 170, rnd)), (.3, tile_noise(80, 80, rnd)), (.15, tile_noise(20, 20, rnd))])
    write_png(ART / "coating_grain_n.png", N, N, normal_map(grain, 1.6))
    write_png(ART / "coating_grain.png", N, N,
              bytearray(v for row in grain for h in row for v in [int(255 * min(1, .72 + .42 * h))] * 3))
    write_hdr(ENV / "studio_env.hdr", *studio())
    for p in sorted([*ART.glob("*.png"), *ENV.glob("*.hdr")]):
        print(p.name, p.stat().st_size // 1024, "KB")


if __name__ == "__main__":
    main()
