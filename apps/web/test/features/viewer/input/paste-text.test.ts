import { MAX_INPUT_TEXT_LENGTH, parseMessage } from "@ctrlsmart/protocol";
import { describe, expect, it } from "vitest";
import { encodeInput } from "../../../../src/features/viewer/input/input-messages";
import { pasteMessages } from "../../../../src/features/viewer/input/paste-text";

const texts = (text: string) =>
  pasteMessages(text).map((message) => (message.payload as { text: string }).text);

describe("pasteMessages", () => {
  it("sends short text as one valid input.text message", () => {
    const messages = pasteMessages("hunter2\n");

    expect(messages).toEqual([{ type: "input.text", payload: { text: "hunter2\n" } }]);
    for (const message of messages) {
      expect(parseMessage(JSON.parse(encodeInput(message)))).toMatchObject({ kind: "ok" });
    }
  });

  it("splits long text at the protocol's limit and loses nothing", () => {
    const text = "x".repeat(MAX_INPUT_TEXT_LENGTH * 2 + 5);

    const parts = texts(text);

    expect(parts.map((part) => part.length)).toEqual([
      MAX_INPUT_TEXT_LENGTH,
      MAX_INPUT_TEXT_LENGTH,
      5,
    ]);
    expect(parts.join("")).toBe(text);
  });

  it("never splits a surrogate pair or a CR LF", () => {
    const emoji = `${"x".repeat(MAX_INPUT_TEXT_LENGTH - 1)}😀y`;
    const crlf = `${"x".repeat(MAX_INPUT_TEXT_LENGTH - 1)}\r\ny`;

    expect(texts(emoji)).toEqual(["x".repeat(MAX_INPUT_TEXT_LENGTH - 1), "😀y"]);
    expect(texts(crlf)).toEqual(["x".repeat(MAX_INPUT_TEXT_LENGTH - 1), "\r\ny"]);
  });
});
