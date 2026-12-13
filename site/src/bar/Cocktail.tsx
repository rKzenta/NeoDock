import type { ImgHTMLAttributes } from "react";

/*
 * Procedural pixel cocktails, v2: a glass template (20x24 char grid) filled with the drink's liquid as a
 * dithered gradient, a dark outline traced automatically around everything, and an optional garnish.
 * A new project only needs a CocktailSpec, no drawing.
 *   g glass edge   G base shade   L liquid   h shine   b bubble   e empty glass   i ice   w white   f foam
 */
export type Glass = "martini" | "coupe" | "rocks" | "highball" | "flute" | "shot" | "mug" | "tiki" | "snifter";
export type Garnish = "cherry" | "lime" | "orange" | "straw" | "umbrella" | "none";

export type CocktailSpec = {
  glass: Glass;
  /** Liquid colors from top to bottom: two, or three for a layered drink. */
  liquid: [string, string] | [string, string, string];
  garnish?: Garnish;
};

export const SPRITE_W = 20;
export const SPRITE_H = 24;

const E = "....................";
const STEM = ".........gg.........";

const GLASSES: Record<Glass, { rows: string[]; rim: { x: number; y: number } }> = {
  martini: {
    rim: { x: 14, y: 3 },
    rows: [
      E, E, E, ".gggggggggggggggggg.", ".gLLLLLLLLLLLLLLLLg.", "..gLhLLLLLLLLLLLLg..", "...gLLLLLLLLLLLLg...",
      "....gLLLLLLLLLLg....", ".....gLLLLLLLLg.....", "......gLLLLLLg......", ".......gLLLLg.......",
      "........gLLg........", STEM, STEM, STEM, STEM, STEM, STEM, STEM, STEM, ".......gggggg.......",
      "......GGGGGGGG......", E, E,
    ],
  },
  coupe: {
    rim: { x: 13, y: 5 },
    rows: [
      E, E, E, E, E, "..gggggggggggggggg..", "..gLLLLLLLLLLLLLLg..", "..gLhLLLLLLLLLLLLg..",
      "...gLLLLLLLLLLLLg...", "....gLLLLLLLLLLg....", ".....gggLLLLggg.....", "........gggg........",
      STEM, STEM, STEM, STEM, STEM, STEM, STEM, ".......gggggg.......", "......GGGGGGGG......", E, E, E,
    ],
  },
  rocks: {
    rim: { x: 12, y: 6 },
    rows: [
      E, E, E, E, E, E, "...gggggggggggggg...", "...geeeeeeeeeeeeg...", "...gLLLLLLLLLLLLg...",
      "...gLiiiiLLLLLLLg...", "...gLiwiiLLiiiLLg...", "...gLiiiiLLiwiLLg...", "...gLLLLLLLiiiLLg...",
      "...gLLLLLLLLLLLLg...", "...gLhLLLLLLLbLLg...", "...gLhLLLLLLLLLLg...", "...gLLLLLbLLLLLLg...",
      "...gggggggggggggg...", "...GGGGGGGGGGGGGG...", E, E, E, E, E,
    ],
  },
  highball: {
    rim: { x: 12, y: 2 },
    rows: [
      E, E, ".....gggggggggg.....", ".....geeeeeeeeg.....", ".....geeeeeeeeg.....", ".....gLLLLLLLLg.....",
      ".....gLhLLLLLLg.....", ".....gLhLLLbLLg.....", ".....gLhLLLLLLg.....", ".....gLLLLLLLLg.....",
      ".....gLLLLLLbLg.....", ".....gLLLLLLLLg.....", ".....gLLbLLLLLg.....", ".....gLLLLLLLLg.....",
      ".....gLLLLLLLLg.....", ".....gLLLLLbLLg.....", ".....gLLLLLLLLg.....", ".....gLLLLLLLLg.....",
      ".....gLLbLLLLLg.....", ".....gLLLLLLLLg.....", ".....gggggggggg.....", ".....GGGGGGGGGG.....", E, E,
    ],
  },
  flute: {
    rim: { x: 11, y: 2 },
    rows: [
      E, E, ".......gggggg.......", ".......geeeeg.......", ".......gLLLLg.......", ".......gLhLLg.......",
      ".......gLhbLg.......", ".......gLLLLg.......", ".......gLLbLg.......", ".......gLLLLg.......",
      ".......gLbLLg.......", "........gLLg........", STEM, STEM, STEM, STEM, STEM, STEM, STEM, STEM,
      ".......gggggg.......", "......GGGGGGGG......", E, E,
    ],
  },
  shot: {
    rim: { x: 11, y: 10 },
    rows: [
      E, E, E, E, E, E, E, E, E, E, "......gggggggg......", "......geeeeeeg......", "......gLLLLLLg......",
      "......gLhLLLLg......", "......gLhLLbLg......", "......gLLLLLLg......", "......gLLLLLLg......",
      "......gggggggg......", "......GGGGGGGG......", E, E, E, E, E,
    ],
  },
  mug: {
    rim: { x: 12, y: 3 },
    rows: [
      E, E, E, ".....fff..fff.......", "....ffffffffff......", "....gffffffffg......", "....gLLLLLLLLggg....",
      "....gLhLLLLLLg..g...", "....gLhLLbLLLg..g...", "....gLhLLLLLLg..g...", "....gLLLLLLbLg..g...",
      "....gLLbLLLLLg..g...", "....gLLLLLLLLggg....", "....gLLLLLLLLg......", "....gLLLLbLLLg......",
      "....gLLLLLLLLg......", "....gggggggggg......", "....GGGGGGGGGG......", E, E, E, E, E, E,
    ],
  },
  tiki: {
    rim: { x: 13, y: 7 },
    rows: [
      E, E, E, E, E, E, E, "...gggggggggggggg...", "..gLLLLLLLLLLLLLLg..", ".gLhLLLLLLLLLLLLLLg.",
      ".gLhLLLLLLbLLLLLLLg.", ".gLLLLLLLLLLLLLLLLg.", ".gLLLLbLLLLLLLLLLLg.", "..gLLLLLLLLLLLbLLg..",
      "...gLLLLLLLLLLLLg...", "....gggggggggggg....", "........gggg........", "......GGGGGGGG......",
      E, E, E, E, E, E,
    ],
  },
  snifter: {
    rim: { x: 11, y: 6 },
    rows: [
      E, E, E, E, E, E, "......gggggggg......", ".....geeeeeeeeg.....", "....geeeeeeeeeeg....",
      "...gLLLLLLLLLLLLg...", "..gLhLLLLLLLLLLLLg..", "..gLhLLLLLbLLLLLLg..", "..gLLLLLLLLLLLLLLg..",
      "...gLLLLLLLLLLLLg...", "....gLLLLLLLLLLg....", "......gggggggg......", STEM, STEM,
      ".......gggggg.......", "......GGGGGGGG......", E, E, E, E,
    ],
  },
};

