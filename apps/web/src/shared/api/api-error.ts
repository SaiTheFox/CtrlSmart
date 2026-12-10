/**
 * A failed API call. `code` is the server's error code (docs/protocol.md), or
 * `network_error` / `invalid_response` for failures on the way.
 */
export class ApiError extends Error {
  readonly status: number;
  readonly code: string;

  constructor(status: number, code: string, message: string) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.code = code;
  }
}

/** A message for the user from anything a query or mutation threw. */
export function errorMessage(error: unknown): string {
  return error instanceof ApiError ? error.message : "Something went wrong.";
}
