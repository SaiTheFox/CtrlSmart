import {
  type InputButtonPayload,
  type InputKeyPayload,
  type InputMovePayload,
  type InputTextPayload,
  type InputWheelPayload,
  type MESSAGE_TYPES,
  type MouseButton,
  PROTOCOL_VERSION,
} from "@ctrlsmart/protocol";

/** The messages the viewer sends on the `input` data channel (ADR-0009). */
export type InputMessage =
  | { type: typeof MESSAGE_TYPES.inputMove; payload: InputMovePayload }
  | { type: typeof MESSAGE_TYPES.inputButton; payload: InputButtonPayload }
  | { type: typeof MESSAGE_TYPES.inputWheel; payload: InputWheelPayload }
  | { type: typeof MESSAGE_TYPES.inputKey; payload: InputKeyPayload }
  | { type: typeof MESSAGE_TYPES.inputRelease; payload: Record<string, never> }
  | { type: typeof MESSAGE_TYPES.inputText; payload: InputTextPayload };

/** One data channel frame: a protocol envelope without `sessionId` (the channel is the session's). */
export function encodeInput(message: InputMessage): string {
  return JSON.stringify({
    v: PROTOCOL_VERSION,
    type: message.type,
    id: crypto.randomUUID(),
    payload: message.payload,
  });
}

/** `MouseEvent.button` numbers, in order, as protocol button names. */
const BUTTONS_BY_NUMBER: readonly MouseButton[] = ["left", "middle", "right", "back", "forward"];

/** The protocol name for a `MouseEvent.button`, or undefined for buttons the protocol lacks. */
export function mouseButton(button: number): MouseButton | undefined {
  return BUTTONS_BY_NUMBER[button];
}
