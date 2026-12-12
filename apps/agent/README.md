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

To view the screen as well, build once so the helper exists, and tell the service where it is (installed, it sits next to the service):

```powershell
dotnet build; dotnet run --project src/CtrlSmart.Agent.Service -- --dev-data-dir .\.dev-agent --helper-path src\CtrlSmart.Agent.Desktop\bin\Debug\net10.0-windows\CtrlSmart.Agent.Desktop.exe
```

In this mode the helper runs as you, in your own session, and its pipe admits only you (ADR-0008). Then press **View** on the device in the dashboard.

Install as a real service with the MSI, built by `scripts/build-msi.ps1` and downloaded from the dashboard: see [docs/runbooks/agent-installer.md](../../docs/runbooks/agent-installer.md). From a clone of the repository, `scripts/install-dev.ps1` does the same without an MSI: see [docs/runbooks/agent-dev-install.md](../../docs/runbooks/agent-dev-install.md). Use a test machine: Defender/SmartScreen flag unsigned remote-access binaries.

## Projects

| Project | Responsibility | May reference |
|---|---|---|
| `CtrlSmart.Agent.Protocol` | Message records + System.Text.Json source-gen context, mirroring `packages/protocol` | nothing else |
| `CtrlSmart.Agent.Core` | Data paths, version, logging setup, `agent.json` loading and validation, the credentials model; the service ⇄ helper pipe framing, `ipc.ready` and the helper command line | Protocol |
| `CtrlSmart.Agent.Windows` | Protected files (explicit access lists), the DPAPI credential store; CsWin32 wrappers for the console session, launching into a kill-on-close job, the helper pipe, the session indicator window and display wake | Core |
| `CtrlSmart.Agent.Service` | The Windows service host and the `enroll` command: enrollment, server connection (reconnect, heartbeat), message dispatch, and per-session helper launch and supervision (`Sessions/`) | Core, Windows, Protocol |
| `CtrlSmart.Agent.Desktop` | The per-session helper: capture (`Capture/`), NV12 conversion and H.264 encoding (`Video/`), the WebRTC peer (`Transport/`), the frame loop (`Streaming/`), the pipe client (`Ipc/`) and the session flow (`Session/`) | Core, Windows, Protocol |
| `tests/*` | xUnit tests. `Protocol.Tests` reads `packages/protocol/fixtures/*.json` | the project under test |

`scripts/` holds the install scripts and the MSI build (`build-msi.ps1`); `installer/` is the WiX project (ADR-0010, ADR-0011), kept out of the solution. The M1 spike was deleted after M3; it is in the history at commit 045d3c3. Publishing writes to `artifacts/` (gitignored).

## Files on the endpoint

| What | Where |
|---|---|
| Binaries | `C:\Program Files\CtrlSmart\Agent\` |
| Config | `C:\ProgramData\CtrlSmart\agent.json`: `serverUrl`, optional `logLevel`. SYSTEM + Administrators. |
| Device credentials | `C:\ProgramData\CtrlSmart\credentials.bin`: SYSTEM-only access list + DPAPI LocalMachine (ADR-0007) |
| Logs | `C:\ProgramData\CtrlSmart\logs\`: `service-yyyyMMdd.log`, and `desktop-yyyyMMdd.log` from the helper (JSON lines, daily, 7 days kept, 10 MB cap per file). The helper logs every 10 s how many images changed and the fps and bitrate it sent. |

## Known limitations

- Primary monitor only.
- Console session only (no RDP sessions).
- Requires a signed-in user: a session cannot start at the sign-in screen with nobody signed in. Once a user is signed in, the installed agent shows and controls the Ctrl+Alt+Del screen, UAC prompts and the lock screen (ADR-0012).
- In dev mode the helper runs as you, so it stays on your normal desktop, Windows blocks input to elevated windows (ADR-0009), and the toolbar's Ctrl+Alt+Del, Sign out, Restart and Shut down are only logged. **Lock is real**: it locks your PC.
- STUN only. Fails behind symmetric NAT or strict firewalls until TURN arrives in M5.
- The remote mouse pointer is not drawn: Desktop Duplication frames do not include it (ADR-0006).
- Displays larger than 1920×1080 are scaled down to fit it.
- Windows "N" editions need the Media Feature Pack (Media Foundation), or sessions fail with `helper_failed`.
