import { apiErrorBodySchema } from "@ctrlsmart/protocol";

/** Where the dashboard posts a token to download an installer named with it (ADR-0011). */
export const INSTALLER_DOWNLOAD_PATH = "/api/agent-installer/download";

const SESSION_EXPIRED =
  "Your session has expired. Reload the page to sign in again, then create a new token.";
const DOWNLOAD_FAILED = "The installer could not be downloaded.";

/**
 * What went wrong, judging by the page the download form's hidden frame loaded. A successful
 * download never loads a page there; an error response does, as the API's JSON error body.
 *
 * @param pageText The loaded page's text, or null when the frame cannot be read because it ended
 *   up on another origin: Cloudflare Access's sign-in page after the session expired.
 * @returns A message for the technician, or null for the frame's initial blank page.
 */
export function installerDownloadProblem(pageText: string | null): string | null {
  if (pageText === null) {
    return SESSION_EXPIRED;
  }
  if (pageText.trim() === "") {
    return null;
  }
  let body: unknown;
  try {
    body = JSON.parse(pageText);
  } catch {
    return DOWNLOAD_FAILED;
  }
  const parsed = apiErrorBodySchema.safeParse(body);
  return parsed.success ? parsed.data.error.message : DOWNLOAD_FAILED;
}
