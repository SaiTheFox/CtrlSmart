/**
 * Every message `type` string in the protocol. Code refers to these constants,
 * never to string literals, so a rename is a compile error rather than a silent miss.
 */
export const MESSAGE_TYPES = {
  error: "error",
  agentHello: "agent.hello",
  serverWelcome: "server.welcome",
  sessionRequest: "session.request",
  sessionAccepted: "session.accepted",
  sessionRejected: "session.rejected",
  sessionEnd: "session.end",
  sessionControl: "session.control",
  sessionCommand: "session.command",
  signalOffer: "signal.offer",
  signalAnswer: "signal.answer",
  signalIce: "signal.ice",
  inputMove: "input.move",
  inputButton: "input.button",
  inputWheel: "input.wheel",
  inputKey: "input.key",
  inputRelease: "input.release",
  inputText: "input.text",
} as const;

export type MessageType = (typeof MESSAGE_TYPES)[keyof typeof MESSAGE_TYPES];

/** Lowercase dot-case `family.action`, or a single lowercase word such as `error`. */
export const MESSAGE_TYPE_PATTERN = /^[a-z]+(\.[a-z]+)?$/;

/**
 * Heartbeat frames. Deliberately outside the envelope (plain text) so the
 * DeviceHub's WebSocket auto-response can answer without waking the object.
 */
export const HEARTBEAT_PING = "ping";
export const HEARTBEAT_PONG = "pong";
