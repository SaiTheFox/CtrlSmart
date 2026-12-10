import { HUB_HEADERS, HUB_ORIGIN, type HUB_PATHS } from "../core/hub/internal-api";
import type { Env } from "../env";

/**
 * Forwards an authenticated WebSocket upgrade to the device's DeviceHub. Only the
 * headers the DeviceHub needs are sent, so nothing the client set (its
 * Authorization header, or a forged identity header) reaches it.
 */
export function forwardToDeviceHub(
  env: Env,
  deviceId: string,
  path: (typeof HUB_PATHS)[keyof typeof HUB_PATHS],
  identity: Record<string, string>,
): Promise<Response> {
  const stub = env.DEVICE_HUB.get(env.DEVICE_HUB.idFromName(deviceId));
  const headers = new Headers({
    Upgrade: "websocket",
    [HUB_HEADERS.deviceId]: deviceId,
    ...identity,
  });
  return stub.fetch(new Request(`${HUB_ORIGIN}${path}`, { headers }));
}

/** True for a WebSocket upgrade request. */
export function isWebSocketUpgrade(request: Request): boolean {
  return request.headers.get("Upgrade")?.toLowerCase() === "websocket";
}
