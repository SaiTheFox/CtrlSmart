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

Run the service in console mode (Ctrl+C to stop):

```powershell
dotnet run --project src/CtrlSmart.Agent.Service
```

Installing it as a real service comes with `scripts/install-dev.ps1` in M2. Do that in a test VM: Defender/SmartScreen flag unsigned remote-access binaries.

## Projects

| Project | Responsibility | May reference |
|---|---|---|
| `CtrlSmart.Agent.Protocol` | Message records + System.Text.Json source-gen context, mirroring `packages/protocol` | nothing else |
| `CtrlSmart.Agent.Core` | Paths, version, logging setup; later config, IPC contracts, shared abstractions | Protocol |
| `CtrlSmart.Agent.Windows` | CsWin32/Vortice wrappers: sessions, tokens, process launch, desktops (from M2/M3) | Core |
| `CtrlSmart.Agent.Service` | The Windows service host | Core, Windows, Protocol |
| `CtrlSmart.Agent.Desktop` | The per-session helper (no behaviour until M3) | Core, Windows, Protocol |
| `tests/*` | xUnit tests. `Protocol.Tests` reads `packages/protocol/fixtures/*.json` | the project under test |

`spikes/` (M1) holds throwaway experiments that `src/` never references. `scripts/` (M2) holds the dev install scripts.

## Files on the endpoint

| What | Where |
|---|---|
| Binaries | `C:\Program Files\CtrlSmart\Agent\` |
| Config | `C:\ProgramData\CtrlSmart\agent.json` (M2) |
| Device credentials | `C:\ProgramData\CtrlSmart\credentials.bin`, SYSTEM-only ACL + DPAPI (M2) |
| Logs | `C:\ProgramData\CtrlSmart\logs\service-yyyyMMdd.log` (JSON lines, daily, 7 days kept, 10 MB cap per file) |

## Known limitations of the first objective

- Primary monitor only.
- Console session only (no RDP sessions).
- Requires a signed-in user. No login screen, no UAC prompts.
- View only. No input.
- STUN only. Fails behind symmetric NAT or strict firewalls until TURN arrives in M5.
