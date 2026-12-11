# Runbook: build, publish and install the agent MSI

The MSI installs the agent as the `CtrlSmartAgent` service, enrolls the machine and starts the service (ADR-0010). The dashboard's **Enrollment** page offers it for download once one has been uploaded.

Unsigned remote-access software is flagged by Defender and SmartScreen. Until code signing lands (ADR-0010), install on test machines.

## 1. Create the installers bucket (once)

The Worker serves MSIs from an R2 bucket. Enable R2 on the Cloudflare account (dashboard → **R2**), then, from the repository root:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler r2 bucket create ctrlsmart-installers
```

Do this before deploying a Worker that has the `INSTALLERS` binding: the deploy fails if the bucket does not exist.

## 2. Build

On a Windows machine with the .NET 10 SDK, from the repository root (no elevation needed):

```powershell
powershell -ExecutionPolicy Bypass -File .\apps\agent\scripts\build-msi.ps1
```

It publishes both executables, builds `apps\agent\installer\`, and writes `apps\agent\artifacts\installer\CtrlSmart.Agent-<version>-x64.msi`. The version is `<Version>` in `apps\agent\Directory.Build.props`. Raise it for every release you hand out; a rebuild with the same version replaces an installed copy, but machines cannot tell the two builds apart.

## 3. Test it

On a test machine (not one you depend on), check each step before uploading:

| Step | Command (elevated) | Expect |
|---|---|---|
| Install | `msiexec /i CtrlSmart.Agent-<version>-x64.msi SERVERURL=https://agent.ctrlsmart.com ENROLLMENTTOKEN=<token> /l*v install.log` | The device shows online on **Devices**; `install.log` contains no token |
| Reinstall without token | `msiexec /i CtrlSmart.Agent-<version>-x64.msi` | Completes; same device, still online |
| Uninstall | `msiexec /x CtrlSmart.Agent-<version>-x64.msi` | Service and `C:\Program Files\CtrlSmart\Agent` gone; `C:\ProgramData\CtrlSmart` kept |
| Bad token | Install with a revoked token | Fails and rolls back; `C:\ProgramData\CtrlSmart\logs\enroll-*.log` says why |

## 4. Upload

`build-msi.ps1` prints the command. From the repository root:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler r2 object put ctrlsmart-installers/agent/CtrlSmart.Agent-<version>-x64.msi --file "apps\agent\artifacts\installer\CtrlSmart.Agent-<version>-x64.msi" --content-type application/x-msi --remote
```

The dashboard offers the highest version in the bucket. Old versions stay downloadable by name until you delete them (`wrangler r2 object delete ctrlsmart-installers/agent/<file> --remote`).

## 5. Install on a machine

1. On the dashboard, open **Enrollment** and press **Download** next to the agent installer. Copy the MSI to the machine.
2. Create a token. The panel shows the install command with the token and the server URL filled in.
3. On the machine, open an **elevated** Command Prompt or PowerShell in the folder with the MSI and run the command:

```powershell
msiexec /i CtrlSmart.Agent-<version>-x64.msi SERVERURL=https://agent.ctrlsmart.com ENROLLMENTTOKEN=<token>
```

Add `/qn` for no UI (deployment tools), and `/l*v install.log` for a log. The token is hidden in MSI logs, but typed into PowerShell it also lands in PowerShell's history file; Command Prompt keeps no history file.

Exit codes: `0` installed, `3010` installed but a restart is needed, `1603` failed (see the log, then the enroll log), `1602` cancelled.

## Upgrade

Run the newer MSI without a token: `msiexec /i CtrlSmart.Agent-<newer>-x64.msi`. It replaces the old version, keeps the enrollment and restarts the service. The device is offline for a few seconds.

## Move a machine from install-dev.ps1 to the MSI

The script's service and the MSI's service have the same name, so remove the script's install first, keeping the enrollment:

```powershell
powershell -ExecutionPolicy Bypass -File .\apps\agent\scripts\uninstall-dev.ps1
```

Then install the MSI without a token: `msiexec /i CtrlSmart.Agent-<version>-x64.msi`. The agent reconnects as the same device.

## Uninstall

**Settings → Apps → CtrlSmart Agent → Uninstall**, or `msiexec /x CtrlSmart.Agent-<version>-x64.msi`. This keeps `C:\ProgramData\CtrlSmart`, so a reinstall reconnects as the same device. To remove the machine for good, delete that folder and revoke the device (set `devices.revoked_at` in D1 until the dashboard has a button).

## Troubleshooting

| Symptom | Cause |
|---|---|
| "This machine is not enrolled" before anything installs | No token and no existing enrollment: pass `ENROLLMENTTOKEN` and `SERVERURL` |
| Install fails with error 1722 or exit code 1603 near the end | Enrollment failed: read `C:\ProgramData\CtrlSmart\logs\enroll-*.log` (expired, revoked or used-up token; server unreachable) |
| Installed, device offline | `C:\ProgramData\CtrlSmart\logs\service-*.log` |
| Download link missing on the dashboard | Nothing uploaded yet, or the file name does not match `CtrlSmart.Agent-<x.y.z>-x64.msi` |
