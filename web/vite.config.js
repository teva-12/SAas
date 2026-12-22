import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

// Dev setup: the browser talks only to Vite, which forwards /api to the .NET API and keeps the original Host
// header. Store subdomains like http://nile-atelier.localhost:5173 therefore reach the right tenant, and
// *.localhost counts as a secure context, so the camera works for the try-on.
export default defineConfig({
  plugins: [react()],
  server: {
    host: true,
    allowedHosts: true,
    proxy: { "/api": { target: "http://localhost:51520", changeOrigin: false } },
  },
});
