import { z } from "zod";
import type { Env } from "./env";
import { AppError } from "./lib/errors";

/** Shortest acceptable `SESSION_TICKET_SECRET` (bytes of text); shorter keys weaken the HMAC. */
const MIN_TICKET_SECRET_LENGTH = 32;

const configSchema = z
  .object({
    AUTH_MODE: z.enum(["access", "dev"]),
    ACCESS_TEAM_DOMAIN: z.string().default(""),
    ACCESS_AUD: z.string().default(""),
    SESSION_TICKET_SECRET: z.string().min(MIN_TICKET_SECRET_LENGTH),
    APP_HOSTNAME: z.string().default(""),
    AGENT_HOSTNAME: z.string().default(""),
  })
  .refine(
    (config) =>
      config.AUTH_MODE !== "access" ||
      (config.ACCESS_TEAM_DOMAIN !== "" && config.ACCESS_AUD !== ""),
    {
      message: "AUTH_MODE=access needs ACCESS_TEAM_DOMAIN and ACCESS_AUD",
    },
  );

/** Validated Worker configuration (brief §7.5). */
export type ServerConfig = {
  authMode: "access" | "dev";
  accessTeamDomain: string;
  accessAudience: string;
  sessionTicketSecret: string;
  /** Empty means "any host" (local development and workers.dev). */
  appHostname: string;
  agentHostname: string;
};

/**
 * Reads and validates the vars and secrets. A misconfigured Worker fails every
 * request with `auth_misconfigured` rather than running with weakened checks.
 */
export function readConfig(env: Env): ServerConfig {
  // Secrets are not in the generated Env type (they are set with `wrangler secret`), so the
  // bindings are read as an untyped record and validated here.
  const parsed = configSchema.safeParse(env as unknown as Record<string, unknown>);
  if (!parsed.success) {
    throw new AppError("auth_misconfigured", 500, "The server is not configured correctly.");
  }
  const config = parsed.data;
  return {
    authMode: config.AUTH_MODE,
    accessTeamDomain: config.ACCESS_TEAM_DOMAIN,
    accessAudience: config.ACCESS_AUD,
    sessionTicketSecret: config.SESSION_TICKET_SECRET,
    appHostname: config.APP_HOSTNAME,
    agentHostname: config.AGENT_HOSTNAME,
  };
}
