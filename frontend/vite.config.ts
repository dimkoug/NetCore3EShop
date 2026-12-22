import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

// Vite only bundles the files while the image is built. nginx serves them; see Dockerfile and nginx.conf.
export default defineConfig({
    plugins: [react(), tailwindcss()],
    test: { environment: "jsdom", setupFiles: "tests/setup.ts" },
});
