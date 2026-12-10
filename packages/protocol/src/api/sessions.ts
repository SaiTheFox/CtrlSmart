import { z } from "zod";
import { iceServerSchema } from "../messages/session";

/** `POST /api/devices/:id/sessions` response. The ticket opens the viewer WebSocket once. */
export const createSessionResponseSchema = z.object({
  sessionId: z.uuidv4(),
  ticket: z.string().min(1),
  iceServers: z.array(iceServerSchema),
});

export type CreateSessionResponse = z.infer<typeof createSessionResponseSchema>;
