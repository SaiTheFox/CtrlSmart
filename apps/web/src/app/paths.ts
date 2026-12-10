/** URL paths of dashboard pages. Links and routes both use these. */
export const PATHS = {
  devices: "/devices",
  enrollment: "/enrollment",
  /** Route pattern for one device's live view; build links with deviceViewPath(). */
  deviceView: "/devices/:deviceId/view",
} as const;

/** The live view of one device. */
export function deviceViewPath(deviceId: string): string {
  return `/devices/${encodeURIComponent(deviceId)}/view`;
}
