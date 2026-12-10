import {
  type Message,
  type MessageType,
  PROTOCOL_VERSION,
  parseMessage,
} from "@ctrlsmart/protocol";

/** Builds a validated protocol message for tests; throws if the shape is wrong. */
export function message<T extends MessageType>(
  type: T,
  payload: Extract<Message, { type: T }>["payload"],
  sessionId?: string,
): Extract<Message, { type: T }> {
  const result = parseMessage({
    v: PROTOCOL_VERSION,
    type,
    id: crypto.randomUUID(),
    ...(sessionId === undefined ? {} : { sessionId }),
    payload,
  });
  if (result.kind !== "ok") {
    throw new Error(`Test built an invalid ${type} message`);
  }
  return result.message as Extract<Message, { type: T }>;
}

export const AGENT_HELLO_PAYLOAD = {
  agentVersion: "0.1.0",
  hostname: "TEST-PC",
  osName: "Windows 11 Pro",
  osVersion: "10.0.26100",
  osBuild: "26100.2314",
} as const;
