import { DialogBox } from "../bar/DialogBox";
import { NeonSign } from "../bar/NeonSign";
import { REPO } from "../release";

const LINES = [
  "Download NeoDock-X.Y.Z.msi from the latest release and run it.",
  "It installs for you only, into %LocalAppData%\\Programs\\NeoDock. No admin rights, no setup wizard, and it starts right away.",
  "The installer isn't code-signed yet, so SmartScreen may say \"Windows protected your PC\". Choose More info, then Run anyway.",
  "Updates come by themselves: NeoDock checks GitHub once a day and asks before installing. Your settings stay.",
  "To uninstall, use Settings → Apps → Installed apps. That also clears %AppData%\\NeoDock.",
];

export function Install() {
  return (
    <section className="mx-auto max-w-4xl px-4 py-20" aria-labelledby="install-title">
      <h2 id="install-title" className="flex flex-col items-center gap-3">
        <NeonSign text="HOW TO" px={6} />
        <span className="sr-only">Installation</span>
      </h2>
      <div className="mt-10 flex flex-col items-center gap-6 sm:flex-row sm:items-end">
        <img
          src={`${import.meta.env.BASE_URL}art/bartender-portrait.png`}
          alt="The bartender of rKzenta's bar"
          className="pixelated w-40 shrink-0 sm:w-48"
          width={167}
          height={200}
        />
        <DialogBox speaker="rKzenta" aside="// install" lines={LINES} className="w-full" />
      </div>
      <p className="mt-8 text-center font-mono text-xs text-dim">
        Requirements: Windows 10 or 11, x64. Build from source: see{" "}
        <a href={`${REPO}/blob/master/docs/building.md`} className="text-lilac-2 hover:text-pink">docs/building.md</a>.
      </p>
    </section>
  );
}
