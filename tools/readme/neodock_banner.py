"""Generate the animated README banner: a neon bar with a dock of glasses on the counter.

The glasses grow one after another like icons under the pointer (hover magnification).
Usage:  python tools/readme/neodock_banner.py [output file]   (default: docs/images/banner.svg)
"""
import random
import sys
from pathlib import Path

random.seed(5)
root = Path(__file__).resolve().parents[2]
out = Path(sys.argv[1]) if len(sys.argv) > 1 else root / "docs" / "images" / "banner.svg"

BG, WALL, P, P2, LILAC = "#0a0510", "#0d0716", "#ff5fb8", "#c084fc", "#d8b4fe"
VIOLET, CRIMSON, TEXT, HOT, GLASS = "#9d4edd", "#c2185b", "#f4dcea", "#ffd6ec", "#e9dcff"
FONT = "'Segoe UI', 'Noto Sans', Helvetica, Arial, sans-serif"
MONO = "'Cascadia Mono', 'Cascadia Code', Consolas, 'SFMono-Regular', Menlo, monospace"

W, H = 1200, 300
WX0, WY0, WX1, WY1 = 700, 26, 1170, 236
COUNTER = 250


def glow(fid, color, std):
    return (f'<filter id="{fid}" x="-30%" y="-60%" width="160%" height="220%">'
            f'<feGaussianBlur in="SourceAlpha" stdDeviation="{std}" result="b"/>'
            f'<feFlood flood-color="{color}"/><feComposite in2="b" operator="in" result="g"/>'
            f'<feMerge><feMergeNode in="g"/><feMergeNode in="g"/><feMergeNode in="SourceGraphic"/></feMerge></filter>')


def city():
    parts, x = [], WX0
    while x < WX1:
        w, h = random.choice([20, 28, 36]), random.randint(50, 110)
        parts.append(f'<rect x="{x}" y="{WY1-h}" width="{w}" height="{h}" fill="#1c0f33"/>')
        x += w
    x = WX0 - 8
    while x < WX1:
        w, h = random.choice([40, 48, 56]), random.randint(60, 160)
        top = WY1 - h
        parts.append(f'<rect x="{x}" y="{top}" width="{w}" height="{h}" fill="#0f0820"/>')
        for wy in range(top + 10, WY1 - 6, 12):
            for wx in range(x + 6, x + w - 6, 10):
                if random.random() < 0.22:
                    c = random.choice([P, LILAC, "#ffb3d9", CRIMSON, "#fde68a"])
                    parts.append(f'<rect x="{wx}" y="{wy}" width="4" height="5" fill="{c}" opacity="{random.uniform(0.35,0.9):.2f}"/>')
        x += w + random.choice([0, 6, 10])
    return "".join(parts)


def rain(n):
    parts = []
    for _ in range(n):
        x, d = random.uniform(WX0, WX1 + 20), random.uniform(0.7, 1.4)
        parts.append(
            f'<line x1="{x:.0f}" y1="0" x2="{x-3:.0f}" y2="{random.uniform(10,20):.0f}" stroke="#d9c7ff" opacity="{random.uniform(0.15,0.45):.2f}">'
            f'<animateTransform attributeName="transform" type="translate" from="0 {WY0-30}" to="-12 {WY1}" '
            f'dur="{d:.2f}s" begin="{-random.uniform(0,d):.2f}s" repeatCount="indefinite"/></line>')
    return "".join(parts)


def glass(kind, liquid, hi, px=5):
    """A pixel glass drawn with its bottom centre at (0, 0)."""
    w, h, top = (6, 10, 3) if kind == "tall" else (6, 7, 2)
    rects = []

    def r(x, y, ww, hh, c):
        rects.append(f'<rect x="{(x - w/2)*px:.0f}" y="{(y - h)*px}" width="{ww*px}" height="{hh*px}" fill="{c}"/>')

    r(0, 0, 1, h, GLASS)
    r(w - 1, 0, 1, h, GLASS)
    r(0, h - 1, w, 1, GLASS)
    r(1, top, w - 2, h - 1 - top, liquid)
    r(1, top + 1, 1, h - 3 - top, hi)
    if kind == "tall":
        r(3, -2, 1, 7, P2)
        r(4, -2, 1, 1, P2)
    return "".join(rects)


DRINKS = [("short", VIOLET, "#c9a4f5"), ("tall", P, HOT), ("short", "#ffa940", "#ffd7a0"),
          ("tall", "#22d3ee", "#cffafe"), ("short", "#4ade80", "#bbf7d0"), ("tall", VIOLET, "#c9a4f5"),
          ("short", P, HOT)]
