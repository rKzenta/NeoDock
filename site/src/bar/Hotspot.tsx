import type { CSSProperties, ReactNode } from "react";

export type Rect = { x: number; y: number; w: number; h: number };

/**
 * A clickable region of a scene, point-and-click style: a real button over the art (rect in percent of its parent).
 * On hover or keyboard focus it shows pixel corner brackets and a small tag with its name. `live` false takes it out
 * of the tab order and lets clicks through (while the HUD is fading or the camera is moving).
 */
export function Hotspot({
  rect,
  label,
  tag,
  tagAt = "top",
  onClick,
  live = true,
  pressed,
  children,
  className = "",
  style,
  ...data
}: {
  rect: Rect;
  /** Accessible name, also the tag text unless `tag` is given. */
  label: string;
  tag?: ReactNode;
  /** Where the tag shows: above the region, under it, or just inside its top (for things near other hotspots). */
  tagAt?: "top" | "bottom" | "inside";
  onClick: () => void;
  live?: boolean;
  pressed?: boolean;
  children?: ReactNode;
  className?: string;
  style?: CSSProperties;
  [data: `data-${string}`]: string | undefined;
}) {
  return (
    <button
      type="button"
      aria-label={label}
      aria-pressed={pressed}
      onClick={onClick}
      tabIndex={live ? 0 : -1}
      className={`group absolute cursor-pointer outline-none hover:z-30 focus-visible:z-30 ${live ? "" : "pointer-events-none"} ${className}`}
      style={{ left: `${rect.x}%`, top: `${rect.y}%`, width: `${rect.w}%`, height: `${rect.h}%`, ...style }}
      {...data}
    >
      {children}
      <span className="pointer-events-none absolute inset-0 opacity-0 transition-opacity duration-150 group-hover:opacity-100 group-focus-visible:opacity-100" aria-hidden>
        {["top-0 left-0 border-t-2 border-l-2", "top-0 right-0 border-t-2 border-r-2", "bottom-0 left-0 border-b-2 border-l-2", "bottom-0 right-0 border-r-2 border-b-2"].map(
          (c) => (
            <span key={c} className={`absolute size-2 border-hot ${c} drop-shadow-[0_0_3px_#ff5fb8]`} />
          ),
        )}
        <span
          className={`absolute left-1/2 -translate-x-1/2 whitespace-nowrap ${
            tagAt === "top" ? "-top-1.5 -translate-y-full" : tagAt === "bottom" ? "-bottom-1.5 translate-y-full" : "top-3"
          }`}
        >
          {tag ?? <span className="pixel-bevel block bg-cell px-2 py-1 font-pixel text-[10px] text-hot">▸ {label}</span>}
        </span>
      </span>
    </button>
  );
}
