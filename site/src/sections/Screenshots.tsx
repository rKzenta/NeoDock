import { useRef, useState } from "react";
import { NeonSign } from "../bar/NeonSign";

// README screenshots per app theme, made by docs/images/capture.ps1 into docs/images/<theme>/.
const files = import.meta.glob<string>("@docs/*/*.png", { eager: true, import: "default" });

const THEMES = [
  { key: "neon", label: "neon" },
  { key: "dark", label: "dark" },
  { key: "light", label: "light" },
] as const;
type Theme = (typeof THEMES)[number]["key"];

const SHOTS = [
  { file: "dock", alt: "A NeoDock dock at the bottom of the screen with one icon magnified under the pointer", label: "the dock" },
  { file: "settings-dock", alt: "Dock settings with placement preview", label: "dock settings" },
  { file: "settings-items", alt: "List of the dock's items", label: "items" },
  { file: "settings-item", alt: "Editing a dock item", label: "item editor" },
  { file: "settings-about", alt: "About page with the update check", label: "about and updates" },
];

const src = (theme: Theme, file: string) => Object.entries(files).find(([k]) => k.endsWith(`/${theme}/${file}.png`))?.[1];

/** Screenshots in CRT frames with a theme switcher (Neon by default); click one to see it large. */
export function Screenshots() {
  const dialog = useRef<HTMLDialogElement>(null);
  const [theme, setTheme] = useState<Theme>("neon");
  const [open, setOpen] = useState(SHOTS[0]);
  const shots = SHOTS.map((s) => ({ ...s, src: src(theme, s.file) })).filter((s) => s.src);

  return (
    <section className="bg-[linear-gradient(#0d0716,#120818_40%,#0d0716)] py-20" aria-labelledby="shots-title">
      <h2 id="shots-title" className="flex flex-col items-center gap-3 px-4">
        <NeonSign text="ON SCREEN" px={6} />
        <span className="sr-only">Screenshots</span>
      </h2>

      <div className="mt-8 flex justify-center" role="radiogroup" aria-label="App theme">
        <div className="pixel-bevel flex bg-[#120a1b] p-1">
          {THEMES.map((t) => (
            <button
              key={t.key}
              type="button"
              role="radio"
              aria-checked={theme === t.key}
              onClick={() => setTheme(t.key)}
              className={`cursor-pointer px-4 py-2 font-pixel text-xs ${theme === t.key ? "bg-pink text-bg" : "text-lilac-2 hover:text-hot"}`}
            >
              {t.label}
            </button>
          ))}
        </div>
      </div>

      <ul className="mx-auto mt-10 grid max-w-6xl gap-6 px-4 sm:grid-cols-2">
        {shots.map((s, i) => (
          <li key={s.file} className={i === 0 ? "sm:col-span-2" : ""}>
            <button
              type="button"
              onClick={() => {
                setOpen(s);
                dialog.current?.showModal();
              }}
              className="group block w-full cursor-zoom-in rounded-2xl border-2 border-edge-2 bg-[#160c1f] p-3 text-left transition-colors hover:border-pink/70"
            >
              <span className="scanlines block overflow-hidden rounded-xl">
                <img src={s.src} alt={`${s.alt} (${theme} theme)`} className="block w-full" loading="lazy" />
              </span>
              <span className="mt-2 flex items-center justify-between px-1 font-pixel text-xs text-dim group-hover:text-pink">
                {s.label}
                <span className="size-1.5 rounded-full bg-pink" />
              </span>
            </button>
          </li>
        ))}
      </ul>
      <dialog
        ref={dialog}
        onClick={() => dialog.current?.close()}
        className="m-auto max-h-[92vh] w-[min(96vw,1400px)] cursor-zoom-out bg-transparent p-0 backdrop:bg-[#05030a]/85"
      >
        <img src={src(theme, open.file)} alt={`${open.alt} (${theme} theme)`} className="neon-box mx-auto max-h-[90vh] w-auto rounded-lg" />
      </dialog>
    </section>
  );
}
