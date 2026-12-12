import { z } from "zod";
import { type Envelope, envelopeSchema } from "./envelope";
import { agentHelloMessageSchema, serverWelcomeMessageSchema } from "./messages/agent";
import { errorMessageSchema } from "./messages/error";
import {
  inputButtonMessageSchema,
  inputKeyMessageSchema,
  inputMoveMessageSchema,
  inputReleaseMessageSchema,
  inputTextMessageSchema,
  inputWheelMessageSchema,
} from "./messages/input";
import {
  sessionAcceptedMessageSchema,
  sessionCommandMessageSchema,
  sessionControlMessageSchema,
  sessionEndMessageSchema,
  sessionRejectedMessageSchema,
  sessionRequestMessageSchema,
} from "./messages/session";
import {
  signalAnswerMessageSchema,
  signalIceMessageSchema,
  signalOfferMessageSchema,
} from "./messages/signal";

/** Every known message, discriminated on `type`. */
export const messageSchema = z.discriminatedUnion("type", [
  errorMessageSchema,
  agentHelloMessageSchema,
  serverWelcomeMessageSchema,
  sessionRequestMessageSchema,
  sessionAcceptedMessageSchema,
  sessionRejectedMessageSchema,
  sessionEndMessageSchema,
  sessionControlMessageSchema,
  sessionCommandMessageSchema,
  signalOfferMessageSchema,
  signalAnswerMessageSchema,
  signalIceMessageSchema,
  inputMoveMessageSchema,
  inputButtonMessageSchema,
  inputWheelMessageSchema,
  inputKeyMessageSchema,
  inputReleaseMessageSchema,
  inputTextMessageSchema,
]);

export type Message = z.infer<typeof messageSchema>;

const KNOWN_TYPES: ReadonlySet<string> = new Set(
  messageSchema.options.map((option) => option.shape.type.value),
);

/**
 * Outcome of parsing one inbound frame. The protocol rules (docs/protocol.md)
 * say what to do with each kind:
 * - `ok`: handle it.
 * - `unknown_type`: log a warning and ignore it. Never reply with an error.
 * - `invalid`: reply `error` with code `invalid_message` (using `refId` when
 *   the envelope `id` was readable), then ignore it.
 */
export type ParseResult =
  | { kind: "ok"; message: Message }
  | { kind: "unknown_type"; envelope: Envelope }
  | { kind: "invalid"; issues: z.core.$ZodIssue[]; refId: string | undefined };

/** Validates an already-JSON-decoded value as a protocol message. */
export function parseMessage(input: unknown): ParseResult {
  const envelope = envelopeSchema.safeParse(input);
  if (!envelope.success) {
    return { kind: "invalid", issues: envelope.error.issues, refId: readableId(input) };
  }
  if (!KNOWN_TYPES.has(envelope.data.type)) {
    return { kind: "unknown_type", envelope: envelope.data };
  }
  const message = messageSchema.safeParse(input);
  if (!message.success) {
    return { kind: "invalid", issues: message.error.issues, refId: envelope.data.id };
  }
  return { kind: "ok", message: message.data };
}

function readableId(input: unknown): string | undefined {
  if (typeof input !== "object" || input === null || !("id" in input)) {
    return undefined;
  }
  const id = z.uuidv4().safeParse(input.id);
  return id.success ? id.data : undefined;
}
