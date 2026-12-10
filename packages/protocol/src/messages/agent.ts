import { z } from "zod";
import { envelopeSchema } from "../envelope";
import { MESSAGE_TYPES } from "../message-types";

/** Sent by the agent right after its WebSocket opens. Identity shown in the device list. */
export const agentHelloPayloadSchema = z.object({
  agentVersion: z.string().min(1).max(64),
  hostname: z.string().min(1).max(255),
  osName: z.string().min(1).max(128),
  osVersion: z.string().min(1).max(64),
  osBuild: z.string().min(1).max(64),
});

export const agentHelloMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.agentHello),
  payload: agentHelloPayloadSchema,
});

/** The server's reply to `agent.hello`. */
export const serverWelcomePayloadSchema = z.object({
  deviceId: z.uuidv4(),
  /** Unix epoch milliseconds, for the agent's clock-skew logging. */
  serverTime: z.number().int().nonnegative(),
  /** How often the agent sends the `ping` heartbeat. */
  heartbeatIntervalSec: z.number().int().positive(),
});

export const serverWelcomeMessageSchema = envelopeSchema.extend({
  type: z.literal(MESSAGE_TYPES.serverWelcome),
  payload: serverWelcomePayloadSchema,
});

export type AgentHelloPayload = z.infer<typeof agentHelloPayloadSchema>;
export type AgentHelloMessage = z.infer<typeof agentHelloMessageSchema>;
export type ServerWelcomePayload = z.infer<typeof serverWelcomePayloadSchema>;
export type ServerWelcomeMessage = z.infer<typeof serverWelcomeMessageSchema>;
