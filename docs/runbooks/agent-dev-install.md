# Runbook: install a development agent on a Windows machine

Installs the agent as the `CtrlSmartAgent` service, enrolls it, and starts it (brief §8.8, ADR-0007), built from a clone of the repository. To install without the repository or the .NET SDK, use the MSI instead: [agent-installer.md](agent-installer.md). Use a test machine or VM: Defender and SmartScreen flag unsigned remote-access binaries.

## Prerequisites

- Windows 10 or 11, x64, with an administrator account.
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the script builds the agent from source). Git, to clone the repository.
- A server the machine can reach: production (`https://agent.ctrlsmart.com`) or a local Worker (`http://localhost:8787`, same machine only).

## 1. Create an enrollment token

On the dashboard, open **Enrollment**, create a token (label, how many machines, how many hours), and copy the plaintext. It is shown once.

## 2. Install

In an **elevated** PowerShell, at the repository root:

```powershell
powershell -ExecutionPolicy Bypass -File .\apps\agent\scripts\install-dev.ps1 -ServerUrl https://agent.ctrlsmart.com -EnrollmentToken <token>
```

`-ExecutionPolicy Bypass` applies to this one run; the scripts are not signed. The script publishes both executables (self-contained, single file), copies them to `C:\Program Files\CtrlSmart\Agent`, enrolls, creates the service (automatic start, LocalSystem, restart on crash), and starts it.

The device appears on **Devices** as online within a few seconds.

Re-running the script upgrades the binaries and keeps the enrollment. Add `-Force` to enroll again as a new device.

## 3. Check

| What | How |
|---|---|
| Service state | `Get-Service CtrlSmartAgent` |
| Logs | `C:\ProgramData\CtrlSmart\logs\service-yyyyMMdd.log` (JSON lines; admin only) |
| Offline on stop | `Stop-Service CtrlSmartAgent`: the device shows offline within ~10 s |
| Reconnect | `Start-Service CtrlSmartAgent`, or redeploy the Worker: it reconnects with backoff |
| Viewing | With a user signed in on the machine (not locked), press **View** on the device. The screen appears within a few seconds, and the machine shows "*you* is viewing this screen" at the top until you disconnect. Turn on **Stats** to see fps, bitrate, round trip and whether the path is direct or relayed. |
| Helper log | `C:\ProgramData\CtrlSmart\logs\desktop-yyyyMMdd.log`, one entry every 10 s while a session runs |

If **View** fails with "No one is signed in", sign in on the machine (sessions need a signed-in console user). If it fails with "The agent could not start screen capture", read the helper log, then the service log.

If the log says `re-enrollment required`, the server rejected the device credentials (revoked device, or a database that no longer knows it). Re-run the install script with a new token and `-Force`.

## 4. Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File .\apps\agent\scripts\uninstall-dev.ps1
```

This keeps `C:\ProgramData\CtrlSmart` (config, credentials, logs). Add `-Purge` to delete it too; reinstalling then needs a new token.

## Running without installing (agent development)

From `apps/agent`, with a local Worker running (`pnpm dev` at the repository root):

```powershell
dotnet run --project src/CtrlSmart.Agent.Service -- enroll --server-url http://localhost:8787 --token <token> --dev-data-dir .\.dev-agent
```

```powershell
dotnet run --project src/CtrlSmart.Agent.Service -- --dev-data-dir .\.dev-agent
```

`--dev-data-dir` keeps everything in that folder, readable only by you, and is refused when running as a service. Ctrl+C stops the agent and the device goes offline. To view the screen in this mode, add `--helper-path` (see `apps/agent/README.md`).
