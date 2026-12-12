import { REPO } from "../release";

export function Footer() {
  return (
    <footer className="border-t border-edge bg-bg px-4 py-12 text-center">
      <nav className="flex flex-wrap justify-center gap-6 font-pixel text-xs" aria-label="Links">
        <a href={REPO} className="text-pink hover:text-hot">github</a>
        <a href={`${REPO}/releases`} className="text-lilac-2 hover:text-hot">releases</a>
        <a href={`${REPO}/blob/master/CHANGELOG.md`} className="text-lilac-2 hover:text-hot">changelog</a>
        <a href={`${REPO}/blob/master/LICENSE`} className="text-lilac-2 hover:text-hot">MIT license</a>
        <a href="https://rkzenta.github.io/" className="text-lilac-2 hover:text-hot">rKzenta's bar</a>
      </nav>
      <p className="mt-8 font-mono text-xs text-dim">✦ served at rKzenta's neon bar ✦</p>
    </footer>
  );
}
