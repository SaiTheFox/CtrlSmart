import { apiErrorBodySchema } from "@ctrlsmart/protocol";
import type { z } from "zod";
import { ApiError } from "./api-error";

type RequestOptions = { method?: "GET" | "POST" | "DELETE"; body?: unknown };

/**
 * Calls the dashboard API and validates the response body against `schema`, so a
 * server change that breaks the contract fails loudly here instead of deep in the UI.
 */
export async function apiRequest<T>(
  path: string,
  schema: z.ZodType<T>,
  options: RequestOptions = {},
): Promise<T> {
  const response = await send(path, options);
  const body: unknown = await response.json().catch(() => undefined);
  const parsed = schema.safeParse(body);
  if (!parsed.success) {
    throw new ApiError(
      response.status,
      "invalid_response",
      "The server sent an unexpected response.",
    );
  }
  return parsed.data;
}

/** Like `apiRequest` for endpoints that answer 204 No Content. */
export async function apiRequestNoContent(
  path: string,
  options: RequestOptions = {},
): Promise<void> {
  await send(path, options);
}

async function send(path: string, options: RequestOptions): Promise<Response> {
  let response: Response;
  try {
    response = await fetch(path, {
      method: options.method ?? "GET",
      // Cloudflare Access answers an expired session with a redirect to its login page.
      // Following it cross-origin would fail opaquely, so surface it instead.
      redirect: "manual",
      ...(options.body === undefined
        ? {}
        : { headers: { "Content-Type": "application/json" }, body: JSON.stringify(options.body) }),
    });
  } catch {
    throw new ApiError(0, "network_error", "Could not reach the server.");
  }
  if (response.type === "opaqueredirect" || response.status === 401) {
    throw new ApiError(
      401,
      "unauthorized",
      "Your session has expired. Reload the page to sign in again.",
    );
  }
  if (!response.ok) {
    throw await toApiError(response);
  }
  return response;
}

async function toApiError(response: Response): Promise<ApiError> {
  const parsed = apiErrorBodySchema.safeParse(await response.json().catch(() => undefined));
  return parsed.success
    ? new ApiError(response.status, parsed.data.error.code, parsed.data.error.message)
    : new ApiError(response.status, "http_error", `The server answered ${response.status}.`);
}
