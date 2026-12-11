import { agentInstallerResponseSchema } from "@ctrlsmart/protocol";
import { useQuery } from "@tanstack/react-query";
import { apiRequest } from "../../shared/api/api-client";

export const AGENT_INSTALLER_QUERY_KEY = ["agent-installer"] as const;

/** The newest uploaded agent MSI, or null when there is none yet (ADR-0010). */
export function useAgentInstaller() {
  return useQuery({
    queryKey: AGENT_INSTALLER_QUERY_KEY,
    queryFn: async () =>
      (await apiRequest("/api/agent-installer", agentInstallerResponseSchema)).installer,
  });
}

/** Where the browser downloads an installer from (same origin, so Access lets it through). */
export function installerDownloadPath(fileName: string): string {
  return `/api/agent-installer/${encodeURIComponent(fileName)}`;
}