// Garnish sprites; their bottom row sits on the rim.
const GARNISHES: Record<Exclude<Garnish, "none">, { rows: string[]; pal: Record<string, string> }> = {
  cherry: { rows: ["....s", "...s.", "..s..", "cc...", "cCc..", "cc..."], pal: { s: "#4ade80", c: "#c2185b", C: "#ff8fc7" } },
  lime: { rows: [".kkk.", "kKKKk", "kKkKk", "kKKKk", ".kkk."], pal: { k: "#22a35a", K: "#bbf7d0" } },
  orange: { rows: [".ooo.", "oOOOo", "oOoOo", "oOOOo", ".ooo."], pal: { o: "#f97316", O: "#ffe0b3" } },
  straw: { rows: [".....p", "....p.", "...p..", "..p...", ".p....", "p....."], pal: { p: "#ff5fb8" } },
  umbrella: { rows: [".uUuUu.", "uUuUuUu", "...s...", "...s...", "...s..."], pal: { u: "#ff5fb8", U: "#d8b4fe", s: "#e9dcff" } },
};

const BASE: Record<string, string> = {
  g: "#c9bdf0",
  G: "#7a6aa8",
  e: "#241634",
  i: "#bfe9ff",
  w: "#ffffff",
  f: "#f4ecff",
};
const OUTLINE = "#140a22";
const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5].map((v) => (v + 0.5) / 16);

const hex = (h: string) => [1, 3, 5].map((i) => parseInt(h.slice(i, i + 2), 16));
function mix(a: string, b: string, t: number) {
  const [x, y] = [hex(a), hex(b)];
  return `#${x.map((v, i) => Math.round(v + (y[i] - v) * t).toString(16).padStart(2, "0")).join("")}`;
}

type Props = {
  spec: CocktailSpec;
  /** Size of one sprite pixel in CSS px; the sprite is SPRITE_W x SPRITE_H pixels. */
  px?: number;
  /** Fill level 0..1, for the Drink button. */
  level?: number;
  glow?: boolean;
  title?: string;
} & Omit<ImgHTMLAttributes<HTMLImageElement>, "src" | "title">;

/** The liquid's three gradient stops, top to bottom; a two-color drink gets its midpoint in between. */
const liquidStops = (spec: CocktailSpec) =>
  spec.liquid.length === 3 ? spec.liquid : [spec.liquid[0], mix(spec.liquid[0], spec.liquid[1], 0.5), spec.liquid[1]];

