import { describe, expect, it } from "vitest";
import { MAX_WHEEL_UNITS, MESSAGE_TYPES, PROTOCOL_VERSION, parseMessage } from "../src/index";

const MESSAGE_ID = "4b3a2918-0f7e-4d6c-a5b4-c3d2e1f0a9b8";
const SESSION_ID = "5f1c3a7e-9b2d-4c8e-b6a4-1d3f5e7a9c0b";

function message(type: string, payload: Record<string, unknown>, sessionId?: string) {
  return {
    v: PROTOCOL_VERSION,
    type,
    id: MESSAGE_ID,
    ...(sessionId === undefined ? {} : { sessionId }),
    payload,
  };
}

describe("input messages", () => {
  it("accepts positions on the edges of the screen", () => {
    expect(parseMessage(message(MESSAGE_TYPES.inputMove, { x: 0, y: 1 })).kind).toBe("ok");
  });

  it.each([
    [-0.01, 0.5],
    [0.5, 1.01],
  ])("rejects a position off the screen (%d, %d)", (x, y) => {
    expect(parseMessage(message(MESSAGE_TYPES.inputMove, { x, y })).kind).toBe("invalid");
  });

  it("rejects a button outside the list", () => {
    const result = parseMessage(
      message(MESSAGE_TYPES.inputButton, { button: "x1", pressed: true }),
    );

    expect(result.kind).toBe("invalid");
  });

  it("rejects wheel amounts beyond the limit or with fractions", () => {
    expect(
      parseMessage(message(MESSAGE_TYPES.inputWheel, { dx: 0, dy: MAX_WHEEL_UNITS + 1 })).kind,
    ).toBe("invalid");
    expect(parseMessage(message(MESSAGE_TYPES.inputWheel, { dx: 0.5, dy: 0 })).kind).toBe(
      "invalid",
    );
  });

  it.each(["", "Key A", "Key-A", "A".repeat(33)])("rejects the key code %j", (code) => {
    const result = parseMessage(message(MESSAGE_TYPES.inputKey, { code, pressed: true }));

    expect(result.kind).toBe("invalid");
  });

  it("needs no sessionId: the data channel belongs to one session", () => {
    expect(parseMessage(message(MESSAGE_TYPES.inputRelease, {})).kind).toBe("ok");
  });
});

describe("session.control", () => {
  it("requires the sessionId like every session message", () => {
    const result = parseMessage(message(MESSAGE_TYPES.sessionControl, { enabled: true }));

    expect(result).toMatchObject({ kind: "invalid", refId: MESSAGE_ID });
  });

  it("requires a boolean", () => {
    const result = parseMessage(
      message(MESSAGE_TYPES.sessionControl, { enabled: "yes" }, SESSION_ID),
    );

    expect(result.kind).toBe("invalid");
  });
});
