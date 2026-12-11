import { MESSAGE_TYPES, parseMessage } from "@ctrlsmart/protocol";
import { describe, expect, it } from "vitest";
import { encodeInput, mouseButton } from "../../../../src/features/viewer/input/input-messages";

describe("encodeInput", () => {
  it("writes envelopes the agent's parser accepts, without a sessionId", () => {
    const frame = encodeInput({
      type: MESSAGE_TYPES.inputKey,
      payload: { code: "KeyA", pressed: true },
    });

    const result = parseMessage(JSON.parse(frame));

    expect(result).toMatchObject({ kind: "ok", message: { type: "input.key" } });
    expect(JSON.parse(frame)).not.toHaveProperty("sessionId");
  });
});

describe("mouseButton", () => {
  it("names the five buttons the protocol knows, in MouseEvent.button order", () => {
    expect([0, 1, 2, 3, 4].map(mouseButton)).toEqual([
      "left",
      "middle",
      "right",
      "back",
      "forward",
    ]);
    expect(mouseButton(5)).toBeUndefined();
  });
});
