import type { SessionEndReason } from "@ctrlsmart/protocol";
import type { FailureReason, SessionState } from "./session-state";

const FAILURE_MESSAGES: Record<FailureReason, string> = {
  no_interactive_session: "No one is signed in on this device, so there is no screen to show.",
  helper_failed: "The agent could not start screen capture on this device.",
  busy: "Someone else is already viewing this device.",
  agent_offline: "The device is offline.",
  policy_denied: "Viewing this device is not allowed.",
  request_failed: "The session could not be started.",
  signaling_lost: "The connection to the server was lost.",
  connection_failed: "Could not connect to the device's video. A firewall may be blocking it.",
};

const END_MESSAGES: Record<SessionEndReason, string> = {
  viewer_closed: "You disconnected.",
  agent_closed: "The device disconnected.",
  timeout: "The connection to the device timed out.",
  error: "The session ended because of an error on the device.",
  revoked: "The session was ended by an administrator.",
};

/** The banner text for a state, in words a technician understands. */
export function describeSession(state: SessionState): string {
  switch (state.kind) {
    case "idle":
    case "requesting":
      return "Starting session…";
    case "signaling":
      return "Waiting for the device…";
    case "connecting":
      return "Connecting to the screen…";
    case "live":
      return "Live";
    case "ended":
      return END_MESSAGES[state.reason];
    case "failed":
      return state.detail ?? FAILURE_MESSAGES[state.reason];
  }
}
