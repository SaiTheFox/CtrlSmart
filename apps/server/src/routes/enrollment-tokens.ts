import {
  type CreateEnrollmentTokenResponse,
  createEnrollmentTokenRequestSchema,
  type EnrollmentTokenSummary,
} from "@ctrlsmart/protocol";
import { Hono } from "hono";
import { requireTechnician, type TechnicianVariables } from "../auth/technician";
import { AUDIT_ACTIONS, auditRepo } from "../db/audit-repo";
import { enrollmentTokensRepo, tokenStatus } from "../db/enrollment-tokens-repo";
import type { Env } from "../env";
import { systemClock } from "../lib/clock";
import { randomSecret, sha256Hex } from "../lib/crypto";
import { AppError } from "../lib/errors";
import { newId } from "../lib/ids";
import { parseJsonBody, requireUuidParam } from "./request-body";

const MS_PER_HOUR = 60 * 60 * 1000;

/** Enrollment token management (brief §7.2). The plaintext is returned once, at creation. */
export const enrollmentTokenRoutes = new Hono<{ Bindings: Env; Variables: TechnicianVariables }>()
  .get("/enrollment-tokens", requireTechnician, async (c) =>
    c.json({ tokens: await enrollmentTokensRepo(c.env.DB).list(systemClock()) }),
  )
  .post("/enrollment-tokens", requireTechnician, async (c) => {
    const request = await parseJsonBody(c, createEnrollmentTokenRequestSchema);
    const now = systemClock();
    const plaintext = randomSecret();
    const token = {
      id: newId(),
      tokenHash: await sha256Hex(plaintext),
      label: request.label,
      maxUses: request.maxUses,
      expiresAt: now + request.expiresInHours * MS_PER_HOUR,
      createdBy: c.var.technician.email,
      createdAt: now,
    };
    await enrollmentTokensRepo(c.env.DB).insert(token);
    await auditRepo(c.env.DB).record({
      actor: c.var.technician.email,
      action: AUDIT_ACTIONS.enrollmentTokenCreated,
      targetType: "enrollment_token",
      targetId: token.id,
      at: now,
      details: { label: token.label, maxUses: token.maxUses, expiresAt: token.expiresAt },
    });
    const summary: EnrollmentTokenSummary = {
      id: token.id,
      label: token.label,
      maxUses: token.maxUses,
      uses: 0,
      expiresAt: token.expiresAt,
      createdBy: token.createdBy,
      createdAt: now,
      revokedAt: null,
      status: tokenStatus(
        { revokedAt: null, expiresAt: token.expiresAt, uses: 0, maxUses: token.maxUses },
        now,
      ),
    };
    const response: CreateEnrollmentTokenResponse = { token: summary, plaintext };
    return c.json(response, 201);
  })
  .delete("/enrollment-tokens/:id", requireTechnician, async (c) => {
    const id = requireUuidParam(c.req.param("id"), "enrollment_token_not_found");
    const now = systemClock();
    const tokens = enrollmentTokensRepo(c.env.DB);
    if (!(await tokens.revoke(id, now))) {
      if ((await tokens.findById(id, now)) === null) {
        throw new AppError("enrollment_token_not_found", 404, "No enrollment token with that id.");
      }
      return c.body(null, 204);
    }
    await auditRepo(c.env.DB).record({
      actor: c.var.technician.email,
      action: AUDIT_ACTIONS.enrollmentTokenRevoked,
      targetType: "enrollment_token",
      targetId: id,
      at: now,
    });
    return c.body(null, 204);
  });
