import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

/** Where `pnpm --filter @ctrlsmart/server dev` (wrangler dev) listens. */
const WORKER_DEV_ORIGIN = "http://localhost:8787";

export default defineConfig({
  plugins: [react()],
  // `pnpm --filter @ctrlsmart/web dev` gives hot reload for UI work; API calls
  // go to the local Worker. `pnpm dev` at the root serves the built app from
  // the Worker instead, which is how production serves it.
  server: {
    // ws: the viewer's signaling WebSocket also lives under /api.
    proxy: { "/api": { target: WORKER_DEV_ORIGIN, ws: true } },
  },
});
