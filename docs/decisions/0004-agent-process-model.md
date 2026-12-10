# ADR-0004: Agent process model

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
The agent must be always on, survive logoff and reboot, and keep a connection to the server. Windows services run in Session 0, which is isolated from users' desktops: a service cannot capture the screen of, or (in M4) inject input into, the user's session.

## Decision
Two processes:
- **CtrlSmart.Agent.Service**: a Windows service running as **LocalSystem in Session 0**. Always on. Owns enrollment, the WSS connection to the server, and the lifecycle of the desktop helper.
- **CtrlSmart.Agent.Desktop**: a per-session helper launched by the service **into the active console session with a SYSTEM token** (`DuplicateTokenEx` + `SetTokenInformation(TokenSessionId)` + `CreateProcessAsUser` on `winsta0\default`). One process per remote session. It captures, encodes, runs the WebRTC peer and shows the session indicator. It has **no direct server connection**.
- They talk over a **per-session named pipe** with a random name and a **SYSTEM-only ACL**, using length-prefixed JSON in the protocol envelope.

## Alternatives considered
- A single process in the user's session (e.g. started at logon): dies on logoff, does not run with no one signed in, and runs with the user's rights, so it cannot reach the secure desktop later (M5).
- Running the helper as the signed-in user rather than SYSTEM: cannot follow the input desktop to UAC prompts and the login screen in M5.

## Consequences
- The service is the only process with network access to the server, which keeps credentials in one place.
- Launch, supervision and cleanup of the helper (timeouts, broken pipes, never an orphan) are now explicit responsibilities with tests.
- Native interop (sessions, tokens, process creation) is concentrated in `CtrlSmart.Agent.Windows`, through CsWin32 and `SafeHandle` owners only.
