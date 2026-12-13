import { memo, useEffect, useRef } from "react";
import { useReducedMotion } from "./useScrollProgress";

type Props = {
  /** CSS px per rain pixel; the canvas is drawn at this low resolution and scaled up crisply. */
  pixel?: number;
  /** Drops per 1000 rain pixels of area. */
  density?: number;
  /** Where drops splash, as a fraction of the height (0..1); omit for no splashes. */
  floor?: number;
  color?: string;
  /** Horizontal drift per frame in rain pixels (wind). */
  wind?: number;
  className?: string;
};

const STEP_MS = 1000 / 30;

type Drop = { x: number; y: number; len: number; speed: number; a: number };
type Splash = { x: number; y: number; life: number };

/**
 * Pixel-art rain on a low-res canvas over a positioned parent: 1 px streaks and small floor splashes,
 * upscaled with image-rendering: pixelated. Pauses off screen and when the tab is hidden; one still frame
 * under reduced motion.
 */
export const PixelRain = memo(function PixelRain({ pixel = 3, density = 2.2, floor, color = "#d9c7ff", wind = 0.35, className = "" }: Props) {
  const ref = useRef<HTMLCanvasElement>(null);
  const reduced = useReducedMotion();

  useEffect(() => {
    const canvas = ref.current;
    if (!canvas) return;
    const ctx = canvas.getContext("2d")!;
    let w = 0;
    let h = 0;
    let drops: Drop[] = [];
    const splashes: Splash[] = [];
    let frame = 0;
    let visible = true;
    let last = 0;

    const spawn = (anywhere: boolean): Drop => ({
      x: Math.random() * (w + 20) - 10,
      y: anywhere ? Math.random() * h : -Math.random() * 20,
      len: 2 + Math.floor(Math.random() * 4),
      speed: 2.2 + Math.random() * 2.2,
      a: 0.25 + Math.random() * 0.5,
    });

    const resize = () => {
      const r = canvas.getBoundingClientRect();
      w = Math.max(1, Math.round(r.width / pixel));
      h = Math.max(1, Math.round(r.height / pixel));
      canvas.width = w;
      canvas.height = h;
      drops = Array.from({ length: Math.round((w * h * density) / 1000) }, () => spawn(true));
    };

    const draw = () => {
      ctx.clearRect(0, 0, w, h);
      ctx.fillStyle = color;
      for (const d of drops) {
        ctx.globalAlpha = d.a;
        for (let i = 0; i < d.len; i++) ctx.fillRect(Math.round(d.x - wind * i), Math.round(d.y - i), 1, 1);
      }
      for (const s of splashes) {
        ctx.globalAlpha = s.life / 8;
        ctx.fillRect(s.x - 1, s.y - 1, 1, 1);
        ctx.fillRect(s.x + 1, s.y - 1, 1, 1);
        if (s.life > 4) ctx.fillRect(s.x, s.y - 2, 1, 1);
      }
      ctx.globalAlpha = 1;
    };

    const step = (now: number) => {
      frame = visible && !document.hidden ? requestAnimationFrame(step) : 0;
      if (now - last < STEP_MS - 2) return;
      last = now;
      const floorY = floor === undefined ? h + 10 : Math.round(h * floor);
      for (let i = 0; i < drops.length; i++) {
        const d = drops[i];
        // speeds are per 1/60 s
        d.y += d.speed * 2;
        d.x += wind * d.speed * 0.6;
        if (d.y > floorY && floor !== undefined && Math.random() < 0.6) {
          splashes.push({ x: Math.round(d.x), y: floorY + Math.floor(Math.random() * Math.max(1, h - floorY)), life: 8 });
          drops[i] = spawn(false);
        } else if (d.y - d.len > h) drops[i] = spawn(false);
      }
      for (let i = splashes.length - 1; i >= 0; i--) if ((splashes[i].life -= 2) <= 0) splashes.splice(i, 1);
      draw();
    };

    resize();
    draw();
    const ro = new ResizeObserver(() => {
      resize();
      draw();
    });
    ro.observe(canvas);
    const io = new IntersectionObserver(([e]) => {
      visible = e.isIntersecting;
      if (visible && !frame && !reduced) frame = requestAnimationFrame(step);
    });
    io.observe(canvas);
    const onVis = () => {
      if (!document.hidden && visible && !frame && !reduced) frame = requestAnimationFrame(step);
    };
    document.addEventListener("visibilitychange", onVis);
    if (!reduced) frame = requestAnimationFrame(step);
    return () => {
      cancelAnimationFrame(frame);
      ro.disconnect();
      io.disconnect();
      document.removeEventListener("visibilitychange", onVis);
    };
  }, [pixel, density, floor, color, wind, reduced]);

  return <canvas ref={ref} aria-hidden className={`pixelated pointer-events-none absolute inset-0 h-full w-full ${className}`} />;
});
