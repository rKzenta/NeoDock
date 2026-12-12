import { useEffect, useState } from "react";

export const REPO = "https://github.com/rKzenta/NeoDock";

export type Release = { version: string; url: string; sizeMb?: number; date?: string };

const FALLBACK: Release = { version: "", url: `${REPO}/releases/latest` };

/**
 * The latest release, read from the public GitHub API in the browser, so a new release needs no site rebuild.
 * Uses the NeoDock-*.msi asset (the name comes from release.yml); falls back to the releases page.
 */
export function useLatestRelease() {
  const [release, setRelease] = useState<Release>(FALLBACK);
  useEffect(() => {
    const ctrl = new AbortController();
    fetch("https://api.github.com/repos/rKzenta/NeoDock/releases/latest", { signal: ctrl.signal })
      .then((r) => (r.ok ? r.json() : Promise.reject(r.status)))
      .then((data: { tag_name: string; published_at: string; assets: { name: string; browser_download_url: string; size: number }[] }) => {
        const msi = data.assets.find((a) => /^NeoDock-.*\.msi$/.test(a.name));
        setRelease({
          version: data.tag_name.replace(/^v/, ""),
          url: msi?.browser_download_url ?? FALLBACK.url,
          sizeMb: msi ? Math.round((msi.size / 1048576) * 10) / 10 : undefined,
          date: data.published_at?.slice(0, 10),
        });
      })
      .catch(() => {});
    return () => ctrl.abort();
  }, []);
  return release;
}
