import { DurableObject } from "cloudflare:workers";
import type { Env } from "../env";

/**
 * One instance per device (`idFromName(deviceId)`). Holds the agent's
 * WebSocket, tracks presence and relays signaling (brief §7.3).
 *
 * Empty in M0: presence arrives in M2 and relay in M3. This class stays a thin
 * shell; decisions belong in `src/core/`.
 */
export class DeviceHub extends DurableObject<Env> {}
