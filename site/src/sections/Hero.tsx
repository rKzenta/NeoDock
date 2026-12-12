import { NeonSign } from "../bar/NeonSign";
import { PixelRain } from "../bar/PixelRain";
import { REPO, useLatestRelease } from "../release";
import { Dock } from "./Dock";

export function Hero() {
  const release = useLatestRelease();
  return (
    <header className="relative overflow-hidden bg-wall">
      <div className="absolute inset-0 bg-[radial-gradient(circle_at_25%_35%,rgba(255,95,184,0.18),transparent_55%)]" />
      <div className="relative mx-auto grid max-w-6xl gap-10 px-6 pt-16 pb-8 md:grid-cols-[1.1fr_1fr] md:pt-24">
        <div>
          <a href="https://rkzenta.github.io/" className="font-pixel text-xs text-lilac-2 hover:text-hot">← rKzenta's bar</a>
          <h1 className="mt-6">
            <NeonSign text="NeoDock" px={9} className="max-w-full" />
            <span className="sr-only">NeoDock</span>
          </h1>
          <p className="mt-6 font-mono text-lg text-text">
            a fast, lightweight dock launcher for Windows<span className="animate-blink text-pink">_</span>
          </p>
          <p className="mt-3 max-w-lg font-mono text-sm text-dim">
            One native executable. No .NET runtime to install, starts instantly, stays out of the way.
          </p>
          <div className="mt-8 flex flex-wrap items-center gap-3">
            <a href={release.url} className="rounded bg-pink px-5 py-3 font-pixel text-sm text-bg shadow-[0_0_18px_rgba(255,95,184,0.5)] hover:bg-hot">
              download{release.version && ` ${release.version}`}
            </a>
            <a href={REPO} className="rounded border border-pink px-5 py-3 font-pixel text-sm text-pink hover:bg-pink/10">github</a>
          </div>
          <p className="mt-3 font-mono text-xs text-dim">
            Windows 10 | 11, x64 · MSI{release.sizeMb && `, ${release.sizeMb} MB`}{release.date && ` · ${release.date}`} · MIT
          </p>
        </div>
        {/* a pixel window onto the city: bevelled plum frame and mullions, a sill, neon light on the inner edge */}
        <div className="relative hidden self-start md:block" aria-hidden>
          <div className="bg-[#5b3d7a] p-2.5 shadow-[inset_3px_3px_0_#9474bb,inset_-3px_-3px_0_#26163a,0_0_0_3px_#0a0510,0_0_28px_rgba(255,95,184,0.22)]">
            <div className="relative h-60 overflow-hidden shadow-[0_0_0_2px_#26163a]">
              <img src={`${import.meta.env.BASE_URL}art/street-far.png`} alt="" className="pixelated absolute inset-0 h-full w-full object-cover object-[30%_50%]" />
              <PixelRain pixel={3} density={3} />
              <div className="absolute top-0 bottom-0 left-1/2 w-2.5 -translate-x-1/2 bg-[#5b3d7a] shadow-[inset_2px_0_0_#9474bb,inset_-2px_0_0_#26163a,0_0_0_1px_#1a0f26]" />
              <div className="absolute inset-x-0 top-[38%] h-2.5 bg-[#5b3d7a] shadow-[inset_0_2px_0_#9474bb,inset_0_-2px_0_#26163a,0_0_0_1px_#1a0f26]" />
              <div className="pointer-events-none absolute inset-0 shadow-[inset_3px_3px_0_#1a0f26,inset_0_0_14px_rgba(255,95,184,0.35)]" />
            </div>
          </div>
          <div className="-mx-3 h-3 bg-[#6d4b92] shadow-[inset_0_2px_0_#a585cc,inset_0_-2px_0_#26163a,0_0_0_3px_#0a0510,0_6px_14px_rgba(0,0,0,0.6)]" />
        </div>
      </div>

      {/* the counter with a live dock on it */}
      <div className="relative mt-10 pt-28">
        <Dock />
        <div className="h-24 bg-[linear-gradient(#2a1238,#170a22_12%,#07040c)] pt-6">
          <p className="text-center font-mono text-xs text-dim">hover the glasses. click one.</p>
        </div>
      </div>
    </header>
  );
}
