import { Hono } from "hono";
import packageJson from "../../package.json" with { type: "json" };

/** `GET /api/health`: liveness check. No auth, no bindings touched. */
export const healthRoutes = new Hono().get("/health", (c) =>
  c.json({ ok: true, version: packageJson.version }),
);
