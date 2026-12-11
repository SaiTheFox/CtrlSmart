import {
  AGENT_INSTALLER_FILE_NAME_PATTERN,
  type AgentInstallerResponse,
  agentInstallerDownloadRequestSchema,
} from "@ctrlsmart/protocol";
import { Hono } from "hono";
import { requireTechnician, type TechnicianVariables } from "../auth/technician";
import { fileNameWithToken, latestInstaller } from "../core/installers/latest-installer";
import { AUDIT_ACTIONS, auditRepo } from "../db/audit-repo";
import { enrollmentTokensRepo } from "../db/enrollment-tokens-repo";
import type { Env } from "../env";
import { systemClock } from "../lib/clock";
import { sha256Hex } from "../lib/crypto";
import { AppError } from "../lib/errors";
import { installersBucket } from "../storage/installers-bucket";
import { parseFormBody, requireSameOrigin } from "./request-body";

const MSI_CONTENT_TYPE = "application/x-msi";

/**
 * The agent MSI downloads (ADR-0010, ADR-0011). Technicians only: an MSI alone cannot enroll a
 * machine, but one named with a token can, and there is no reason to publish either.
 */
export const agentInstallerRoutes = new Hono<{ Bindings: Env; Variables: TechnicianVariables }>()
  .get("/agent-installer", requireTechnician, async (c) => {
    const files = await installersBucket(c.env.INSTALLERS).listAgentFiles();
    const response: AgentInstallerResponse = { installer: latestInstaller(files) };
    return c.json(response);
  })
  .get("/agent-installer/:fileName", requireTechnician, async (c) => {
    const fileName = c.req.param("fileName");
    const file = AGENT_INSTALLER_FILE_NAME_PATTERN.test(fileName)
      ? await installersBucket(c.env.INSTALLERS).getAgentFile(fileName)
      : null;
    if (file === null) {
      throw new AppError("installer_not_found", 404, "No agent installer with that name.");
    }
    return msiResponse(file, fileName, "private, no-cache");
  })
  // A form post rather than a link, so the token stays out of URLs, history and logs.
  .post("/agent-installer/download", requireTechnician, async (c) => {
    requireSameOrigin(c);
    const { token } = await parseFormBody(c, agentInstallerDownloadRequestSchema);
    const now = systemClock();
    const tokenId = await enrollmentTokensRepo(c.env.DB).findUsableId(await sha256Hex(token), now);
    if (tokenId === null) {
      throw new AppError(
        "enrollment_token_invalid",
        400,
        "The enrollment token is revoked, expired or used up. Create a new one.",
      );
    }
    const bucket = installersBucket(c.env.INSTALLERS);
    const installer = latestInstaller(await bucket.listAgentFiles());
    const file = installer === null ? null : await bucket.getAgentFile(installer.fileName);
    if (installer === null || file === null) {
      throw new AppError("installer_not_found", 404, "No agent installer has been uploaded.");
    }
    await auditRepo(c.env.DB).record({
      actor: c.var.technician.email,
      action: AUDIT_ACTIONS.agentInstallerDownloaded,
      targetType: "enrollment_token",
      targetId: tokenId,
      at: now,
      details: { version: installer.version },
    });
    // The name carries a credential: never cache it anywhere.
    return msiResponse(file, fileNameWithToken(installer, token), "no-store");
  });

/** Streams an MSI as a download. `downloadName` must already be a safe file name. */
function msiResponse(file: R2ObjectBody, downloadName: string, cacheControl: string): Response {
  return new Response(file.body, {
    headers: {
      "Content-Type": MSI_CONTENT_TYPE,
      "Content-Length": String(file.size),
      "Content-Disposition": `attachment; filename="${downloadName}"`,
      "Cache-Control": cacheControl,
      ETag: file.httpEtag,
      "X-Content-Type-Options": "nosniff",
    },
  });
}
