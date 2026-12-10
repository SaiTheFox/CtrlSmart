import { QueryClient } from "@tanstack/react-query";
import { ApiError } from "./api-error";

/** Client errors (4xx) will not fix themselves; retrying them only delays the message. */
const MAX_RETRIES = 2;

export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: (failureCount, error) =>
          failureCount < MAX_RETRIES &&
          !(error instanceof ApiError && error.status >= 400 && error.status < 500),
      },
    },
  });
}
