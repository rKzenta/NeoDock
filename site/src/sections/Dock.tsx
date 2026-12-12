import { useCallback, useEffect, useRef } from "react";
import { Cocktail, SPRITE_H, SPRITE_W, type CocktailSpec } from "../bar/Cocktail";
import { useReducedMotion } from "../bar/useScrollProgress";

const ITEMS: { name: string; spec: CocktailSpec }[] = [
  { name: "Terminal", spec: { glass: "rocks", liquid: ["#c084fc", "#9d4edd"] } },
  { name: "Browser", spec: { glass: "highball", liquid: ["#ff5fb8", "#c2185b"], garnish: "straw" } },
  { name: "Code", spec: { glass: "rocks", liquid: ["#fbbf24", "#fb923c"], garnish: "orange" } },
  { name: "Music", spec: { glass: "highball", liquid: ["#22d3ee", "#0e7490"], garnish: "lime" } },
  { name: "Files", spec: { glass: "rocks", liquid: ["#4ade80", "#15803d"] } },
  { name: "Games", spec: { glass: "martini", liquid: ["#c084fc", "#9d4edd"], garnish: "cherry" } },
  { name: "Notes", spec: { glass: "coupe", liquid: ["#ff5fb8", "#c2185b"] } },
];

const PX = 3; // sprite pixel size
const ICON_W = SPRITE_W * PX;
const ICON_H = SPRITE_H * PX;
const GAP = 18;
const SLOT = ICON_W + GAP;
const MAGNIFY = 1.8; // the demo config's Magnification
const TAU = 0.06; // easing time constant, the same as DockWindow.StepMagnification
const BOUNCE_S = 0.9;

/** Launch bounce offset in px at t seconds: two hops that decay, like the app's activation effect. */
function bounceOffset(t: number) {
  if (t < 0 || t >= BOUNCE_S) return 0;
  return -24 * Math.abs(Math.sin((Math.PI * t) / 0.34)) * (1 - t / BOUNCE_S) ** 1.4;
}

/**
 * A live NeoDock on the bar counter, animated the way the app does it (DockWindow.StepMagnification):
 * only the glass under the pointer grows, hit-tested against fixed unscaled slots, eased per frame with
 * k = 1 - exp(-dt / 0.06). The launch bounce is a separate channel, so it never fights the scale.
 * Styles are written to the elements directly; React does not re-render per frame.
 */
export function Dock() {
  const reduced = useReducedMotion();
  const listRef = useRef<HTMLUListElement>(null);
  const glassRefs = useRef<(HTMLButtonElement | null)[]>([]);
  const labelRefs = useRef<(HTMLSpanElement | null)[]>([]);
  const scale = useRef(ITEMS.map(() => 1));
  const bounceStart = useRef(ITEMS.map(() => -1));
  const cursor = useRef<number | null>(null); // slot index under the pointer
  const frame = useRef(0);
  const last = useRef(0);

  const step = useCallback(
    (now: number) => {
      const dt = last.current ? Math.min(0.05, (now - last.current) / 1000) : 1 / 60;
      last.current = now;
      const k = reduced ? 1 : 1 - Math.exp(-dt / TAU);
      let moving = false;
      ITEMS.forEach((_, i) => {
        const target = cursor.current === i ? MAGNIFY : 1;
        const diff = target - scale.current[i];
        scale.current[i] = Math.abs(diff) < 0.002 ? target : scale.current[i] + diff * k;
        if (scale.current[i] !== target) moving = true;

        const t = bounceStart.current[i] < 0 ? -1 : (now - bounceStart.current[i]) / 1000;
        if (t >= BOUNCE_S) bounceStart.current[i] = -1;
        else if (t >= 0) moving = true;
        const y = reduced ? 0 : bounceOffset(t);

        const s = scale.current[i];
        const glass = glassRefs.current[i];
        if (glass) {
          glass.style.transform = `translateY(${y.toFixed(2)}px) scale(${s.toFixed(4)})`;
          glass.style.zIndex = s > 1.001 ? "2" : "";
        }
        const label = labelRefs.current[i];
        if (label) {
          const shown = (s - 1) / (MAGNIFY - 1);
          label.style.opacity = shown.toFixed(3);
          label.style.transform = `translate(-50%, ${(-(ICON_H * (s - 1)) + y).toFixed(2)}px)`;
        }
      });
      frame.current = moving ? requestAnimationFrame(step) : 0;
      if (!moving) last.current = 0;
    },
    [reduced],
  );

  const kick = useCallback(() => {
    if (!frame.current) frame.current = requestAnimationFrame(step);
  }, [step]);

  useEffect(() => () => cancelAnimationFrame(frame.current), []);

  const pointAt = (clientX: number) => {
    const ul = listRef.current;
    if (!ul) return;
    const x = clientX - ul.getBoundingClientRect().left;
    const i = Math.floor(x / SLOT);
    const next = i >= 0 && i < ITEMS.length ? i : null;
    if (next !== cursor.current) {
      cursor.current = next;
      kick();
    }
  };

  const leave = () => {
    cursor.current = null;
    kick();
  };

  return (
    <div className="relative">
      <ul
        ref={listRef}
        className="relative z-10 mx-auto flex w-fit items-end"
        onPointerMove={(e) => pointAt(e.clientX)}
        onPointerLeave={leave}
        aria-label="A demo dock"
      >
        {ITEMS.map((it, i) => (
          <li key={it.name} className="relative flex justify-center pb-2" style={{ width: SLOT, height: ICON_H + 8 }}>
            <span
              ref={(el) => {
                labelRefs.current[i] = el;
              }}
              aria-hidden
              className="pointer-events-none absolute -top-9 left-1/2 rounded border border-pink/60 bg-bg/95 px-2 py-0.5 font-mono text-xs whitespace-nowrap text-text opacity-0"
              style={{ transform: "translate(-50%, 0)" }}
            >
              {it.name}
            </span>
            <button
              ref={(el) => {
                glassRefs.current[i] = el;
              }}
              type="button"
              aria-label={it.name}
              onFocus={() => {
                cursor.current = i;
                kick();
              }}
              onBlur={leave}
              onClick={() => {
                bounceStart.current[i] = performance.now();
                kick();
              }}
              className="relative cursor-pointer origin-bottom will-change-transform"
            >
              <Cocktail spec={it.spec} px={PX} />
            </button>
          </li>
        ))}
      </ul>
      {/* neon tray */}
      <div className="mx-auto -mt-1 h-2 w-[min(100%,620px)] rounded-sm bg-pink neon-glow" />
      <div className="mx-auto h-1 w-[min(96%,600px)] bg-[#3a1a55]" />
    </div>
  );
}
