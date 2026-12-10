import { z } from "zod";
import { MESSAGE_TYPE_PATTERN } from "./message-types";

/**
 * Protocol major version. Additive changes keep it; breaking changes bump it
 * and need an ADR (see docs/protocol.md).
 */
export const PROTOCOL_VERSION = 1;

/**
 * The envelope every message travels in. `payload` is only checked to be an
 * object here; it is validated against the schema for `type` in `parseMessage`.
 *
 * Objects are not `.strict()`: receivers must tolerate fields added by a newer
 * sender, because additive changes do not bump `v`.
 */
export const envelopeSchema = z.object({
  v: z.literal(PROTOCOL_VERSION),
  type: z.string().regex(MESSAGE_TYPE_PATTERN),
  id: z.uuidv4(),
  sessionId: z.uuidv4().optional(),
  payload: z.record(z.string(), z.unknown()),
});

export type Envelope = z.infer<typeof envelopeSchema>;
