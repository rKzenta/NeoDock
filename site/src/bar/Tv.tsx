import { memo, useEffect, useRef, useState } from "react";
import { cocktailGrid } from "./Cocktail";
import { quadMatrix, type Pt } from "./perspective";
import { drawText, textWidth } from "./pixelFont";
import { seeded } from "./random";
import { useReducedMotion } from "./useScrollProgress";

/*
 * The bar's wall TV, drawn at the art's own resolution: the screen is ~90x58 px on the 512-wide wall, so the picture
 * is a 92x60 canvas (1 px of overscan on each side) warped onto the screen's corners and scaled up with
 * `image-rendering: pixelated`, so its pixels match the wall's. Channels are draw functions ticking at 10 fps.
 */

/** Picture size in canvas pixels; one canvas pixel is about one wall pixel. */
const W = 92;
const H = 60;
/** Overscan in canvas pixels on each side: the visible screen is (W - 2*OS) x (H - 2*OS). */
const OS = 1;
const FPS = 10;
const NOISE_MS = 280;
const CHANNEL_MS = 6500;
/** Tick used for the still frame of every channel under reduced motion (blinking things are on). */
const STILL = 4;

type Draw = (ctx: CanvasRenderingContext2D, t: number) => void;

// ---- helpers ----------------------------------------------------------------------------------------------------

const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5].map((v) => (v + 0.5) / 16);

/** A two-color background, Bayer-dithered by `f(x, y)` in 0..1 (0 = `a`, 1 = `b`); rendered once and cached. */
function ditherBg(a: string, b: string, f: (x: number, y: number) => number) {
  let cache: HTMLCanvasElement | null = null;
  return (ctx: CanvasRenderingContext2D) => {
    if (!cache) {
      cache = document.createElement("canvas");
      cache.width = W;
      cache.height = H;
      const c = cache.getContext("2d")!;
      c.fillStyle = a;
      c.fillRect(0, 0, W, H);
      c.fillStyle = b;
      for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (f(x, y) > BAYER[(y % 4) * 4 + (x % 4)]) c.fillRect(x, y, 1, 1);
    }
    ctx.drawImage(cache, 0, 0);
  };
}

/** Draws char-grid rows with a palette, top-left at (x, y). */
function drawRows(ctx: CanvasRenderingContext2D, rows: readonly string[], pal: Record<string, string>, x: number, y: number) {
  rows.forEach((row, gy) =>
    [...row].forEach((c, gx) => {
      if (!pal[c]) return;
      ctx.fillStyle = pal[c];
      ctx.fillRect(x + gx, y + gy, 1, 1);
    }),
  );
}

/** Text with a 1 px drop shadow, so it reads on any picture. */
function shadowText(ctx: CanvasRenderingContext2D, text: string, x: number, y: number, color: string, shadow = "#000000") {
  drawText(ctx, text, x + 1, y + 1, shadow);
  drawText(ctx, text, x, y, color);
}

const centerX = (text: string) => Math.round((W - textWidth(text)) / 2);

/** Small integer hash in 0..1, for endless procedural grids. */
function hash(x: number, y: number) {
  let h = Math.imul(x, 374761393) + Math.imul(y, 668265263);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
}

// ---- channels ---------------------------------------------------------------------------------------------------

const adBg = ditherBg("#0a0510", "#3a1650", (x, y) => 1 - Math.hypot((x - W / 2) / (W * 0.62), (y - H / 2) / (H * 0.62)));
const MARTINI = cocktailGrid({ glass: "martini", liquid: ["#ff5fb8", "#c2185b"], garnish: "cherry" });

const ad: Draw = (ctx, t) => {
  adBg(ctx);
  // martini sprite (20 wide, its drawn rows are 2..22), bobbing a pixel
  const sx = 13;
  const sy = 17 + (t % 12 < 6 ? 0 : 1);
  MARTINI.forEach((row, y) =>
    row.forEach((c, x) => {
      if (!c) return;
      ctx.fillStyle = c;
      ctx.fillRect(sx + x, sy + y, 1, 1);
    }),
  );
  shadowText(ctx, "NEODOCK", 38, 19, "#ff5fb8", "#5a1347");
  ctx.fillStyle = "#6b2a7a";
  ctx.fillRect(38, 29, textWidth("NEODOCK"), 1);
  if (t % 14 < 9) shadowText(ctx, "OUT NOW", 38, 33, "#fde68a", "#4a2a10");
};

