import type { SVGProps } from "react";

export type Palette = Record<string, string>;

type Props = {
  /** Rows of equal length; "." is transparent, any other char is looked up in the palette. */
  rows: readonly string[];
  palette: Palette;
  /** Size of one pixel in CSS px. */
  px?: number;
  title?: string;
} & Omit<SVGProps<SVGSVGElement>, "viewBox">;

/** Renders a char-grid sprite as crisp SVG rects (same format as SPRITES in the README generator). */
export function PixelSprite({ rows, palette, px = 4, title, ...svg }: Props) {
  const w = rows[0]?.length ?? 0;
  const h = rows.length;
  return (
    <svg
      viewBox={`0 0 ${w} ${h}`}
      width={w * px}
      height={h * px}
      shapeRendering="crispEdges"
      role={title ? "img" : undefined}
      aria-hidden={title ? undefined : true}
      {...svg}
    >
      {title && <title>{title}</title>}
      {rows.flatMap((row, y) =>
        [...row].map((c, x) =>
          c === "." || !palette[c] ? null : <rect key={`${x}-${y}`} x={x} y={y} width={1.02} height={1.02} fill={palette[c]} />,
        ),
      )}
    </svg>
  );
}
