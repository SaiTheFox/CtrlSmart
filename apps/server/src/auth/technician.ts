import type { Technician } from "@ctrlsmart/protocol";
import { createMiddleware } from "hono/factory";
import { readConfig } from "../config";
import type { Env } from "../env";
import { systemClock } from "../lib/clock";
import { AppError } from "../lib/errors";
import { createLogger } from "../lib/logger";
import { verifyAccessJwt } from "./access-jwt";
import { accessKeyLookup } from "./access-keys";

const log = createLogger("auth");

export const ACCESS_JWT_HEADER = "Cf-Access-Jwt-Assertion";

/** The identity used for every request in `AUTH_MODE=dev`. */
export const DEV_TECHNICIAN: Technician = {
  email: "dev@localhost",
  displayName: "Local developer",
};

const LOCAL_HOSTNAMES: ReadonlySet<string> = new Set(["localhost", "127.0.0.1", "[::1]"]);

export type TechnicianVariables = { technician: Technician };

/**
 * Requires a signed-in technician and stores it as `c.var.technician`.
 * `AUTH_MODE=dev` works only on a local host name, so a production Worker with a
 * wrong setting refuses requests instead of letting everyone in (brief §7.5).
 */
export const requireTechnician = createMiddleware<{
  Bindings: Env;
  Variables: TechnicianVariables;
}>(async (c, next) => {
  const config = readConfig(c.env);
  if (config.authMode === "dev") {
    if (!LOCAL_HOSTNAMES.has(new URL(c.req.url).hostname)) {
      log.error("AUTH_MODE=dev used on a non-local host; refusing", {
        host: new URL(c.req.url).hostname,
      });
      throw new AppError("auth_misconfigured", 500, "The server is not configured correctly.");
    }
    c.set("technician", DEV_TECHNICIAN);
    return next();
  }
  const token = c.req.header(ACCESS_JWT_HEADER);
  if (token === undefined) {
    throw new AppError("unauthorized", 401, "Sign in required.");
  }
  const result = await verifyAccessJwt(token, {
    teamDomain: config.accessTeamDomain,
    audience: config.accessAudience,
    now: systemClock(),
    keys: accessKeyLookup(config.accessTeamDomain, systemClock),
  });
  if (!result.ok) {
    log.warn("Access JWT rejected", { reason: result.reason });
    throw new AppError("unauthorized", 401, "Sign in required.");
  }
  c.set("technician", { email: result.identity.email, displayName: result.identity.email });
  return next();
});