const weatherBg = ditherBg("#0e2a4a", "#06121f", (_x, y) => y / H);
const CLOUD = [
  ".......wwww.......",
  ".....wwwwwwww.....",
  "..wwwwwwwwwwwww...",
  ".wwwwwwwwwwwwwwww.",
  "wwwwwwwwwwwwwwwwww",
  "wwwwwwwwwwwwwwwwww",
  ".sssssssssssssssss",
  "..ssssssssssssss..",
];

const weather: Draw = (ctx, t) => {
  weatherBg(ctx);
  const cx = 9;
  const cy = 15;
  // drops fall from under the cloud
  ctx.fillStyle = "#22d3ee";
  for (let i = 0; i < 5; i++) {
    const y = (t * 2 + i * 7) % 16;
    ctx.fillRect(cx + 2 + i * 3 + ((i * 5) % 2), cy + 9 + y, 1, 2);
  }
  drawRows(ctx, CLOUD, { w: "#e9dcff", s: "#9d8cc8" }, cx, cy);
  shadowText(ctx, "RAIN 98%", 36, 19, "#bfe9ff", "#04101c");
  shadowText(ctx, "3°C", 36, 33, "#fde68a", "#04101c");
};

const COMMIT_COLORS = ["#161b22", "#2c1a40", "#2c1a40", "#3a2352", "#6b2a7a", "#9d4edd", "#c2185b", "#ff5fb8"];

const commits: Draw = (ctx, t) => {
  ctx.fillStyle = "#0a0510";
  ctx.fillRect(0, 0, W, H);
  shadowText(ctx, "SHIFT LOG", centerX("SHIFT LOG"), 6, "#d8b4fe", "#2c1a40");
  // 7 rows of 2x2 cells on a 3 px pitch, scrolling left a pixel per tick
  const top = 19;
  const left = 4;
  const right = W - 4;
  const first = Math.floor(t / 3);
  ctx.save();
  ctx.beginPath();
  ctx.rect(left, top, right - left, 21);
  ctx.clip();
  for (let col = first; col < first + Math.ceil((right - left) / 3) + 2; col++)
    for (let row = 0; row < 7; row++) {
      ctx.fillStyle = COMMIT_COLORS[Math.floor(hash(col, row) ** 1.6 * COMMIT_COLORS.length)];
      ctx.fillRect(left + col * 3 - t, top + row * 3, 2, 2);
    }
  ctx.restore();
  drawText(ctx, "GITHUB", centerX("GITHUB"), 46, "#6b2a7a");
};

let city: HTMLImageElement | null = null;
/** The far street layer, loaded on first use; `onLoad` runs once it can be drawn. */
function cityImage(onLoad: () => void) {
  if (!city) {
    city = new Image();
    city.src = "/art/street-far.png";
  }
  if (!city.complete) city.addEventListener("load", onLoad, { once: true });
  return city;
}
const CITY_CROP = { x: 452, y: 86 };
const CAM_RAIN = (() => {
  const r = seeded(7);
  return Array.from({ length: 22 }, () => ({ x: r.int(0, W + 20), y: r.int(0, H), v: r.int(3, 5) }));
})();

const makeCitycam =
  (redraw: () => void): Draw =>
  (ctx, t) => {
    const img = cityImage(redraw);
    ctx.fillStyle = "#120a1b";
    ctx.fillRect(0, 0, W, H);
    if (img.complete && img.naturalWidth) ctx.drawImage(img, CITY_CROP.x, CITY_CROP.y, W, H, 0, 0, W, H);
    // pixel rain, slanting a little
    ctx.fillStyle = "rgba(170, 200, 255, 0.55)";
    for (const d of CAM_RAIN) {
      const y = (d.y + t * d.v) % (H + 4);
      const x = Math.round(d.x - y / 3) % (W + 20);
      ctx.fillRect(x, y, 1, 2);
    }
    ctx.fillStyle = "rgba(0, 0, 0, 0.55)";
    ctx.fillRect(2, 2, textWidth("LIVE") + 4, 11);
    drawText(ctx, "LIVE", 4, 4, "#f4dcea");
    if (t % 10 < 6) drawRows(ctx, [".r.", "rrr", ".r."], { r: "#ff3b3b" }, W - 8, 5);
    ctx.fillStyle = "rgba(0, 0, 0, 0.55)";
    ctx.fillRect(2, H - 13, textWidth("23:47") + 4, 11);
    drawText(ctx, "23:47", 4, H - 11, "#f4dcea");
  };

