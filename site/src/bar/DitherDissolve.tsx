import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from "react";
import { useReducedMotion } from "./useScrollProgress";

// 4x4 Bayer matrix: the order in which cells of every 4x4 block turn on, like PC-98 scene dissolves.
const BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
const masks = new Map<number, string>();

/** An SVG data URL with the cells of a 4x4 block whose Bayer rank is below `level` (0..16) filled. */
function mask(level: number) {
  if (!masks.has(level)) {
    const cells = BAYER.map((v, i) => (v < level ? `<rect x="${i % 4}" y="${Math.floor(i / 4)}" width="1" height="1"/>` : "")).join("");
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 4 4" shape-rendering="crispEdges">${cells}</svg>`;
    masks.set(level, `url("data:image/svg+xml,${encodeURIComponent(svg)}")`);
  }
  return masks.get(level)!;
}

/** Style that shows an element through a dither pattern: progress 0 hides it, 1 shows it whole. */
export function ditherStyle(progress: number, cell = 6): CSSProperties {
  const level = Math.round(Math.min(1, Math.max(0, progress)) * 16);
  if (level >= 16) return {};
  if (level <= 0) return { visibility: "hidden" };
  const m = mask(level);
  const size = `${cell * 4}px ${cell * 4}px`;
  return { maskImage: m, WebkitMaskImage: m, maskSize: size, WebkitMaskSize: size, maskRepeat: "repeat", WebkitMaskRepeat: "repeat" };
}

/** Dithers its children in the first time they scroll into view. */
export function DitherIn({ children, className = "", duration = 700, cell = 6 }: { children: ReactNode; className?: string; duration?: number; cell?: number }) {
  const ref = useRef<HTMLDivElement>(null);
  const reduced = useReducedMotion();
  const [p, setP] = useState(reduced ? 1 : 0);
  useEffect(() => {
    if (reduced) return setP(1);
    const el = ref.current;
    if (!el) return;
    let timer = 0;
    const io = new IntersectionObserver(([e]) => {
      if (!e.isIntersecting) return;
      io.disconnect();
      const start = performance.now();
      const tick = () => {
        const v = Math.min(1, (performance.now() - start) / duration);
        setP(v);
        if (v < 1) timer = window.setTimeout(tick, duration / 16);
      };
      tick();
    }, { threshold: 0.25 });
    io.observe(el);
    return () => {
      io.disconnect();
      clearTimeout(timer);
    };
  }, [reduced, duration]);
  return (
    <div ref={ref} className={className} style={ditherStyle(p, cell)}>
      {children}
    </div>
  );
}
