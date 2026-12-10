import { type Technician, technicianSchema } from "@ctrlsmart/protocol";
import { z } from "zod";
import {
  decodeUtf8Base64Url,
  encodeUtf8Base64Url,
  hmacSha256,
  timingSafeEqual,
} from "../../lib/crypto";

/**
 * Viewer WebSocket tickets (ADR-0005): `<base64url(claims)>.<base64url(hmac)>`.
 * Short-lived and bound to one device; single use is enforced by the DeviceHub.
 */
export const TICKET_TTL_MS = 60_000;

const ticketClaimsSchema = z.object({
  sessionId: z.uuidv4(),
  deviceId: z.uuidv4(),
  technician: technicianSchema,
  /** Expiry, Unix epoch milliseconds. */
  exp: z.number().int(),
});

export type TicketClaims = z.infer<typeof ticketClaimsSchema>;

export type TicketVerification =
  | { ok: true; claims: TicketClaims }
  | { ok: false; reason: "malformed" | "bad_signature" | "expired" | "wrong_device" };

export async function signTicket(
  input: { sessionId: string; deviceId: string; technician: Technician; now: number },
  secret: string,
): Promise<string> {
  const claims: TicketClaims = {
    sessionId: input.sessionId,
    deviceId: input.deviceId,
    technician: input.technician,
    exp: input.now + TICKET_TTL_MS,
  };
  const body = encodeUtf8Base64Url(JSON.stringify(claims));
  return `${body}.${await hmacSha256(secret, body)}`;
}

/** Checks signature, expiry and device binding. Does not check single use. */
export async function verifyTicket(
  ticket: string,
  secret: string,
  expected: { deviceId: string; now: number },
): Promise<TicketVerification> {
  const [body, signature, ...rest] = ticket.split(".");
  if (body === undefined || signature === undefined || rest.length > 0) {
    return { ok: false, reason: "malformed" };
  }
  if (!timingSafeEqual(signature, await hmacSha256(secret, body))) {
    return { ok: false, reason: "bad_signature" };
  }
  const claims = parseClaims(body);
  if (claims === undefined) {
    return { ok: false, reason: "malformed" };
  }
  if (claims.exp <= expected.now) {
    return { ok: false, reason: "expired" };
  }
  if (claims.deviceId !== expected.deviceId) {
    return { ok: false, reason: "wrong_device" };
  }
  return { ok: true, claims };
}

function parseClaims(body: string): TicketClaims | undefined {
  try {
    const parsed = ticketClaimsSchema.safeParse(JSON.parse(decodeUtf8Base64Url(body)));
    return parsed.success ? parsed.data : undefined;
  } catch {
    // Signed but undecodable can only mean a key reused across formats; treat as malformed.
    return undefined;
  }
}
