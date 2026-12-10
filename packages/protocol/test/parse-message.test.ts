import { describe, expect, it } from "vitest";
import { MESSAGE_TYPES, PROTOCOL_ERROR_CODES, PROTOCOL_VERSION, parseMessage } from "../src/index";

const MESSAGE_ID = "0b6f6a3e-6d1c-4a8f-9a63-0d6f2a1f9c11";

function validError(): Record<string, unknown> {
  return {
    v: PROTOCOL_VERSION,
    type: MESSAGE_TYPES.error,
    id: MESSAGE_ID,
    payload: { code: PROTOCOL_ERROR_CODES.invalidMessage, message: "Bad payload." },
  };
}

describe("parseMessage", () => {
  it("accepts a valid error message without optional fields", () => {
    expect(parseMessage(validError()).kind).toBe("ok");
  });

  it("tolerates unknown fields so additive changes stay compatible", () => {
    const message = { ...validError(), addedLater: true };

    expect(parseMessage(message).kind).toBe("ok");
  });

  it("reports a well-formed message of an unknown type as unknown_type", () => {
    const result = parseMessage({ ...validError(), type: "future.thing", payload: {} });

    expect(result.kind).toBe("unknown_type");
  });

  it.each([
    ["a different protocol version", { v: 2 }],
    ["a missing id", { id: undefined }],
    ["a non-UUID id", { id: "not-a-uuid" }],
    ["a type that is not dot-case", { type: "Signal.Offer" }],
    ["a payload that is not an object", { payload: "text" }],
  ])("rejects an envelope with %s", (_label, override) => {
    expect(parseMessage({ ...validError(), ...override }).kind).toBe("invalid");
  });

  it("rejects an error payload without a code and keeps the id for the reply", () => {
    const result = parseMessage({ ...validError(), payload: { message: "No code." } });

    expect(result).toMatchObject({ kind: "invalid", refId: MESSAGE_ID });
  });

  it("rejects input that is not an object", () => {
    expect(parseMessage("ping")).toMatchObject({ kind: "invalid", refId: undefined });
  });
});