STEP, DUR = 58, 4.2
DX0 = 70
dock = []
for i, (kind, liquid, hi) in enumerate(DRINKS):
    x = DX0 + i * STEP + STEP // 2
    begin = i * 0.22
    dock.append(
        f'<g transform="translate({x},{COUNTER - 8})"><g>{glass(kind, liquid, hi)}'
        f'<animateTransform attributeName="transform" type="scale" values="1;1;1.45;1;1" '
        f'keyTimes="0;0.02;0.1;0.18;1" dur="{DUR}s" begin="{begin:.2f}s" repeatCount="indefinite"/></g></g>')
tray_w = len(DRINKS) * STEP + 16

banner = f"""<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" viewBox="0 0 {W} {H}" role="img" aria-label="NeoDock: a fast, lightweight dock launcher for Windows">
  <defs>
    {glow("g", P, 6)}{glow("gs", P, 2)}
    <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#05030a"/><stop offset="0.55" stop-color="#22103a"/><stop offset="1" stop-color="#4a1240"/>
    </linearGradient>
    <linearGradient id="counter" x1="0" y1="0" x2="0" y2="1">
      <stop offset="0" stop-color="#2a1238"/><stop offset="0.12" stop-color="#170a22"/><stop offset="1" stop-color="#07040c"/>
    </linearGradient>
    <radialGradient id="spill" cx="0.25" cy="0.35" r="0.5">
      <stop offset="0" stop-color="{P}" stop-opacity="0.18"/><stop offset="1" stop-color="{P}" stop-opacity="0"/>
    </radialGradient>
    <clipPath id="fr"><rect width="{W}" height="{H}" rx="16"/></clipPath>
    <clipPath id="win"><rect x="{WX0}" y="{WY0}" width="{WX1-WX0}" height="{WY1-WY0}"/></clipPath>
  </defs>
  <g clip-path="url(#fr)">
  <rect width="{W}" height="{H}" fill="{WALL}"/>
  <rect width="{W}" height="{H}" fill="url(#spill)"/>
  <g clip-path="url(#win)">
    <rect x="{WX0}" y="{WY0}" width="{WX1-WX0}" height="{WY1-WY0}" fill="url(#sky)"/>
    <circle cx="{WX0+360}" cy="{WY0+46}" r="20" fill="#ffe4f2" opacity="0.85"/>
    <circle cx="{WX0+369}" cy="{WY0+40}" r="18" fill="#05030a" opacity="0.9"/>
    <g shape-rendering="crispEdges">{city()}</g>
    {rain(60)}
  </g>
  <g fill="#2c1a40" shape-rendering="crispEdges">
    <rect x="{WX0-6}" y="{WY0-6}" width="{WX1-WX0+12}" height="6"/>
    <rect x="{WX0-6}" y="{WY0-6}" width="6" height="{WY1-WY0+12}"/>
    <rect x="{WX1}" y="{WY0-6}" width="6" height="{WY1-WY0+12}"/>
    <rect x="{(WX0+WX1)//2-3}" y="{WY0}" width="6" height="{WY1-WY0}"/>
    <rect x="{WX0}" y="{WY0+92}" width="{WX1-WX0}" height="5"/>
  </g>

  <g filter="url(#g)">
    <text x="60" y="104" font-family="{FONT}" font-size="74" font-weight="700" fill="{HOT}" stroke="{P}" stroke-width="2">NeoDock</text>
    <animate attributeName="opacity" values="1;1;0.45;1;0.7;1;1" keyTimes="0;0.84;0.86;0.88;0.91;0.93;1" dur="6s" repeatCount="indefinite"/>
  </g>
  <text x="64" y="140" font-family="{MONO}" font-size="19" fill="{TEXT}">a fast, lightweight dock launcher for Windows<tspan fill="{P}">_<animate attributeName="opacity" values="1;1;0;0" keyTimes="0;0.5;0.5;1" dur="1.1s" repeatCount="indefinite"/></tspan></text>

  <rect x="0" y="{COUNTER}" width="{W}" height="{H-COUNTER}" fill="url(#counter)"/>
  <rect x="0" y="{COUNTER}" width="{W}" height="2" fill="{P}" opacity="0.55" filter="url(#gs)"/>
  <rect x="{DX0-8}" y="{COUNTER-8}" width="{tray_w}" height="6" rx="2" fill="{P}" filter="url(#gs)"/>
  <rect x="{DX0-4}" y="{COUNTER-2}" width="{tray_w-8}" height="3" fill="#3a1a55"/>
  <g shape-rendering="crispEdges">{''.join(dock)}</g>
  </g>
</svg>
"""
out.write_text(banner, encoding="utf-8")
print("written", out)
