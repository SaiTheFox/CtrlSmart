import type { SessionEndReason, SessionRejectedReason } from "@ctrlsmart/protocol";

/** Why a session never got going or broke, from the viewer's point of view. */
export type FailureReason =
  | SessionRejectedReason
  | "request_failed"
  | "signaling_lost"
  | "connection_failed";

export type VideoSize = { width: number; height: number };

/**
 * The viewer's one state machine (brief §9.2):
 * `idle → requesting → signaling → connecting → live → ended | failed`.
 * The page renders from this alone.
 */
export type SessionState =
  | { kind: "idle" }
  | { kind: "requesting" }
  | { kind: "signaling"; sessionId: string }
  | { kind: "connecting"; sessionId: string; display: VideoSize }
  | { kind: "live"; sessionId: string; display: VideoSize }
  | { kind: "ended"; reason: SessionEndReason }
  | { kind: "failed"; reason: FailureReason; detail?: string };

export type SessionEvent =
  | { type: "start" }
  | { type: "created"; sessionId: string }
  | { type: "accepted"; display: VideoSize }
  | { type: "media_connected" }
  | { type: "ended"; reason: SessionEndReason }
  | { type: "failed"; reason: FailureReason; detail?: string };

export const INITIAL_SESSION_STATE: SessionState = { kind: "idle" };

/** True once the session is over, whichever way it ended. */
export function isFinished(state: SessionState): boolean {
  return state.kind === "ended" || state.kind === "failed";
}

/**
 * Applies one event. Events that make no sense in the current state are ignored
 * (a late ICE failure after the session ended must not turn "ended" into "failed").
 */
export function sessionReducer(state: SessionState, event: SessionEvent): SessionState {
  if (isFinished(state)) {
    return event.type === "start" ? { kind: "requesting" } : state;
  }
  switch (event.type) {
    case "start":
      return state.kind === "idle" ? { kind: "requesting" } : state;
    case "created":
      return state.kind === "requesting"
        ? { kind: "signaling", sessionId: event.sessionId }
        : state;
    case "accepted":
      return state.kind === "signaling"
        ? { kind: "connecting", sessionId: state.sessionId, display: event.display }
        : state;
    case "media_connected":
      return state.kind === "connecting"
        ? { kind: "live", sessionId: state.sessionId, display: state.display }
        : state;
    case "ended":
      return { kind: "ended", reason: event.reason };
    case "failed":
      return event.detail === undefined
        ? { kind: "failed", reason: event.reason }
        : { kind: "failed", reason: event.reason, detail: event.detail };
  }
}
