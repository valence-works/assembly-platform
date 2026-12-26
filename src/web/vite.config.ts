import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  build: { outDir: "../AssemblyPlatform.Host/wwwroot", emptyOutDir: true },
  server: { proxy: { "/api": "http://localhost:5080", "/sign-in": "http://localhost:5080" } },
  test: { environment: "jsdom" },
});
