import { Cocktail, type CocktailSpec } from "../bar/Cocktail";
import { NeonSign } from "../bar/NeonSign";

const FEATURES: { title: string; text: string; spec: CocktailSpec }[] = [
  { title: "Any number of docks", text: "On any edge of any monitor, each with its own icon size, spacing, opacity and position.", spec: { glass: "highball", liquid: ["#ff5fb8", "#c2185b"], garnish: "straw" } },
  { title: "Hover magnification", text: "The icon under the pointer grows and shows its name.", spec: { glass: "martini", liquid: ["#c084fc", "#9d4edd"], garnish: "cherry" } },
  { title: "Programs, files, folders, links", text: "Arguments, working folder and Run as administrator. .lnk and .url shortcuts become standalone items.", spec: { glass: "rocks", liquid: ["#fbbf24", "#fb923c"], garnish: "orange" } },
  { title: "Drag and drop", text: "Drop files from Explorer onto a dock to add them, drag icons to reorder them.", spec: { glass: "coupe", liquid: ["#22d3ee", "#0e7490"], garnish: "lime" } },
  { title: "Icons from anywhere", text: "The target's own icon, any .ico or image file, or any icon inside an .exe or .dll.", spec: { glass: "flute", liquid: ["#ffd6ec", "#ff5fb8"] } },
  { title: "Stay below windows", text: "A dock can sit beneath other windows and come up when the pointer rests on the edge. Fullscreen games don't trigger it.", spec: { glass: "rocks", liquid: ["#9d4edd", "#2c1a40"] } },
  { title: "Launch feedback", text: "Icons bounce or blink when you start them.", spec: { glass: "shot", liquid: ["#4ade80", "#15803d"] } },
  { title: "Windows 11 settings", text: "Light, dark and Neon themes, English and Russian UI that follows the Windows language.", spec: { glass: "coupe", liquid: ["#ff5fb8", "#9d4edd"], garnish: "umbrella" } },
  { title: "Built-in updates", text: "From GitHub Releases, installed only after you confirm. Verified before it runs.", spec: { glass: "highball", liquid: ["#c084fc", "#ff5fb8"], garnish: "lime" } },
];

export function Features() {
  return (
    <section className="mx-auto max-w-6xl px-4 py-20" aria-labelledby="features-title">
      <h2 id="features-title" className="flex flex-col items-center gap-3">
        <NeonSign text="MENU" px={7} />
        <span className="sr-only">Features</span>
        <span className="font-mono text-sm text-dim">what's in the glass</span>
      </h2>
      <ul className="mt-10 grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {FEATURES.map((f) => (
          <li key={f.title} className="flex gap-4 rounded-xl border border-edge bg-panel p-4 transition-colors hover:border-pink/60">
            <span className="grid h-[84px] w-[72px] shrink-0 place-items-center rounded-lg border border-edge-2 bg-cell">
              <Cocktail spec={f.spec} px={3} />
            </span>
            <span>
              <span className="block font-mono font-bold text-hot [text-shadow:0_0_6px_var(--color-pink)]">{f.title}</span>
              <span className="mt-1 block font-mono text-sm text-text/90">{f.text}</span>
            </span>
          </li>
        ))}
      </ul>
    </section>
  );
}
