import type { EnrollmentTokenStatus, EnrollmentTokenSummary } from "@ctrlsmart/protocol";

type TokenRow = {
  id: string;
  label: string;
  max_uses: number;
  uses: number;
  expires_at: number;
  created_by: string;
  created_at: number;
  revoked_at: number | null;
};

export type NewEnrollmentToken = {
  id: string;
  tokenHash: string;
  label: string;
  maxUses: number;
  expiresAt: number;
  createdBy: string;
  createdAt: number;
};

const COLUMNS = "id, label, max_uses, uses, expires_at, created_by, created_at, revoked_at";

/** The `enrollment_tokens` table. Only the SHA-256 hash of a token is stored. */
export function enrollmentTokensRepo(db: D1Database) {
  return {
    async insert(token: NewEnrollmentToken): Promise<void> {
      await db
        .prepare(
          `INSERT INTO enrollment_tokens (id, token_hash, label, max_uses, uses, expires_at, created_by, created_at)
           VALUES (?, ?, ?, ?, 0, ?, ?, ?)`,
        )
        .bind(
          token.id,
          token.tokenHash,
          token.label,
          token.maxUses,
          token.expiresAt,
          token.createdBy,
          token.createdAt,
        )
        .run();
    },

    async list(now: number): Promise<EnrollmentTokenSummary[]> {
      const { results } = await db
        .prepare(`SELECT ${COLUMNS} FROM enrollment_tokens ORDER BY created_at DESC`)
        .all<TokenRow>();
      return results.map((row) => toSummary(row, now));
    },

    async findById(id: string, now: number): Promise<EnrollmentTokenSummary | null> {
      const row = await db
        .prepare(`SELECT ${COLUMNS} FROM enrollment_tokens WHERE id = ?`)
        .bind(id)
        .first<TokenRow>();
      return row === null ? null : toSummary(row, now);
    },

    /** Returns false when the token does not exist or was already revoked. */
    async revoke(id: string, now: number): Promise<boolean> {
      const result = await db
        .prepare("UPDATE enrollment_tokens SET revoked_at = ? WHERE id = ? AND revoked_at IS NULL")
        .bind(now, id)
        .run();
      return result.meta.changes > 0;
    },

    /**
     * The id of the token with this hash if it could still enroll a machine (not revoked, not
     * expired, under its use limit), without using it. Null otherwise.
     */
    async findUsableId(tokenHash: string, now: number): Promise<string | null> {
      const row = await db
        .prepare(
          `SELECT id FROM enrollment_tokens
           WHERE token_hash = ? AND revoked_at IS NULL AND expires_at > ? AND uses < max_uses`,
        )
        .bind(tokenHash, now)
        .first<{ id: string }>();
      return row?.id ?? null;
    },

    /**
     * Uses the token with this hash once, if it is still valid (not revoked, not
     * expired, under its use limit). One conditional UPDATE, so two agents
     * enrolling at the same moment cannot both take the last use.
     * Returns the token's id, or null if it cannot be used.
     */
    async consume(tokenHash: string, now: number): Promise<string | null> {
      const row = await db
        .prepare(
          `UPDATE enrollment_tokens SET uses = uses + 1
           WHERE token_hash = ? AND revoked_at IS NULL AND expires_at > ? AND uses < max_uses
           RETURNING id`,
        )
        .bind(tokenHash, now)
        .first<{ id: string }>();
      return row?.id ?? null;
    },
  };
}

export function tokenStatus(
  token: Pick<EnrollmentTokenSummary, "revokedAt" | "expiresAt" | "uses" | "maxUses">,
  now: number,
): EnrollmentTokenStatus {
  if (token.revokedAt !== null) {
    return "revoked";
  }
  if (token.uses >= token.maxUses) {
    return "used_up";
  }
  return token.expiresAt <= now ? "expired" : "active";
}

function toSummary(row: TokenRow, now: number): EnrollmentTokenSummary {
  const summary = {
    id: row.id,
    label: row.label,
    maxUses: row.max_uses,
    uses: row.uses,
    expiresAt: row.expires_at,
    createdBy: row.created_by,
    createdAt: row.created_at,
    revokedAt: row.revoked_at,
  };
  return { ...summary, status: tokenStatus(summary, now) };
}
