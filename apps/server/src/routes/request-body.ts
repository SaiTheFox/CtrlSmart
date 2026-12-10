import type { Context } from "hono";
import type { z } from "zod";
import { AppError } from "../lib/errors";

/** Parses a JSON request body against `schema`, or fails with `validation_failed` (400). */
export async function parseJsonBody<T>(c: Context, schema: z.ZodType<T>): Promise<T> {
  let body: unknown;
  try {
    body = await c.req.json();
  } catch {
    throw new AppError("validation_failed", 400, "The request body must be JSON.");
  }
  const parsed = schema.safeParse(body);
  if (!parsed.success) {
    throw new AppError("validation_failed", 400, "The request body is invalid.");
  }
  return parsed.data;
}

/** Rejects path ids that are not UUID v4 before they reach the database. */
export function requireUuidParam(
  value: string,
  code: "device_not_found" | "enrollment_token_not_found",
): string {
  if (!UUID_V4.test(value)) {
    throw new AppError(code, 404, "Not found.");
  }
  return value;
}

const UUID_V4 = /^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i;
