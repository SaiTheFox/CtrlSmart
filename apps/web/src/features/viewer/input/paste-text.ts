import { MAX_INPUT_TEXT_LENGTH, MESSAGE_TYPES } from "@ctrlsmart/protocol";
import type { InputMessage } from "./input-messages";

/**
 * Longest text "Paste as keystrokes" sends. The agent queues at most four messages' worth of
 * text to type (TextTyper.MaxPendingLength); at about 2,000 characters a second that is 8 s.
 */
export const MAX_PASTE_LENGTH = 4 * MAX_INPUT_TEXT_LENGTH;

/**
 * `input.text` messages for `text`, each within the protocol's limit. Never splits a surrogate
 * pair or a CR LF, which would type half a character or two line breaks.
 */
export function pasteMessages(text: string): InputMessage[] {
  const messages: InputMessage[] = [];
  for (let start = 0; start < text.length; ) {
    let end = Math.min(start + MAX_INPUT_TEXT_LENGTH, text.length);
    if (end < text.length && end - start > 1 && splitsPair(text, end)) {
      end -= 1;
    }
    messages.push({ type: MESSAGE_TYPES.inputText, payload: { text: text.slice(start, end) } });
    start = end;
  }
  return messages;
}

/** Whether cutting `text` before `index` separates a surrogate pair or a CR LF. */
function splitsPair(text: string, index: number): boolean {
  const before = text.charCodeAt(index - 1);
  const isHighSurrogate = before >= 0xd800 && before <= 0xdbff;
  return isHighSurrogate || (text[index - 1] === "\r" && text[index] === "\n");
}
