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

/** Parses a form post (urlencoded or multipart) against `schema`, or fails with `validation_failed` (400). */
export async function parseFormBody<T>(c: Context, schema: z.ZodType<T>): Promise<T> {
  let body: unknown;
  try {
    body = await c.req.parseBody();
  } catch {
    throw new AppError("validation_failed", 400, "The request body must be a form.");
  }
  const parsed = schema.safeParse(body);
  if (!parsed.success) {
    throw new AppError("validation_failed", 400, "The request body is invalid.");
  }
  return parsed.data;
}

/**
 * Refuses a request another site's page could have sent. JSON APIs are safe already (a
 * cross-site page cannot post JSON without a CORS preflight, which the Worker never allows),
 * but a plain HTML form post carries the Access cookie, so form endpoints must call this.
 */
export function requireSameOrigin(c: Context): void {
  const sameOrigin =
    c.req.header("sec-fetch-site") === "same-origin" ||
    c.req.header("origin") === new URL(c.req.url).origin;
  if (!sameOrigin) {
    throw new AppError("cross_origin_request", 403, "This request must come from the dashboard.");
  }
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
