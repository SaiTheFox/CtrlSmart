import { z } from "zod";
import { envelopeSchema } from "../envelope";
import { MESSAGE_TYPES } from "../message-types";

/** Signaling messages always carry the remote session's id in the envelope. */
const signalEnvelopeSchema = envelopeSchema.extend({ sessionId: z.uuidv4() });

/** Upper bound for an SDP blob; real offers are a few kilobytes. */
const MAX_SDP_LENGTH = 64 * 1024;

export const sdpPayloadSchema = z.object({
  sdp: z.string().min(1).max(MAX_SDP_LENGTH),
});

/**
 * A trickled ICE candidate. `candidate: null` marks the end of candidates; all
 * three fields are always present (possibly null) so both stacks read the same shape.
 */
export const icePayloadSchema = z.object({
  candidate: z.string().max(1024).nullable(),
  sdpMid: z.string().max(64).nullable(),
  sdpMLineIndex: z.number().int().nonnegative().nullable(),
});

/** Agent → server → viewer. The agent is the offerer (ADR-0003). */
export const signalOfferMessageSchema = signalEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.signalOffer),
  payload: sdpPayloadSchema,
});
/** Viewer → server → agent. */
export const signalAnswerMessageSchema = signalEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.signalAnswer),
  payload: sdpPayloadSchema,
});
/** Both directions. */
export const signalIceMessageSchema = signalEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.signalIce),
  payload: icePayloadSchema,
});

export type SdpPayload = z.infer<typeof sdpPayloadSchema>;
export type IcePayload = z.infer<typeof icePayloadSchema>;
export type SignalOfferMessage = z.infer<typeof signalOfferMessageSchema>;
export type SignalAnswerMessage = z.infer<typeof signalAnswerMessageSchema>;
export type SignalIceMessage = z.infer<typeof signalIceMessageSchema>;
