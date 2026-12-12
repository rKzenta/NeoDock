import type { CSSProperties } from "react";
import { glyphRows } from "./pixelFont";

type Props = {
  text: string;
  /** Pixel size in CSS px. */
  px?: number;
  color?: string;
  flicker?: boolean;
  className?: string;
  style?: CSSProperties;
};

/** A word in the 5x7 pixel font with a neon glow, like the sign on the README banner. */
export function NeonSign({ text, px = 6, color = "var(--color-pink)", flicker = true, className = "", style }: Props) {
  const chars = [...text];
  const rects: { x: number; y: number }[] = [];
  chars.forEach((ch, i) => {
    const rows = glyphRows(ch);
    rows.forEach((row, y) => [...row].forEach((bit, x) => bit === "1" && rects.push({ x: i * 6 + x, y })));
  });
  const w = chars.length * 6 - 1;
  return (
    <svg
      viewBox={`0 0 ${w} 7`}
      width={w * px}
      height={7 * px}
      role="img"
      aria-label={text}
      className={`${flicker ? "animate-flicker" : ""} ${className}`}
      style={{ filter: `drop-shadow(0 0 ${px / 3}px ${color}) drop-shadow(0 0 ${px * 1.5}px ${color})`, ...style }}
      shapeRendering="crispEdges"
    >
      <g fill={color}>
        {rects.map(({ x, y }) => (
          <rect key={`${x}-${y}`} x={x} y={y} width={0.84} height={0.84} />
        ))}
      </g>
    </svg>
  );
}
