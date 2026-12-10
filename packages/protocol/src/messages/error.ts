import { z } from "zod";
import { envelopeSchema } from "../envelope";
import { MESSAGE_TYPES } from "../message-types";

/**
 * Error codes defined so far. `code` stays an open string on the wire so an
 * older receiver can still read an `error` carrying a code added later.
 */
export const PROTOCOL_ERROR_CODES = {
  invalidMessage: "invalid_message",
} as const;

export const errorPayloadSchema = z.object({
  code: z.string().min(1),
  message: z.string(),
  /** The `id` of the message this error replies to, when there is one. */
  refId: z.uuidv4().optional(),
});

export const errorMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.error),
  payload: errorPayloadSchema,
});

export type ErrorPayload = z.infer<typeof errorPayloadSchema>;
export type ErrorMessage = z.infer<typeof errorMessageSchema>;
