/**
 * The agent API URL for a dashboard origin: production serves the dashboard on
 * `app.<domain>` and agents on `agent.<domain>` (brief §7.1); locally one Worker
 * serves both on the same origin.
 */
export function agentServerUrl(dashboard: { protocol: string; host: string }): string {
  const host = dashboard.host.startsWith("app.")
    ? `agent.${dashboard.host.slice(4)}`
    : dashboard.host;
  return `${dashboard.protocol}//${host}`;
}

/** The elevated PowerShell command that installs and enrolls a dev agent (docs/runbooks/agent-dev-install.md). */
export function installCommand(serverUrl: string, token: string): string {
  return `powershell -ExecutionPolicy Bypass -File .\\apps\\agent\\scripts\\install-dev.ps1 -ServerUrl ${serverUrl} -EnrollmentToken ${token}`;
}
