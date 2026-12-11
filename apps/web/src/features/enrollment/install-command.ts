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

/**
 * The command that installs the agent MSI and enrolls the machine, run elevated in the folder
 * the MSI was downloaded to (docs/runbooks/agent-installer.md). The file name and the
 * base64url token never need quoting.
 */
export function msiInstallCommand(fileName: string, serverUrl: string, token: string): string {
  return `msiexec /i ${fileName} SERVERURL=${serverUrl} ENROLLMENTTOKEN=${token}`;
}

/** The elevated PowerShell command that installs and enrolls a dev agent (docs/runbooks/agent-dev-install.md). */
export function installCommand(serverUrl: string, token: string): string {
  return `powershell -ExecutionPolicy Bypass -File .\\apps\\agent\\scripts\\install-dev.ps1 -ServerUrl ${serverUrl} -EnrollmentToken ${token}`;
}