const BAR_COLORS = ["#e9dcff", "#fde68a", "#22d3ee", "#4ade80", "#ff5fb8", "#c2185b", "#9d4edd"];

const bars: Draw = (ctx, t) => {
  ctx.fillStyle = "#0a0510";
  ctx.fillRect(0, 0, W, H);
  const edge = (i: number) => Math.round((i * W) / BAR_COLORS.length);
  BAR_COLORS.forEach((c, i) => {
    ctx.fillStyle = c;
    ctx.fillRect(edge(i), 0, edge(i + 1) - edge(i), 38);
    // the reversed strip under the bars, darker
    ctx.fillStyle = BAR_COLORS[BAR_COLORS.length - 1 - i];
    ctx.globalAlpha = 0.45;
    ctx.fillRect(edge(i), 38, edge(i + 1) - edge(i), 4);
    ctx.globalAlpha = 1;
  });
  // a faint roll bar drifting down
  ctx.fillStyle = "rgba(255, 255, 255, 0.12)";
  ctx.fillRect(0, (t * 2) % (H + 6) - 3, W, 3);
  shadowText(ctx, "NO SIGNAL", centerX("NO SIGNAL"), 47, "#f4dcea", "#2c1a40");
};

function drawNoise(ctx: CanvasRenderingContext2D) {
  const img = ctx.createImageData(W, H);
  for (let i = 0; i < img.data.length; i += 4) {
    const v = Math.random() * 255;
    img.data[i] = v;
    img.data[i + 1] = v * 0.85;
    img.data[i + 2] = v;
    img.data[i + 3] = 255;
  }
  ctx.putImageData(img, 0, 0);
}

// ---- perspective ------------------------------------------------------------------------------------------------

/** Projective map of the unit square onto `quad` (corners clockwise from top-left), as in `quadMatrix`. */
function unitToQuad([[x0, y0], [x1, y1], [x2, y2], [x3, y3]]: readonly [Pt, Pt, Pt, Pt]) {
  const dx1 = x1 - x2, dx2 = x3 - x2, dx3 = x0 - x1 + x2 - x3;
  const dy1 = y1 - y2, dy2 = y3 - y2, dy3 = y0 - y1 + y2 - y3;
  let g = 0, k = 0;
  if (Math.abs(dx3) > 1e-9 || Math.abs(dy3) > 1e-9) {
    const den = dx1 * dy2 - dx2 * dy1;
    g = (dx3 * dy2 - dx2 * dy3) / den;
    k = (dx1 * dy3 - dx3 * dy1) / den;
  }
  const a = x1 - x0 + g * x1, b = x3 - x0 + k * x3;
  const d = y1 - y0 + g * y1, e = y3 - y0 + k * y3;
  return (u: number, v: number): Pt => {
    const w = g * u + k * v + 1;
    return [(a * u + b * v + x0) / w, (d * u + e * v + y0) / w];
  };
}

// ---- component --------------------------------------------------------------------------------------------------

/**
 * The bar's wall TV: cycles through a few channels, with static in between. Click to switch.
 * Fills its positioned parent; `quad` is the screen's four corners (clockwise from top-left) in percent of that
 * parent, and the picture is warped onto them in perspective.
 */
