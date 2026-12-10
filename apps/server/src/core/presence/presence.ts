/**
 * Agent presence rules (brief §3.1). Pure: the DeviceHub supplies timestamps.
 */

/** How often the agent sends `ping`; told to the agent in `server.welcome`. */
export const HEARTBEAT_INTERVAL_SEC = 30;

/** An agent silent for longer than this is treated as gone (three missed heartbeats). */
export const AGENT_STALE_AFTER_MS = 90_000;

/** How often the DeviceHub checks for a stale agent while one is connected. */
export const PRESENCE_CHECK_INTERVAL_MS = 120_000;

/**
 * Whether an agent last heard from at `lastHeardAt` should be disconnected and
 * marked offline at `now`.
 */
export function isAgentStale(lastHeardAt: number, now: number): boolean {
  return now - lastHeardAt > AGENT_STALE_AFTER_MS;
}

/**
 * The most recent sign of life: the latest heartbeat (answered by auto-response,
 * so it does not wake the DeviceHub) or, before the first heartbeat, when the
 * socket was accepted.
 */
export function lastHeardAt(connectedAt: number, lastHeartbeatAt: number | null): number {
  return lastHeartbeatAt === null ? connectedAt : Math.max(connectedAt, lastHeartbeatAt);
}
