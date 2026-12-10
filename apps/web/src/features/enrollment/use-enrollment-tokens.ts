import {
  type CreateEnrollmentTokenRequest,
  createEnrollmentTokenResponseSchema,
  enrollmentTokenListResponseSchema,
} from "@ctrlsmart/protocol";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiRequest, apiRequestNoContent } from "../../shared/api/api-client";

const TOKENS_QUERY_KEY = ["enrollment-tokens"] as const;

export function useEnrollmentTokens() {
  return useQuery({
    queryKey: TOKENS_QUERY_KEY,
    queryFn: async () =>
      (await apiRequest("/api/enrollment-tokens", enrollmentTokenListResponseSchema)).tokens,
  });
}

/** Creates a token. The response is the only place its plaintext ever appears. */
export function useCreateEnrollmentToken() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (request: CreateEnrollmentTokenRequest) =>
      apiRequest("/api/enrollment-tokens", createEnrollmentTokenResponseSchema, {
        method: "POST",
        body: request,
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: TOKENS_QUERY_KEY }),
  });
}

export function useRevokeEnrollmentToken() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (tokenId: string) =>
      apiRequestNoContent(`/api/enrollment-tokens/${encodeURIComponent(tokenId)}`, {
        method: "DELETE",
      }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: TOKENS_QUERY_KEY }),
  });
}