export const Tv = memo(function Tv({ quad }: { quad: readonly [Pt, Pt, Pt, Pt] }) {
  const reduced = useReducedMotion();
  const box = useRef<HTMLDivElement>(null);
  const canvas = useRef<HTMLCanvasElement>(null);
  const [size, setSize] = useState<[number, number] | null>(null);
  /** Switches the channel; set by the loop effect. */
  const switchChannel = useRef<() => void>(() => {});
  /** Current channel, kept across effect restarts. */
  const channel = useRef(0);

  useEffect(() => {
    const el = box.current!;
    // a hidden wall measures 0x0; keep the last size for when it comes back
    const ro = new ResizeObserver(() => el.clientWidth && setSize([el.clientWidth, el.clientHeight]));
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  useEffect(() => {
    const el = box.current!;
    const ctx = canvas.current!.getContext("2d")!;
    ctx.imageSmoothingEnabled = false;

    let clock = 0; // running time in ms; it only advances while the TV is on screen and the tab is visible
    let chStart = 0;
    let noiseStart = -1;
    let drawn = -1; // last channel tick drawn, -1 forces a redraw
    let lastNoise = -Infinity;
    const channels: Draw[] = [ad, weather, commits, makeCitycam(() => (drawn = -1)), bars];

    const render = () => {
      if (noiseStart >= 0) {
        if (clock - lastNoise >= 40) {
          drawNoise(ctx);
          lastNoise = clock;
        }
        return;
      }
      const tick = reduced ? STILL : Math.floor(((clock - chStart) * FPS) / 1000);
      if (tick === drawn) return;
      channels[channel.current](ctx, tick);
      drawn = tick;
    };
    const advance = () => {
      channel.current = (channel.current + 1) % channels.length;
      chStart = clock;
      noiseStart = -1;
      drawn = -1;
    };
    switchChannel.current = () => {
      if (reduced) advance();
      else if (noiseStart < 0) noiseStart = clock;
      render();
    };

    let raf = 0;
    let last = 0;
    const frame = (now: number) => {
      // pauses reset `last`, so the cap only guards against a long stall, not slow (throttled) frames
      clock += Math.min(now - last, 1000);
      last = now;
      if (noiseStart >= 0 && clock - noiseStart >= NOISE_MS) advance();
      else if (noiseStart < 0 && clock - chStart >= CHANNEL_MS) switchChannel.current();
      render();
      raf = requestAnimationFrame(frame);
    };

    // run only while on screen and while the tab is visible
    let onScreen = false;
    const update = () => {
      const on = onScreen && document.visibilityState === "visible";
      if (on && !raf) {
        last = performance.now();
        raf = requestAnimationFrame(frame);
      } else if (!on && raf) {
        cancelAnimationFrame(raf);
        raf = 0;
      }
    };
    const io = new IntersectionObserver(([entry]) => {
      onScreen = entry.isIntersecting;
      update();
    });
    io.observe(el);
    document.addEventListener("visibilitychange", update);
    render();
    return () => {
      io.disconnect();
      document.removeEventListener("visibilitychange", update);
      cancelAnimationFrame(raf);
    };
  }, [reduced]);

  let transform: string | undefined;
  if (size) {
    const toPx = unitToQuad(quad.map(([x, y]) => [(x / 100) * size[0], (y / 100) * size[1]] as const) as unknown as [Pt, Pt, Pt, Pt]);
    // the canvas covers the screen plus the overscan, so extrapolate the quad outwards by OS canvas pixels
    const u = OS / (W - 2 * OS);
    const v = OS / (H - 2 * OS);
    transform = quadMatrix(W, H, [toPx(-u, -v), toPx(1 + u, -v), toPx(1 + u, 1 + v), toPx(-u, 1 + v)]);
  }

  return (
    <div ref={box} className="pointer-events-none absolute inset-0">
      <button
        type="button"
        onClick={() => switchChannel.current()}
        aria-label="Switch the TV channel"
        className="pointer-events-auto absolute top-0 left-0 cursor-pointer overflow-hidden"
        style={{ width: W, height: H, transform, transformOrigin: "0 0", visibility: size ? undefined : "hidden" }}
      >
        <canvas ref={canvas} width={W} height={H} className="pixelated absolute inset-0 h-full w-full" />
        <span className="pointer-events-none absolute inset-0 bg-[radial-gradient(circle,transparent_60%,rgba(0,0,0,0.45))]" />
        {/* a faint diagonal glare on the glass */}
        <span className="pointer-events-none absolute inset-0 bg-[linear-gradient(115deg,transparent_30%,rgba(255,255,255,0.06)_38%,transparent_46%,transparent_60%,rgba(255,255,255,0.035)_64%,transparent_70%)]" />
      </button>
    </div>
  );
});
