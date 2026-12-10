import { describe, expect, it } from "vitest";
import {
  INITIAL_SESSION_STATE,
  type SessionEvent,
  type SessionState,
  sessionReducer,
} from "../../../src/features/viewer/session-state";

const SESSION_ID = "8a6e0804-2bd0-4672-b79d-d97027f9071a";
const DISPLAY = { width: 1920, height: 1080 };

function run(...events: SessionEvent[]): SessionState {
  return events.reduce(sessionReducer, INITIAL_SESSION_STATE);
}

describe("sessionReducer", () => {
  it("walks idle → requesting → signaling → connecting → live", () => {
    expect(
      run(
        { type: "start" },
        { type: "created", sessionId: SESSION_ID },
        { type: "accepted", display: DISPLAY },
        { type: "media_connected" },
      ),
    ).toEqual({ kind: "live", sessionId: SESSION_ID, display: DISPLAY });
  });

  it("ignores events out of order", () => {
    expect(run({ type: "start" }, { type: "accepted", display: DISPLAY })).toEqual({
      kind: "requesting",
    });
    expect(run({ type: "start" }, { type: "media_connected" })).toEqual({ kind: "requesting" });
  });

  it("ends or fails from any running state", () => {
    expect(run({ type: "start" }, { type: "ended", reason: "agent_closed" })).toEqual({
      kind: "ended",
      reason: "agent_closed",
    });
    expect(
      run(
        { type: "start" },
        { type: "created", sessionId: SESSION_ID },
        { type: "failed", reason: "busy" },
      ),
    ).toEqual({ kind: "failed", reason: "busy" });
  });

  it("keeps the first ending: a late failure does not replace it", () => {
    expect(
      run(
        { type: "start" },
        { type: "ended", reason: "viewer_closed" },
        { type: "failed", reason: "connection_failed" },
      ),
    ).toEqual({ kind: "ended", reason: "viewer_closed" });
  });

  it("starts again from a finished state", () => {
    expect(run({ type: "start" }, { type: "failed", reason: "busy" }, { type: "start" })).toEqual({
      kind: "requesting",
    });
  });

  it("keeps the detail of a failed request", () => {
    expect(
      run(
        { type: "start" },
        { type: "failed", reason: "request_failed", detail: "The device is offline." },
      ),
    ).toEqual({ kind: "failed", reason: "request_failed", detail: "The device is offline." });
  });
});
