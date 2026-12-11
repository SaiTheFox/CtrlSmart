import type { ContentfulStatusCode } from "hono/utils/http-status";

/** Every error code the HTTP API can return. Add new codes here, nowhere else. */
export type ErrorCode =
  | "not_found"
  | "internal_error"
  | "validation_failed"
  | "unauthorized"
  | "auth_misconfigured"
  | "device_not_found"
  | "device_offline"
  | "enrollment_token_not_found"
  | "enrollment_token_invalid"
  | "installer_not_found"
  | "cross_origin_request"
  | "ticket_invalid"
  | "ticket_used"
  | "upgrade_required";

/** The body of every non-2xx response (brief §7.2). */
export type ErrorBody = { error: { code: ErrorCode; message: string } };

/**
 * An expected failure with a stable code. Throw it from a handler or service;
 * the app's error handler turns it into an `ErrorBody` response.
 */
export class AppError extends Error {
  readonly code: ErrorCode;
  readonly httpStatus: ContentfulStatusCode;

  constructor(code: ErrorCode, httpStatus: ContentfulStatusCode, message: string) {
    super(message);
    this.name = "AppError";
    this.code = code;
    this.httpStatus = httpStatus;
  }
}

export function errorBody(code: ErrorCode, message: string): ErrorBody {
  return { error: { code, message } };
}
