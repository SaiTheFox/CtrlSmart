import { z } from "zod";
import { envelopeSchema } from "../envelope";
import { MESSAGE_TYPES } from "../message-types";

/** Session messages always carry the remote session's id in the envelope. */
const sessionEnvelopeSchema = envelopeSchema.extend({ sessionId: z.uuidv4() });

/** One ICE server, in the shape `RTCPeerConnection` accepts (with `urls` always a list). */
export const iceServerSchema = z.object({
  urls: z.array(z.string().min(1)).min(1),
  username: z.string().optional(),
  credential: z.string().optional(),
});

export const technicianSchema = z.object({
  email: z.string().min(1).max(320),
  /** Shown in the endpoint's "is viewing this screen" indicator. */
  displayName: z.string().min(1).max(200),
});

/** Server → agent: a technician wants to view the screen. */
export const sessionRequestPayloadSchema = z.object({
  technician: technicianSchema,
  iceServers: z.array(iceServerSchema),
});

/** Agent → server → viewer: the helper is running and will send an offer. */
export const sessionAcceptedPayloadSchema = z.object({
  /** Size of the video the agent sends (after any downscaling). */
  display: z.object({
    width: z.number().int().positive(),
    height: z.number().int().positive(),
  }),
});

export const SESSION_REJECTED_REASONS = [
  "no_interactive_session",
  "helper_failed",
  "busy",
  "agent_offline",
  "policy_denied",
] as const;

/** Agent or server → viewer: the session cannot start. */
export const sessionRejectedPayloadSchema = z.object({
  reason: z.enum(SESSION_REJECTED_REASONS),
});

export const SESSION_END_REASONS = [
  "viewer_closed",
  "agent_closed",
  "timeout",
  "error",
  "revoked",
] as const;

/** Any side → the others: the session is over. */
export const sessionEndPayloadSchema = z.object({
  reason: z.enum(SESSION_END_REASONS),
});

/**
 * Viewer → server → agent: switch remote control on or off (ADR-0009). Every session starts
 * view-only. The server records it; the agent applies input only while it is on.
 */
export const sessionControlPayloadSchema = z.object({
  enabled: z.boolean(),
});

/**
 * What `session.command` can ask of the endpoint (ADR-0012). Each needs control to be on.
 * `ctrl_alt_del` shows the Windows security screen; `lock`, `sign_out`, `restart` and
 * `shut_down` act on the console session or the machine.
 */
export const SESSION_COMMANDS = [
  "ctrl_alt_del",
  "lock",
  "sign_out",
  "restart",
  "shut_down",
] as const;

/**
 * Viewer → server → agent: run one command on the endpoint. The server relays it only while
 * control is on and audits it; the agent checks control again before acting.
 */
export const sessionCommandPayloadSchema = z.object({
  command: z.enum(SESSION_COMMANDS),
});

export const sessionRequestMessageSchema = sessionEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.sessionRequest),
  payload: sessionRequestPayloadSchema,
});
export const sessionAcceptedMessageSchema = sessionEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.sessionAccepted),
  payload: sessionAcceptedPayloadSchema,
});
export const sessionRejectedMessageSchema = sessionEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.sessionRejected),
  payload: sessionRejectedPayloadSchema,
});
export const sessionEndMessageSchema = sessionEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.sessionEnd),
  payload: sessionEndPayloadSchema,
});

export const sessionControlMessageSchema = sessionEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.sessionControl),
  payload: sessionControlPayloadSchema,
});
export const sessionCommandMessageSchema = sessionEnvelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.sessionCommand),
  payload: sessionCommandPayloadSchema,
});

export type IceServer = z.infer<typeof iceServerSchema>;
export type Technician = z.infer<typeof technicianSchema>;
export type SessionRejectedReason = (typeof SESSION_REJECTED_REASONS)[number];
export type SessionEndReason = (typeof SESSION_END_REASONS)[number];
export type SessionRequestMessage = z.infer<typeof sessionRequestMessageSchema>;
export type SessionAcceptedMessage = z.infer<typeof sessionAcceptedMessageSchema>;
export type SessionRejectedMessage = z.infer<typeof sessionRejectedMessageSchema>;
export type SessionEndMessage = z.infer<typeof sessionEndMessageSchema>;
export type SessionControlPayload = z.infer<typeof sessionControlPayloadSchema>;
export type SessionControlMessage = z.infer<typeof sessionControlMessageSchema>;
export type SessionCommand = (typeof SESSION_COMMANDS)[number];
export type SessionCommandPayload = z.infer<typeof sessionCommandPayloadSchema>;
export type SessionCommandMessage = z.infer<typeof sessionCommandMessageSchema>;
