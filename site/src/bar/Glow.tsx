import { memo, type CSSProperties } from "react";

export type GlowSpot = {
  /** Center and size in percent of the parent. */
  x: number;
  y: number;
  w: number;
  h: number;
  color: string;
  /** flicker: a neon tube that stutters; pulse: a slow breathe; blink: on/off sign; steady: no animation. */
  mode?: "flicker" | "pulse" | "blink" | "steady";
  /** Animation offset in seconds, so spots don't move in sync. */
  delay?: number;
  strength?: number;
};

/**
 * Colored light spots blended over generated art, so signs and lamps in a still picture come alive. `still` stops the
 * animations, e.g. while the camera moves and every animated spot would be its own huge GPU layer.
 */
export const Glow = memo(function Glow({ spots, className = "", still = false }: { spots: GlowSpot[]; className?: string; still?: boolean }) {
  return (
    <div className={`pointer-events-none absolute inset-0 ${className}`} aria-hidden>
      {spots.map((s, i) => {
        const style: CSSProperties = {
          left: `${s.x - s.w / 2}%`,
          top: `${s.y - s.h / 2}%`,
          width: `${s.w}%`,
          height: `${s.h}%`,
          background: `radial-gradient(closest-side, ${s.color}, transparent)`,
          opacity: s.strength ?? 0.55,
          ["--glow-on" as string]: s.strength ?? 0.55,
          animationDelay: s.delay ? `${-s.delay}s` : undefined,
        };
        return <span key={i} className={`absolute mix-blend-screen glow-${still ? "steady" : (s.mode ?? "pulse")}`} style={style} />;
      })}
    </div>
  );
});
