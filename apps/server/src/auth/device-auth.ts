import { z } from "zod";
import type { devicesRepo } from "../db/devices-repo";
import { sha256Hex, timingSafeEqual } from "../lib/crypto";

/** `Authorization: Bearer <deviceId>.<deviceSecret>` (ADR-0005). */
const BEARER_PATTERN = /^Bearer ([0-9a-f-]{36})\.([A-Za-z0-9_-]+)$/;

export type DeviceAuthResult =
  | { ok: true; deviceId: string }
  | { ok: false; reason: "malformed" | "unknown" | "revoked" | "bad_secret" };

/**
 * Checks a device's bearer credentials against the stored hash. Every failure
 * looks the same to the caller (401); the reason is for logs only.
 */
export async function authenticateDevice(
  authorization: string | undefined,
  devices: Pick<ReturnType<typeof devicesRepo>, "findCredentials">,
): Promise<DeviceAuthResult> {
  const match = authorization === undefined ? null : BEARER_PATTERN.exec(authorization);
  const deviceId = match?.[1];
  const secret = match?.[2];
  if (deviceId === undefined || secret === undefined || !z.uuidv4().safeParse(deviceId).success) {
    return { ok: false, reason: "malformed" };
  }
  const record = await devices.findCredentials(deviceId);
  if (record === null) {
    return { ok: false, reason: "unknown" };
  }
  if (!timingSafeEqual(await sha256Hex(secret), record.secretHash)) {
    return { ok: false, reason: "bad_secret" };
  }
  if (record.revokedAt !== null) {
    return { ok: false, reason: "revoked" };
  }
  return { ok: true, deviceId };
}
