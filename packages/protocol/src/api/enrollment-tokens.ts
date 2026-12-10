import { z } from "zod";

/** Bounds for a new token. Tokens are meant to be short-lived (brief §10). */
export const ENROLLMENT_TOKEN_LIMITS = {
  maxLabelLength: 100,
  minUses: 1,
  maxUses: 50,
  minLifetimeHours: 1,
  maxLifetimeHours: 7 * 24,
} as const;

export const ENROLLMENT_TOKEN_STATUSES = ["active", "expired", "revoked", "used_up"] as const;

/** A token as listed in the dashboard. Never includes the plaintext. */
export const enrollmentTokenSummarySchema = z.object({
  id: z.uuidv4(),
  label: z.string(),
  maxUses: z.number().int(),
  uses: z.number().int(),
  expiresAt: z.number().int(),
  createdBy: z.string(),
  createdAt: z.number().int(),
  revokedAt: z.number().int().nullable(),
  status: z.enum(ENROLLMENT_TOKEN_STATUSES),
});

export const enrollmentTokenListResponseSchema = z.object({
  tokens: z.array(enrollmentTokenSummarySchema),
});

/** `POST /api/enrollment-tokens` body. */
export const createEnrollmentTokenRequestSchema = z.object({
  label: z.string().trim().min(1).max(ENROLLMENT_TOKEN_LIMITS.maxLabelLength),
  maxUses: z
    .number()
    .int()
    .min(ENROLLMENT_TOKEN_LIMITS.minUses)
    .max(ENROLLMENT_TOKEN_LIMITS.maxUses),
  expiresInHours: z
    .number()
    .int()
    .min(ENROLLMENT_TOKEN_LIMITS.minLifetimeHours)
    .max(ENROLLMENT_TOKEN_LIMITS.maxLifetimeHours),
});

/** The only response that ever contains a token's plaintext. */
export const createEnrollmentTokenResponseSchema = z.object({
  token: enrollmentTokenSummarySchema,
  plaintext: z.string(),
});

export type EnrollmentTokenStatus = (typeof ENROLLMENT_TOKEN_STATUSES)[number];
export type EnrollmentTokenSummary = z.infer<typeof enrollmentTokenSummarySchema>;
export type EnrollmentTokenListResponse = z.infer<typeof enrollmentTokenListResponseSchema>;
export type CreateEnrollmentTokenRequest = z.infer<typeof createEnrollmentTokenRequestSchema>;
export type CreateEnrollmentTokenResponse = z.infer<typeof createEnrollmentTokenResponseSchema>;
