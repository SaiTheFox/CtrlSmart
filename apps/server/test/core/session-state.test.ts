import { describe, expect, it } from "vitest";
import {
  acceptSession,
  decideViewerAttach,
  endReasonColumn,
  startSession,
} from "../../src/core/sessions/session-state";

const TECHNICIAN = { email: "tech@example.com", displayName: "Tech" };
const SESSION_ID = "5f1c3a7e-9b2d-4c8e-b6a4-1d3f5e7a9c0b";

describe("session state", () => {
  it("starts a session when the agent is connected and none is active", () => {
    expect(decideViewerAttach({ active: undefined, agentConnected: true })).toEqual({
      kind: "start",
    });
  });

  it("rejects a second session while one is active, even before acceptance", () => {
    const active = startSession(SESSION_ID, TECHNICIAN, 1);

    expect(decideViewerAttach({ active, agentConnected: true })).toEqual({
      kind: "reject",
      reason: "busy",
    });
    expect(decideViewerAttach({ active: acceptSession(active), agentConnected: true })).toEqual({
      kind: "reject",
      reason: "busy",
    });
  });

  it("rejects when the agent is not connected", () => {
    expect(decideViewerAttach({ active: undefined, agentConnected: false })).toEqual({
      kind: "reject",
      reason: "agent_offline",
    });
  });

  it("moves from requested to accepted without changing identity", () => {
    const requested = startSession(SESSION_ID, TECHNICIAN, 42);

    expect(requested.phase).toBe("requested");
    expect(acceptSession(requested)).toEqual({ ...requested, phase: "accepted" });
  });

  it("records rejections with a prefix so they are distinguishable from ends", () => {
    expect(endReasonColumn({ kind: "rejected", reason: "busy" })).toBe("rejected:busy");
    expect(endReasonColumn({ kind: "ended", reason: "viewer_closed" })).toBe("viewer_closed");
  });
});
