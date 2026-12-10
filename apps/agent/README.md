# CtrlSmart Agent

The Windows agent, in C# on .NET 10. Two processes (ADR-0004):

- **CtrlSmart.Agent.Service**: Windows service, LocalSystem, Session 0. Always on. Enrollment, the server connection, and supervising the desktop helper.
- **CtrlSmart.Agent.Desktop**: launched by the service into the user's session (as SYSTEM) for each remote session. Capture, encoding, WebRTC peer and the on-screen session indicator.

## Build and test

```powershell
dotnet build -warnaserror
```

```powershell
dotnet test
```

Tests use xUnit v3 on Microsoft Testing Platform (enabled in `global.json`). Package versions live only in `Directory.Packages.props`; restores are locked by each project's `packages.lock.json`.

Run against a local Worker without installing anything (`--dev-data-dir` keeps config, credentials and logs in that folder, readable only by you; Ctrl+C stops it):

```powershell
dotnet run --project src/CtrlSmart.Agent.Service -- enroll --server-url http://localhost:8787 --token <token> --dev-data-dir .\.dev-agent
```

```powershell
dotnet run --project src/CtrlSmart.Agent.Service -- --dev-data-dir .\.dev-agent
```

Install as a real service with `scripts/install-dev.ps1`: see [docs/runbooks/agent-dev-install.md](../../docs/runbooks/agent-dev-install.md). Use a test machine: Defender/SmartScreen flag unsigned remote-access binaries.

## Projects

| Project | Responsibility | May reference |
|---|---|---|
| `CtrlSmart.Agent.Protocol` | Message records + System.Text.Json source-gen context, mirroring `packages/protocol` | nothing else |
| `CtrlSmart.Agent.Core` | Data paths, version, logging setup, `agent.json` loading and validation, the credentials model; IPC contracts (M3) | Protocol |
| `CtrlSmart.Agent.Windows` | Protected files (explicit access lists), the DPAPI credential store; CsWin32 wrappers for sessions, tokens and process launch (M3) | Core |
| `CtrlSmart.Agent.Service` | The Windows service host and the `enroll` command: enrollment, server connection (reconnect, heartbeat), message dispatch | Core, Windows, Protocol |
| `CtrlSmart.Agent.Desktop` | The per-session helper (no behaviour until M3) | Core, Windows, Protocol |
| `tests/*` | xUnit tests. `Protocol.Tests` reads `packages/protocol/fixtures/*.json` | the project under test |

`spikes/` (M1) holds throwaway experiments that `src/` never references. `scripts/` holds the dev install scripts. Publishing writes to `artifacts/` (gitignored).

## Files on the endpoint

| What | Where |
|---|---|
| Binaries | `C:\Program Files\CtrlSmart\Agent\` |
| Config | `C:\ProgramData\CtrlSmart\agent.json`: `serverUrl`, optional `logLevel`. SYSTEM + Administrators. |
| Device credentials | `C:\ProgramData\CtrlSmart\credentials.bin`: SYSTEM-only access list + DPAPI LocalMachine (ADR-0007) |
| Logs | `C:\ProgramData\CtrlSmart\logs\service-yyyyMMdd.log` (JSON lines, daily, 7 days kept, 10 MB cap per file) |

## Known limitations of the first objective

- Primary monitor only.
- Console session only (no RDP sessions).
- Requires a signed-in user. No login screen, no UAC prompts.
- View only. No input.
- STUN only. Fails behind symmetric NAT or strict firewalls until TURN arrives in M5.
