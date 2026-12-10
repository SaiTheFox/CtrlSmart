import { z } from "zod";

/**
 * The body of every non-2xx HTTP response (brief §7.2). `code` is an open string
 * here: the server owns the list (apps/server/src/lib/errors.ts) and clients must
 * cope with codes they do not know.
 */
export const apiErrorBodySchema = z.object({
  error: z.object({ code: z.string(), message: z.string() }),
});

export type ApiErrorBody = z.infer<typeof apiErrorBodySchema>;
