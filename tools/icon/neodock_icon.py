"""Generate the NeoDock app icon ("Dock Flight": three glasses on a neon tray).

The icon is pixel art drawn on two grids: a hand-tuned 16x16 sprite for small sizes and a
detailed 32x32 sprite that is scaled by whole numbers for the large ones, so every size stays sharp.

Usage (needs Pillow):  python tools/icon/neodock_icon.py [output dir]
Writes NeoDock.ico, icon.png (256 px), icon-16.svg and icon-32.svg into the output dir
(default: tools/icon/out). Copy NeoDock.ico to src/NeoDock.App/Assets and icon.png to docs/images.
"""
import sys
from pathlib import Path

from PIL import Image

PALETTE = {
    "N": "#ff5fb8",  # neon rim and tray
    "n": "#7a2a5c",  # dim neon (tray glow)
    "K": "#0a0510",  # tile background
    "k": "#150b22",  # tile background, lower half
    "g": "#e9dcff",  # glass
    "G": "#8f7fb0",  # glass shade
    "R": "#ff5fb8",  # middle drink
    "r": "#ffd6ec",  # highlight
    "V": "#9d4edd",  # left drink
    "v": "#c9a4f5",
    "O": "#ffa940",  # right drink
    "o": "#ffd7a0",
    "s": "#c084fc",  # straw
    "i": "#bfe9ff",  # ice
    "D": "#3a1a55",  # tray shadow
    "w": "#ffffff",
}

SPRITE_16 = [
    ".NNNNNNNNNNNNNN.",
    "NKKKKKKKKKKKKKKN",
    "NKKKKKKKssKKKKKN",
    "NKKKKKgKsgKKKKKN",
    "NKKKKKgRsgKKKKKN",
    "NKKKKKgRRgKKKKKN",
    "NKKKKKgrRgKKKKKN",
    "NKKKKKgRRgKKKKKN",
    "NKgKgKgRRgKgKgKN",
    "NKgVgKgRRgKgOgKN",
    "NKgVgKgRRgKgOgKN",
    "NKgggKggggKgggKN",
    "NKNNNNNNNNNNNNKN",
    "NKKDDDDDDDDDDKKN",
    "NKKKKKKKKKKKKKKN",
    ".NNNNNNNNNNNNNN.",
]


def sprite_32():
    g = [["." for _ in range(32)] for _ in range(32)]

    def put(x, y, c):
        if 0 <= x < 32 and 0 <= y < 32:
            g[y][x] = c

    def rect(x0, y0, x1, y1, c):
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                put(x, y, c)

    # tile with rounded corners (radius 3) and a 1 px neon rim
    corner = {(0, 0), (1, 0), (2, 0), (0, 1), (0, 2), (1, 1)}
    for y in range(32):
        for x in range(32):
            cx, cy = min(x, 31 - x), min(y, 31 - y)
            if (cx, cy) in corner:
                continue
            edge = cx == 0 or cy == 0 or (cx, cy) in {(1, 2), (2, 1)}
            put(x, y, "N" if edge else ("K" if y < 18 else "k"))

    def glass(x0, y0, x1, y1, liquid, hi, top):
        rect(x0, y0, x0, y1, "g")
        rect(x1, y0, x1, y1, "g")
        rect(x0, y1, x1, y1, "g")
        rect(x0 + 1, y1 + 1, x1 - 1, y1 + 1, "G")
        rect(x0 + 1, top, x1 - 1, y1 - 1, liquid)
        rect(x0 + 1, top + 1, x0 + 1, y1 - 2, hi)

    # middle glass: the "magnified" one, with ice and a straw
    glass(12, 6, 19, 22, "R", "r", 9)
    rect(15, 11, 16, 12, "i")
    put(15, 11, "w")
    rect(17, 3, 17, 14, "s")
    rect(18, 2, 20, 2, "s")
    put(17, 2, "s")
    # left and right glasses
    glass(4, 14, 9, 22, "V", "v", 16)
    glass(22, 14, 27, 22, "O", "o", 16)
    rect(26, 12, 27, 13, "O")  # orange slice on the rim
    put(26, 12, "o")
    # tray and its glow
    rect(3, 24, 28, 25, "N")
    rect(4, 26, 27, 26, "D")
    rect(6, 27, 25, 27, "n")
    # sparkles
    for x, y in [(8, 7), (25, 6)]:
        put(x, y, "w")
        for dx, dy in [(-1, 0), (1, 0), (0, -1), (0, 1)]:
            put(x + dx, y + dy, "s")
    return ["".join(r) for r in g]


SPRITE_32 = sprite_32()


def rgba(c):
    h = PALETTE[c].lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


def image(rows, scale):
    n = len(rows)
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    for y, r in enumerate(rows):
        for x, c in enumerate(r):
            if c != ".":
                img.putpixel((x, y), rgba(c))
    return img.resize((n * scale, n * scale), Image.NEAREST)


def svg(rows):
    n = len(rows)
    cells = "".join(f'<rect x="{x}" y="{y}" width="1" height="1" fill="{PALETTE[c]}"/>'
                    for y, r in enumerate(rows) for x, c in enumerate(r) if c != ".")
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 {n} {n}" '
            f'shape-rendering="crispEdges">{cells}</svg>')


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parent / "out"
    out.mkdir(parents=True, exist_ok=True)
    assert all(len(r) == 16 for r in SPRITE_16) and len(SPRITE_16) == 16
    frames = {
        16: image(SPRITE_16, 1),
        32: image(SPRITE_32, 1),
        48: image(SPRITE_16, 3),
        64: image(SPRITE_32, 2),
        128: image(SPRITE_32, 4),
        256: image(SPRITE_32, 8),
    }
    big = frames[256]
    big.save(out / "NeoDock.ico", format="ICO", sizes=[(s, s) for s in frames],
             append_images=[frames[s] for s in frames if s != 256])
    big.save(out / "icon.png")
    (out / "icon-16.svg").write_text(svg(SPRITE_16), encoding="utf-8")
    (out / "icon-32.svg").write_text(svg(SPRITE_32), encoding="utf-8")
    print("written to", out)


if __name__ == "__main__":
    main()
