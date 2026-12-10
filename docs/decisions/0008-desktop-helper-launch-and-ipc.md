# ADR-0008: Desktop helper launch and service–helper IPC

- **Status:** Accepted
- **Date:** 2026-12-10

## Context
ADR-0004 fixed the process model: a Session 0 service, and a per-session desktop helper that it launches into the user's session as SYSTEM and talks to over a per-session named pipe with a SYSTEM-only ACL. M3 needs the details: how the helper is started and supervised, what crosses the pipe and in which order, how every failure reaches the viewer as exactly one protocol message, how a developer runs it without installing a service, and one new package.

The helper runs as SYSTEM on the user's desktop, so the pipe and the launch are the agent's most sensitive local surface: a standard user on the machine must not be able to impersonate either end.

## Decision

**Launch** (`WindowsHelperLauncher`; native code in `CtrlSmart.Agent.Windows`: `ConsoleSession`, `ProcessLauncher`, `KillOnCloseJob`)
- Target: the active console session (`WTSGetActiveConsoleSessionId`), and only when a user is signed in there (`WTSUserName` not empty). Otherwise the request is rejected with `no_interactive_session`.
- The service duplicates its own SYSTEM token, sets the token's session id to the target session, and starts the helper with `CreateProcessAsUser` on `winsta0\default`.
- The process starts **suspended**, is put into a **kill-on-close job object**, and only then resumes. If the service exits or crashes, Windows kills the helper, so it can never be orphaned.
- The command line holds only the pipe name, the session id and the log directory. The technician's name and email arrive over the pipe, because any local user can read a process's command line.

**Pipe** (`HelperPipe` in the service, `ServicePipe` in the helper)
- Name: `ctrlsmart-<sessionId>-<random GUID>`. One instance, created with `FirstPipeInstance`, so creation fails if someone already holds the name, and with an ACL that grants SYSTEM only.
- When the helper connects, the service checks `GetNamedPipeClientProcessId` against the PID it launched. Any other client fails the session with `helper_failed`.
- The helper connects with `PipeOptions.CurrentUserOnly`. This verifies that the pipe's owner is the helper's own account (SYSTEM), so a user process cannot pose as the service.
- Framing: a 4-byte little-endian length, then the UTF-8 JSON of a normal protocol envelope. Frames are capped at 1 MiB. A bad length or a truncated header ends the session.

**Messages and order** (`HelperSession` in the service, `ScreenSession` in the helper)
1. Service → helper: the `session.request` it received from the server.
2. Helper → service, first: `ipc.ready { display { width, height } }`. This means capture, encoder and peer are ready, and gives the size of the video it will send. The service then sends `session.accepted { display }` to the server. `ipc.ready` exists only on the pipe and is never sent to the server; it is defined in `CtrlSmart.Agent.Core/Ipc`, not in `packages/protocol`.
3. After that, the helper may send only `signal.offer`, `signal.ice` and `session.end` carrying the session's id. Anything else is dropped and logged. The service forwards `signal.answer`, `signal.ice` and `session.end` to the helper.
4. **Exactly one terminal message per session reaches the server**: `session.rejected` before acceptance, or `session.end` after it. The service sends it however the helper ends (clean exit, crash, broken pipe, timeout).

**Timeouts**

| What | Limit | Where |
|---|---|---|
| Helper connects to the pipe | 10 s | `WindowsHelperLauncher.ConnectTimeout`, `ServicePipe` |
| Helper sends `ipc.ready` | 10 s | `HelperSession.ReadyTimeout` |
| Helper receives `session.request` | 10 s | `SessionTimeouts.Request` |
| WebRTC connects after the offer | 30 s | `SessionTimeouts.Connect` → `session.end { timeout }` |
| Helper exits after the pipe closes | 10 s, then killed | `HelperConnection.ExitGracePeriod` |

One session per device: the service rejects a second `session.request` with `busy` while one is active (the DeviceHub enforces the same rule).

**On-screen indicator.** For the whole session the helper shows a topmost window: "*name* (*email*) is viewing this screen". The window is excluded from capture (`WDA_EXCLUDEFROMCAPTURE`), so the viewer does not see it. While it is shown, the window's thread keeps the display on (`SetThreadExecutionState`).

**Development mode.** `--helper-path <exe>` is accepted only together with `--dev-data-dir`. In that mode the service is not SYSTEM, so the helper is started with `CreateProcess` in the developer's own session (same job object), and the pipe ACL grants the current user instead of SYSTEM. The SYSTEM launch path is exercised only by a real service install.

**New dependency (brief §11.9):** `Serilog.Extensions.Logging` 10.0.0 (Apache-2.0, from the Serilog project). The helper is a short-lived process with one job, so it does not use the generic host. This package connects its Serilog log file to the `ILogger` that the shared code uses. It is already in the service's dependency graph, through `Serilog.Extensions.Hosting`.

## Alternatives considered
- **Anonymous pipes with inherited handles** instead of a named pipe: there would be no name to squat, but they are one-way (two pairs needed) and have no real async I/O in .NET. The named pipe's `FirstPipeInstance`, SYSTEM-only ACL and client PID check close the same gaps.
- **Technician identity on the command line:** visible to every local user. Rejected.
- **gRPC or protobuf over the pipe:** new dependencies and a second schema language for a handful of messages that the protocol envelope already describes.
- **Accepting the session as soon as the helper process starts:** the viewer would wait on a black screen if capture or the encoder then failed. Waiting for `ipc.ready` turns those failures into an immediate `helper_failed`.

## Consequences
- Helper failures map onto existing protocol reasons. No user signed in gives `no_interactive_session`. Launch, pipe, `ipc.ready` or encoder failures (including Windows N editions without Media Foundation) give `helper_failed`.
- The service still never touches video. It relays a few small signaling messages and supervises the process.
- `ipc.ready` is an internal message, documented in `docs/protocol.md` under "Service ⇄ helper pipe". Changing it needs only the C# side, because the server never sees it.
- Testing the SYSTEM launch needs an installed service on a machine with a signed-in user (runbook `agent-dev-install.md`). Unit tests cover the coordinator, the framing, the command line, the pipe ACL and launching a process into a job.
