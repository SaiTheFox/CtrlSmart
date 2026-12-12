import type { SessionEndReason, SessionRejectedReason, Technician } from "@ctrlsmart/protocol";

/**
 * The one remote session a device may have at a time (brief §3.1, M3), as the
 * DeviceHub stores it. Pure transitions; the DeviceHub persists the result.
 */
export type ActiveSession = {
  sessionId: string;
  technician: Technician;
  phase: "requested" | "accepted";
  requestedAt: number;
  /** Whether the technician has control right now (ADR-0009). Absent in sessions stored before it existed. */
  controlling?: boolean;
};

export type ViewerAttachDecision =
  | { kind: "start" }
  | { kind: "reject"; reason: Extract<SessionRejectedReason, "busy" | "agent_offline"> };

/**
 * Decides what happens when a viewer arrives with a valid, unused ticket.
 * One session per device; an agent must be connected to receive the request.
 */
export function decideViewerAttach(input: {
  active: ActiveSession | undefined;
  agentConnected: boolean;
}): ViewerAttachDecision {
  if (input.active !== undefined) {
    return { kind: "reject", reason: "busy" };
  }
  if (!input.agentConnected) {
    return { kind: "reject", reason: "agent_offline" };
  }
  return { kind: "start" };
}

export function startSession(
  sessionId: string,
  technician: Technician,
  now: number,
): ActiveSession {
  return { sessionId, technician, phase: "requested", requestedAt: now };
}

export function acceptSession(session: ActiveSession): ActiveSession {
  return { ...session, phase: "accepted" };
}

/** The session after the viewer switched control on or off (`session.control`). */
export function setControl(session: ActiveSession, enabled: boolean): ActiveSession {
  return { ...session, controlling: enabled };
}

/** How the `remote_sessions` row records the way a session finished. */
export type SessionOutcome =
  | { kind: "rejected"; reason: SessionRejectedReason }
  | { kind: "ended"; reason: SessionEndReason };

/** The `end_reason` column value: `rejected:<reason>` or the end reason itself. */
export function endReasonColumn(outcome: SessionOutcome): string {
  return outcome.kind === "rejected" ? `rejected:${outcome.reason}` : outcome.reason;
}
