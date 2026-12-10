import { z } from "zod";
import { agentHelloPayloadSchema } from "../messages/agent";

/** Upper bound for the plaintext enrollment token the agent sends. */
const MAX_ENROLLMENT_TOKEN_LENGTH = 128;

/** `POST /agent/v1/enroll` body: the token plus the identity also sent in `agent.hello`. */
export const enrollRequestSchema = agentHelloPayloadSchema.extend({
  enrollmentToken: z.string().min(1).max(MAX_ENROLLMENT_TOKEN_LENGTH),
});

/** The device's credentials. Returned once; the server keeps only the secret's hash. */
export const enrollResponseSchema = z.object({
  deviceId: z.uuidv4(),
  deviceSecret: z.string().min(1),
});

export type EnrollRequest = z.infer<typeof enrollRequestSchema>;
export type EnrollResponse = z.infer<typeof enrollResponseSchema>;
