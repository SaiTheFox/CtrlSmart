import { z } from "zod";

/**
 * The names agent MSIs are uploaded and served under (ADR-0010): `CtrlSmart.Agent-<version>-x64.msi`,
 * the version being the agent's three-part `<Version>`. The first group captures it.
 */
export const AGENT_INSTALLER_FILE_NAME_PATTERN =
  /^CtrlSmart\.Agent-(\d{1,5}\.\d{1,5}\.\d{1,5})-x64\.msi$/;

/** What the server issues as enrollment tokens (base64url); every one also fits in a file name. */
export const ENROLLMENT_TOKEN_PATTERN = /^[A-Za-z0-9_-]{16,128}$/;

/**
 * `POST /api/agent-installer/download`, a form post: the token to carry in the downloaded file's
 * name, `CtrlSmart.Agent-<version>-x64_<token>.msi`, so running the file enrolls (ADR-0011).
 */
export const agentInstallerDownloadRequestSchema = z.object({
  token: z.string().regex(ENROLLMENT_TOKEN_PATTERN),
});

/** The agent MSI the dashboard offers (`GET /api/agent-installer`). */
export const agentInstallerSchema = z.object({
  fileName: z.string().regex(AGENT_INSTALLER_FILE_NAME_PATTERN),
  version: z.string(),
  sizeBytes: z.number().int().nonnegative(),
  /** Unix epoch milliseconds of the upload. */
  uploadedAt: z.number().int(),
});

/** `installer` is null until an MSI has been uploaded. */
export const agentInstallerResponseSchema = z.object({
  installer: agentInstallerSchema.nullable(),
});

export type AgentInstaller = z.infer<typeof agentInstallerSchema>;
export type AgentInstallerResponse = z.infer<typeof agentInstallerResponseSchema>;
export type AgentInstallerDownloadRequest = z.infer<typeof agentInstallerDownloadRequestSchema>;
