import { useId, type CSSProperties } from "react";
import { FADERS, useMixer, type Fader } from "./audio/useMixer";

const LABEL: Record<Fader, string> = { master: "master", music: "music", rain: "rain", neon: "neon", room: "room" };

/**
 * The bar's jukebox: play/pause, next tune and a fader per channel. Carries `data-sound-toggle`, so clicking it never
 * counts as the "first click" that starts a remembered "on" (that would fight the play button).
 */
export function Jukebox({ className = "" }: { className?: string }) {
  const mix = useMixer();
  const id = useId();
  return (
    <div data-sound-toggle className={`font-pixel text-xs text-text ${className}`} role="group" aria-label="Jukebox">
      <div className="mb-3 flex items-baseline justify-between gap-2">
        <span className="neon-text-lilac">jukebox</span>
        <span className="text-dim" aria-live="polite">
          {mix.on ? <span className="text-pink">♪ tune {String(mix.tune).padStart(2, "0")}</span> : "silent"}
        </span>
      </div>
      <div className="mb-3 grid grid-cols-2 gap-2">
        <button
          type="button"
          onClick={mix.toggle}
          aria-pressed={mix.on}
          className="pixel-bevel cursor-pointer bg-cell px-2 py-2 text-left hover:bg-edge hover:text-hot"
        >
          {mix.on ? "❚❚ pause" : "▶ play"}
        </button>
        <button
          type="button"
          onClick={mix.next}
          aria-label="Next tune"
          className="pixel-bevel cursor-pointer bg-cell px-2 py-2 text-left hover:bg-edge hover:text-hot"
        >
          ▸▸ next
        </button>
      </div>
      <div className="grid gap-2">
        {FADERS.map((f) => {
          const pct = Math.round(mix.volumes[f] * 100);
          return (
            <div key={f} className="grid grid-cols-[4.5rem_1fr_2.2rem] items-center gap-2">
              <label htmlFor={`${id}-${f}`} className={f === "master" ? "text-lilac-2" : "text-dim"}>
                {LABEL[f]}
              </label>
              <input
                id={`${id}-${f}`}
                type="range"
                min={0}
                max={100}
                step={1}
                value={pct}
                aria-valuetext={`${pct}%`}
                onChange={(e) => mix.setVolume(f, Number(e.currentTarget.value) / 100)}
                className="pixel-range"
                style={{ "--fill": `${pct}%` } as CSSProperties}
              />
              <span className="text-right text-dim tabular-nums" aria-hidden>
                {pct}
              </span>
            </div>
          );
        })}
      </div>
    </div>
  );
}
