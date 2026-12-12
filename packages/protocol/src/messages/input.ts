import { z } from "zod";
import { envelopeSchema } from "../envelope";
import { MESSAGE_TYPES } from "../message-types";

/*
 * Remote input (ADR-0009). These travel viewer → agent over the session's `input` WebRTC
 * data channel, never through the server, so they carry no `sessionId`: the channel itself
 * belongs to one session. The agent applies them only while control is on (`session.control`).
 */

/** Label of the data channel the agent opens for input (mirrored in the agent's transport). */
export const INPUT_CHANNEL_LABEL = "input";

/** Windows wheel units: 120 is one notch. Larger values are clamped by the viewer. */
export const WHEEL_DELTA = 120;
export const MAX_WHEEL_UNITS = 10 * WHEEL_DELTA;

/** A position on the shared screen as a fraction of its size; (0, 0) is the top left. */
const fractionSchema = z.number().min(0).max(1);

export const MOUSE_BUTTONS = ["left", "middle", "right", "back", "forward"] as const;

export const inputMovePayloadSchema = z.object({ x: fractionSchema, y: fractionSchema });

/** A press or release at the pointer's current position (the viewer sends the position first). */
export const inputButtonPayloadSchema = z.object({
  button: z.enum(MOUSE_BUTTONS),
  pressed: z.boolean(),
});

/** Scroll amounts in wheel units; positive `dy` scrolls down, positive `dx` right (as `WheelEvent`). */
export const inputWheelPayloadSchema = z.object({
  dx: z.number().int().min(-MAX_WHEEL_UNITS).max(MAX_WHEEL_UNITS),
  dy: z.number().int().min(-MAX_WHEEL_UNITS).max(MAX_WHEEL_UNITS),
});

/** One physical key, named by `KeyboardEvent.code` (e.g. `KeyA`, `ShiftLeft`, `ArrowUp`). */
export const inputKeyPayloadSchema = z.object({
  code: z.string().regex(/^[A-Za-z0-9]{1,32}$/),
  pressed: z.boolean(),
});

/** Release every key and button the agent is holding down for this viewer. */
export const inputReleasePayloadSchema = z.object({});

/** Longest text one `input.text` may carry, in UTF-16 code units (JavaScript string length). */
export const MAX_INPUT_TEXT_LENGTH = 4000;

/**
 * Text to type on the endpoint as characters, not physical keys ("paste as keystrokes",
 * ADR-0012), so the result does not depend on either side's keyboard layout. Line breaks
 * press Enter and tabs press Tab.
 */
export const inputTextPayloadSchema = z.object({
  text: z.string().min(1).max(MAX_INPUT_TEXT_LENGTH),
});

export const inputMoveMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.inputMove),
  payload: inputMovePayloadSchema,
});
export const inputButtonMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.inputButton),
  payload: inputButtonPayloadSchema,
});
export const inputWheelMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.inputWheel),
  payload: inputWheelPayloadSchema,
});
export const inputKeyMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.inputKey),
  payload: inputKeyPayloadSchema,
});
export const inputReleaseMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.inputRelease),
  payload: inputReleasePayloadSchema,
});
export const inputTextMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.inputText),
  payload: inputTextPayloadSchema,
});

export type MouseButton = (typeof MOUSE_BUTTONS)[number];
export type InputMovePayload = z.infer<typeof inputMovePayloadSchema>;
export type InputButtonPayload = z.infer<typeof inputButtonPayloadSchema>;
export type InputWheelPayload = z.infer<typeof inputWheelPayloadSchema>;
export type InputKeyPayload = z.infer<typeof inputKeyPayloadSchema>;
export type InputTextPayload = z.infer<typeof inputTextPayloadSchema>;
