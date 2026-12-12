import { useEffect, useId, useRef } from "react";
import { useMixer } from "./audio/useMixer";
import { Jukebox } from "./Jukebox";

/** A small fixed ♪ in the top-right corner that opens the jukebox from anywhere on the page. */
export function SoundButton() {
  const { on, jukeboxOpen: open, setJukeboxOpen: setOpen } = useMixer();
  const root = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const panelId = useId();

  useEffect(() => {
    if (!open) return;
    const outside = (e: PointerEvent) => {
      // a scene object that opens the jukebox (data-sound-toggle) must not close it again on the same click
      const t = e.target as Element | null;
      if (!root.current?.contains(t) && !t?.closest?.("[data-sound-toggle]")) setOpen(false);
    };
    const esc = (e: KeyboardEvent) => {
      if (e.key !== "Escape") return;
      setOpen(false);
      button.current?.focus();
    };
    window.addEventListener("pointerdown", outside);
    window.addEventListener("keydown", esc);
    return () => {
      window.removeEventListener("pointerdown", outside);
      window.removeEventListener("keydown", esc);
    };
  }, [open, setOpen]);

  return (
    <div ref={root} data-sound-toggle className="fixed top-3 right-3 z-[60]">
      <button
        ref={button}
        type="button"
        onClick={() => setOpen(!open)}
        aria-expanded={open}
        aria-controls={panelId}
        aria-label={`Sound and music (${on ? "playing" : "off"})`}
        title="Jukebox"
        className={`pixel-bevel grid size-11 cursor-pointer place-items-center bg-cell font-pixel text-base hover:bg-edge ${
          on ? "text-pink neon-text" : "text-dim hover:text-hot"
        }`}
      >
        ♪
      </button>
      {open && (
        <div id={panelId} className="pixel-bevel absolute top-full right-0 mt-3 w-72 max-w-[calc(100vw-1.5rem)] bg-panel p-3">
          <Jukebox />
        </div>
      )}
    </div>
  );
}
