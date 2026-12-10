import { describe, expect, it } from "vitest";
import { MESSAGE_TYPES, PROTOCOL_VERSION, parseMessage } from "../src/index";

const MESSAGE_ID = "4b3a2918-0f7e-4d6c-a5b4-c3d2e1f0a9b8";
const SESSION_ID = "5f1c3a7e-9b2d-4c8e-b6a4-1d3f5e7a9c0b";

function iceMessage(payload: Record<string, unknown>) {
  return {
    v: PROTOCOL_VERSION,
    type: MESSAGE_TYPES.signalIce,
    id: MESSAGE_ID,
    sessionId: SESSION_ID,
    payload,
  };
}

describe("session and signal messages", () => {
  it("accepts the end-of-candidates marker (all fields null)", () => {
    const result = parseMessage(iceMessage({ candidate: null, sdpMid: null, sdpMLineIndex: null }));

    expect(result.kind).toBe("ok");
  });

  it("rejects a signal message without a sessionId", () => {
    const { sessionId: _omitted, ...withoutSession } = iceMessage({
      candidate: null,
      sdpMid: null,
      sdpMLineIndex: null,
    });

    const result = parseMessage(withoutSession);

    expect(result).toMatchObject({ kind: "invalid", refId: MESSAGE_ID });
  });

  it("rejects an ICE payload that omits a field instead of sending null", () => {
    expect(parseMessage(iceMessage({ candidate: null })).kind).toBe("invalid");
  });

  it("rejects a session.rejected reason outside the list", () => {
    const message = {
      v: PROTOCOL_VERSION,
      type: MESSAGE_TYPES.sessionRejected,
      id: MESSAGE_ID,
      sessionId: SESSION_ID,
      payload: { reason: "because" },
    };

    expect(parseMessage(message).kind).toBe("invalid");
  });

  it("rejects an offer with an empty SDP", () => {
    const message = {
      v: PROTOCOL_VERSION,
      type: MESSAGE_TYPES.signalOffer,
      id: MESSAGE_ID,
      sessionId: SESSION_ID,
      payload: { sdp: "" },
    };

    expect(parseMessage(message).kind).toBe("invalid");
  });
});
