import { MESSAGE_TYPES, type Message, type MessageType } from "@ctrlsmart/protocol";
import type { ActiveSession } from "../sessions/session-state";

export type SocketRole = "agent" | "viewer";

/**
 * What the DeviceHub does with a valid message from one of its sockets:
 * - `relay`: forward it unchanged to the other side of the active session.
 * - `handle`: the DeviceHub acts on it itself (e.g. `agent.hello`).
 * - `drop`: ignore it, logging `reason`.
 */
export type RelayDecision =
  | { kind: "relay"; to: SocketRole }
  | { kind: "handle" }
  | { kind: "drop"; reason: string };

/** Message types each role may send, and whether they are relayed or handled. */
const AGENT_RELAYED: ReadonlySet<MessageType> = new Set([
  MESSAGE_TYPES.sessionAccepted,
  MESSAGE_TYPES.sessionRejected,
  MESSAGE_TYPES.sessionEnd,
  MESSAGE_TYPES.signalOffer,
  MESSAGE_TYPES.signalIce,
]);
const AGENT_HANDLED: ReadonlySet<MessageType> = new Set([
  MESSAGE_TYPES.agentHello,
  MESSAGE_TYPES.error,
]);
const VIEWER_RELAYED: ReadonlySet<MessageType> = new Set([
  MESSAGE_TYPES.signalAnswer,
  MESSAGE_TYPES.signalIce,
  MESSAGE_TYPES.sessionEnd,
  MESSAGE_TYPES.sessionControl,
  MESSAGE_TYPES.sessionCommand,
]);
// `input.*` is in neither list on purpose: input travels peer to peer over the data channel
// (ADR-0009), so the same messages arriving over a WebSocket are dropped.

/**
 * Relay rules (brief §7.3): messages only cross between the agent and the viewer
 * of the active session, only in the allowed direction, and only for that
 * session's id. `viewerSessionId` is the session the sending viewer socket was
 * admitted for (from its ticket); it is ignored for the agent.
 */
export function decideRelay(input: {
  from: SocketRole;
  message: Message;
  active: ActiveSession | undefined;
  viewerSessionId?: string;
}): RelayDecision {
  const { from, message, active } = input;
  if (from === "agent" && AGENT_HANDLED.has(message.type)) {
    return { kind: "handle" };
  }
  const allowed = from === "agent" ? AGENT_RELAYED : VIEWER_RELAYED;
  if (!allowed.has(message.type)) {
    return { kind: "drop", reason: `${message.type} is not accepted from the ${from}` };
  }
  if (active === undefined || !("sessionId" in message) || message.sessionId !== active.sessionId) {
    return { kind: "drop", reason: "no active session with that sessionId" };
  }
  if (from === "viewer" && input.viewerSessionId !== active.sessionId) {
    return { kind: "drop", reason: "viewer socket belongs to another session" };
  }
  // Commands act on the machine (ADR-0012), so like input they need the audited control switch.
  if (message.type === MESSAGE_TYPES.sessionCommand && active.controlling !== true) {
    return { kind: "drop", reason: "session.command needs control to be on" };
  }
  return { kind: "relay", to: from === "agent" ? "viewer" : "agent" };
}