/**
 * The cocktail as a SPRITE_H x SPRITE_W grid of colors (null = transparent), outline included, at fill `level` 0..1.
 * `Cocktail` shows it as an image; the bar TV draws it into a canvas. Grids are cached: don't write into them.
 */
export function cocktailGrid(spec: CocktailSpec, level = 1): (string | null)[][] {
  const key = cacheKey(spec, level);
  let grid = grids.get(key);
  if (!grid) grids.set(key, (grid = buildGrid(spec, level)));
  return grid;
}

function buildGrid(spec: CocktailSpec, level: number): (string | null)[][] {
  const { rows, rim } = GLASSES[spec.glass];
  const stops = liquidStops(spec);

  // Rows that hold liquid; the drink drains from the top as level goes down.
  const wet = rows.map((r, y) => (/[Lhbi]/.test(r) ? y : -1)).filter((y) => y >= 0);
  const top = wet[0] ?? 0;
  const bottom = wet[wet.length - 1] ?? 0;
  const firstWet = wet.length ? (wet[Math.round((1 - level) * wet.length)] ?? Infinity) : Infinity;

  // Dithered three-stop gradient from the top of the liquid to the bottom.
  const liquidAt = (x: number, y: number) => {
    const t = bottom > top ? ((y - top) / (bottom - top)) * 2 : 0;
    const i = Math.min(1, Math.floor(t));
    const pick = t - i > BAYER[(y % 4) * 4 + (x % 4)] ? i + 1 : i;
    return stops[Math.min(2, pick)];
  };

  const grid: (string | null)[][] = rows.map((row, y) =>
    [...row].map((c, x) => {
      if (c === ".") return null;
      if ("Lhbi".includes(c) && y < firstWet) return BASE.e;
      if (c === "L") return liquidAt(x, y);
      if (c === "h") return mix(liquidAt(x, y), "#ffffff", 0.55);
      if (c === "b") return mix(liquidAt(x, y), "#ffffff", 0.35);
      return BASE[c] ?? c;
    }),
  );

  const garnish = spec.garnish && spec.garnish !== "none" && level > 0.5 ? GARNISHES[spec.garnish] : null;
  if (garnish) {
    const h = garnish.rows.length;
    garnish.rows.forEach((row, gy) =>
      [...row].forEach((c, gx) => {
        const x = rim.x + gx;
        const y = rim.y - h + 1 + gy;
        if (c !== "." && y >= 0 && x < SPRITE_W) grid[y][x] = garnish.pal[c];
      }),
    );
  }

  // Trace the dark outline around everything that is drawn.
  const out: (string | null)[][] = [];
  for (let y = 0; y < SPRITE_H; y++) {
    out.push([]);
    for (let x = 0; x < SPRITE_W; x++) {
      const c = grid[y]?.[x];
      if (c) out[y].push(c);
      else if ([grid[y - 1]?.[x], grid[y + 1]?.[x], grid[y]?.[x - 1], grid[y]?.[x + 1]].some(Boolean)) out[y].push(OUTLINE);
      else out[y].push(null);
    }
  }
  return out;
}

const grids = new Map<string, (string | null)[][]>();
const urls = new Map<string, string>();
const cacheKey = (spec: CocktailSpec, level: number) => `${spec.glass} ${spec.liquid.join()} ${spec.garnish ?? ""} ${level}`;

/** The sprite as a SPRITE_W x SPRITE_H PNG data URL, drawn once per drink and fill level. */
function cocktailUrl(spec: CocktailSpec, level: number) {
  // a draining glass asks for a new level every frame; the sprite only has so many rows to lose
  const step = Math.round(level * 32) / 32;
  const key = cacheKey(spec, step);
  let url = urls.get(key);
  if (!url) {
    const canvas = document.createElement("canvas");
    canvas.width = SPRITE_W;
    canvas.height = SPRITE_H;
    const ctx = canvas.getContext("2d")!;
    cocktailGrid(spec, step).forEach((row, y) =>
      row.forEach((c, x) => {
        if (!c) return;
        ctx.fillStyle = c;
        ctx.fillRect(x, y, 1, 1);
      }),
    );
    urls.set(key, (url = canvas.toDataURL()));
  }
  return url;
}

export function Cocktail({ spec, px = 4, level = 1, glow = true, title, style, className = "", ...img }: Props) {
  const stops = liquidStops(spec);
  return (
    <img
      src={cocktailUrl(spec, level)}
      width={SPRITE_W * px}
      height={SPRITE_H * px}
      alt={title ?? ""}
      aria-hidden={title ? undefined : true}
      decoding="sync"
      draggable={false}
      className={`pixelated ${className}`}
      style={{ filter: glow ? `drop-shadow(0 0 ${px * 1.2}px ${stops[1]}88)` : undefined, ...style }}
      {...img}
    />
  );
}
