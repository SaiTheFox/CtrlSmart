# Runbook: build, publish and install the agent MSI

The MSI installs the agent as the `CtrlSmartAgent` service, enrolls the machine and starts the service (ADR-0010). The dashboard's **Enrollment** page offers it for download once one has been uploaded. Downloaded next to a new token, the file carries that token in its name and the server URL is built in, so running it is all a machine needs (ADR-0011).

Unsigned remote-access software is flagged by Defender and SmartScreen. Until you sign releases (step 2), install on test machines.

## 1. Create the installers bucket (once)

The Worker serves MSIs from an R2 bucket. Enable R2 on the Cloudflare account (dashboard → **R2**), then, from the repository root:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler r2 bucket create ctrlsmart-installers
```

Do this before deploying a Worker that has the `INSTALLERS` binding: the deploy fails if the bucket does not exist.

## 2. Build

On a Windows machine with the .NET 10 SDK, from the repository root (no elevation needed):

```powershell
powershell -ExecutionPolicy Bypass -File .\apps\agent\scripts\build-msi.ps1 -ServerUrl https://agent.ctrlsmart.com -AcceptWixEula
```

It publishes both executables, builds `apps\agent\installer\` with the server URL built in, and writes `apps\agent\artifacts\installer\CtrlSmart.Agent-<version>-x64.msi`. The version is `<Version>` in `apps\agent\Directory.Build.props`. Raise it for every release you hand out; a rebuild with the same version replaces an installed copy, but machines cannot tell the two builds apart.

`-AcceptWixEula` accepts the WiX v7 Open Source Maintenance Fee EULA for that build. Pass it only if you, the repository owner, have read and accepted it. Instead, you can accept it once for your user on this machine with `wix eula accept wix7` (the `wix` tool: `dotnet tool install --global wix`). Without either, the build stops with `WIX7015`.

### Signing

Pass one of these to sign both executables and the MSI. The script checks every signature and stops if one is missing.

| Certificate | Parameters |
|---|---|
| In your certificate store, or on a hardware token (OV) | `-CertificateThumbprint <SHA-1 thumbprint>` |
| Azure Trusted Signing | `-TrustedSigningMetadata <metadata.json> -TrustedSigningDlib <path to Azure.CodeSigning.Dlib.dll>`, signed in to Azure (for example `az login`) |

Timestamps come from DigiCert (certificates) or Microsoft (Trusted Signing); `-TimestampUrl` overrides that. Signing needs `signtool.exe` from the Windows SDK (Signing Tools for Desktop Apps). Without a certificate the script warns and builds unsigned.

## 3. Test it

On a test machine (not one you depend on), check each step before uploading:

| Step | How | Expect |
|---|---|---|
| Install by running the download | Create a one-use token, press **Download installer**, double-click the file and accept the UAC prompt | The device shows online on **Devices** |
| Install from the command line | `msiexec /i CtrlSmart.Agent-<version>-x64.msi ENROLLMENTTOKEN=<token> /l*v install.log` (elevated) | Online; `install.log` contains no token |
| Reinstall without token | `msiexec /i CtrlSmart.Agent-<version>-x64.msi` | Completes; same device, still online |
| Uninstall | `msiexec /x CtrlSmart.Agent-<version>-x64.msi` | Service and `C:\Program Files\CtrlSmart\Agent` gone; `C:\ProgramData\CtrlSmart` kept |
| Bad token | Install with a revoked token | Fails and rolls back; `C:\ProgramData\CtrlSmart\logs\enroll-*.log` says why |
| Ctrl+Alt+Del policy | `reg query HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System /v SoftwareSASGeneration` after install | `0x3` (unless it was already set to something else, which is kept) |
| Toolbar commands | Connect, **Take control**, then press **Ctrl+Alt+Del**; sign in to UAC or unlock the screen through the viewer; then **Power → Restart** | The security screen, UAC and lock screen show and accept input; the machine restarts with CtrlSmart's message; `session.command_sent` rows in `audit_events` |

## 4. Upload

`build-msi.ps1` prints the command. From the repository root:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler r2 object put ctrlsmart-installers/agent/CtrlSmart.Agent-<version>-x64.msi --file "apps\agent\artifacts\installer\CtrlSmart.Agent-<version>-x64.msi" --content-type application/x-msi --remote
```

The dashboard offers the highest version in the bucket. Old versions stay downloadable by name until you delete them (`wrangler r2 object delete ctrlsmart-installers/agent/<file> --remote`).

## 5. Install on a machine

### By running the download

1. On the dashboard, open **Enrollment** and create a token. For one machine, 1 machine and a few hours is plenty.
2. Press **Download installer** in the new token's panel. The file is `CtrlSmart.Agent-<version>-x64_<token>.msi`.
3. Copy it to the machine, double-click it and accept the UAC prompt. Keep the file name as it is: the token is in it. A " (1)" the browser added is fine.
4. Once the machine shows up on **Devices**, delete the file. Until the token is used up, expired or revoked, the file can enroll machines. Windows also keeps its name in the Installer registry and the Application event log (ADR-0011).

One installer for several machines works the same way with a token for that many machines. Revoke the token when the rollout is done.

### From the command line or a deployment tool

Use **Download without a token** at the top of the page, then, elevated, in the folder with the MSI:

```powershell
msiexec /i CtrlSmart.Agent-<version>-x64.msi ENROLLMENTTOKEN=<token>
```

The new token's panel shows this command filled in. Add `/qn` for no UI, and `/l*v install.log` for a log. `SERVERURL=<agent URL>` overrides the built-in one. The token is hidden in MSI logs, but typed into PowerShell it also lands in PowerShell's history file; Command Prompt keeps no history file. Use this way, not a token-named file, wherever install logs are kept: verbose logs show the package's path.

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
| "This machine is not enrolled" before anything installs | No token and no existing enrollment. Download the installer again from a new token's panel (a renamed file loses its token), or pass `ENROLLMENTTOKEN` |
| "This installer has no server URL built in" | The MSI was built by hand without `-ServerUrl`: pass `SERVERURL`, or rebuild with `build-msi.ps1` |
| Install fails with error 1722 or exit code 1603 near the end | Enrollment failed: read `C:\ProgramData\CtrlSmart\logs\enroll-*.log` (expired, revoked or used-up token; server unreachable; "No enrollment token" when the file name was changed to something that only looks like one) |
| **Download installer** says the token is revoked, expired or used up | Create a new token; the old one cannot enroll anything |
| `WIX7015` while building | The WiX v7 EULA has not been accepted on this machine (step 2) |
| Installed, device offline | `C:\ProgramData\CtrlSmart\logs\service-*.log` |
| **Ctrl+Alt+Del** does nothing | `SoftwareSASGeneration` is 0 or 2 (set by an administrator or Group Policy, so the MSI left it). Set it to 1 or 3, or ask whoever owns the policy |
| Power actions or Ctrl+Alt+Del do nothing, no error | Control was off, or the command failed on the agent: `C:\ProgramData\CtrlSmart\logs\service-*.log` |
| Download link missing on the dashboard | Nothing uploaded yet, or the file name does not match `CtrlSmart.Agent-<x.y.z>-x64.msi` |
