import {
  AGENT_INSTALLER_FILE_NAME_PATTERN,
  type AgentInstallerResponse,
} from "@ctrlsmart/protocol";
import { Hono } from "hono";
import { requireTechnician, type TechnicianVariables } from "../auth/technician";
import { latestInstaller } from "../core/installers/latest-installer";
import type { Env } from "../env";
import { AppError } from "../lib/errors";
import { installersBucket } from "../storage/installers-bucket";

const MSI_CONTENT_TYPE = "application/x-msi";

/**
 * The agent MSI download (ADR-0010). Technicians only: the MSI is useless without an
 * enrollment token, but there is no reason to publish it.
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
    return new Response(file.body, {
      headers: {
        "Content-Type": MSI_CONTENT_TYPE,
        "Content-Length": String(file.size),
        // The name passed the pattern above, so it needs no escaping.
        "Content-Disposition": `attachment; filename="${fileName}"`,
        "Cache-Control": "private, no-cache",
        ETag: file.httpEtag,
        "X-Content-Type-Options": "nosniff",
      },
    });
  });
