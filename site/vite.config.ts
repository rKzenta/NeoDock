import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

// Served from GitHub Pages at https://rkzenta.github.io/NeoDock/.
// Screenshots come straight from ../docs/images (the README images), so they are never duplicated.
export default defineConfig({
  base: "/NeoDock/",
  plugins: [react(), tailwindcss()],
  resolve: { alias: { "@docs": fileURLToPath(new URL("../docs/images", import.meta.url)) } },
  server: { fs: { allow: [".."] } },
});
