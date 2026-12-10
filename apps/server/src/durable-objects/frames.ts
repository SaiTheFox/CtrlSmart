import {
  type Message,
  type MessageType,
  PROTOCOL_VERSION,
  parseMessage,
} from "@ctrlsmart/protocol";
import { newId } from "../lib/ids";

/** One inbound text frame after JSON decoding and protocol validation. */
export type ParsedFrame =
  | { kind: "ok"; message: Message; raw: string }
  | { kind: "unknown_type"; type: string }
  | { kind: "invalid"; refId: string | undefined };

export function parseFrame(raw: string): ParsedFrame {
  let json: unknown;
  try {
    json = JSON.parse(raw);
  } catch {
    return { kind: "invalid", refId: undefined };
  }
  const result = parseMessage(json);
  switch (result.kind) {
    case "ok":
      return { kind: "ok", message: result.message, raw };
    case "unknown_type":
      return { kind: "unknown_type", type: result.envelope.type };
    case "invalid":
      return { kind: "invalid", refId: result.refId };
  }
}

/** Serializes a new outbound message with a fresh id, typed by message type. */
export function createEnvelope<T extends MessageType>(
  type: T,
  payload: Extract<Message, { type: T }>["payload"],
  sessionId?: string,
): string {
  return JSON.stringify({
    v: PROTOCOL_VERSION,
    type,
    id: newId(),
    ...(sessionId === undefined ? {} : { sessionId }),
    payload,
  });
}
