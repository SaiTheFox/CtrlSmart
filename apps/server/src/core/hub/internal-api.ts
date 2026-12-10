import type { Technician } from "@ctrlsmart/protocol";

/**
 * The internal contract between the Worker's routes and the DeviceHub. The
 * Worker authenticates the caller first, then forwards the WebSocket upgrade to
 * these paths with the verified identity in headers. The DeviceHub is reachable
 * only through the Worker, so these headers cannot come from outside.
 */
export const HUB_PATHS = {
  agentConnect: "/agent-connect",
  viewerConnect: "/viewer-connect",
} as const;

export const HUB_HEADERS = {
  deviceId: "X-CtrlSmart-Device-Id",
  sessionId: "X-CtrlSmart-Session-Id",
  /** JSON-encoded `Technician`. */
  technician: "X-CtrlSmart-Technician",
} as const;

/** Origin used for internal requests; the DeviceHub only looks at the path. */
export const HUB_ORIGIN = "https://device-hub.internal";

/** Data kept on each hibernatable socket (`serializeAttachment`). */
export type SocketAttachment =
  | { role: "agent"; deviceId: string; connectedAt: number }
  | { role: "viewer"; deviceId: string; sessionId: string; technician: Technician };
