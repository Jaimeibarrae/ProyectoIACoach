import { resolve } from "node:path"
import tailwindcss from "@tailwindcss/vite"
import react from "@vitejs/plugin-react"
import { defineConfig } from "vitest/config"

// https://vite.dev/config/
export default defineConfig(({ command }) => ({
  // Base relativa en producción: el sitio funciona bajo cualquier subruta (GitHub Pages: /nombre-del-repo/) gracias a HashRouter.
  base: command === "build" ? "./" : "/",
  plugins: [react(), tailwindcss()],
  test: { environment: "jsdom", globals: true, setupFiles: ["./src/test-setup.ts"], css: false },
  resolve: {
    alias: {
      "@": resolve(import.meta.dirname, "./src"),
    },
  },
}))
