import { defineConfig } from "vitest/config";
import path from "node:path";

export default defineConfig({
  resolve: { alias: { "@": path.resolve(__dirname) } },
  // Components are written for Next's automatic JSX runtime
  esbuild: { jsx: "automatic" },
  // Pure logic runs in node; a component test opts into the browser-like environment with `// @vitest-environment jsdom`
  test: { include: ["tests/**/*.test.{ts,tsx}"], environment: "node" },
});
