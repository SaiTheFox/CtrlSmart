import { createMiddleware } from "hono/factory";
import { readConfig } from "../config";
import type { Env } from "../env";
import { AppError } from "../lib/errors";

/**
 * Host-based routing (brief §7.1): `/api/*` answers only on the app hostname and
 * `/agent/*` only on the agent hostname. An empty hostname setting (local dev,
 * workers.dev) disables the check for that surface.
 */
export function hostGuard(surface: "app" | "agent") {
  return createMiddleware<{ Bindings: Env }>(async (c, next) => {
    const config = readConfig(c.env);
    const expected = surface === "app" ? config.appHostname : config.agentHostname;
    if (expected !== "" && new URL(c.req.url).hostname !== expected) {
      throw new AppError("not_found", 404, "No route matches this request.");
    }
    await next();
  });
}
