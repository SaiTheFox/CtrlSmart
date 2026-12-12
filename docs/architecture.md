# Architecture

Living document. It started as a copy of §3 of `docs/project-brief.md` and must be updated in the same PR as any architectural change. Decisions behind it are in `docs/decisions/`.

## System overview

```
┌──────────────────────┐        HTTPS / WSS         ┌──────────────────────────────────────────┐
│  Technician browser  │ ─────────────────────────▶ │  Cloudflare (app.<domain>)               │
│  (React dashboard)   │                            │  ┌─────────────┐   ┌──────────────────┐  │
└──────────┬───────────┘                            │  │   Worker    │──▶│ DeviceHub DO     │  │
           │                                        │  │ (Hono API + │   │ (one per device) │  │
           │                                        │  │  static UI) │   └────────┬─────────┘  │
           │                                        │  └──────┬──────┘            │            │
           │                                        │         ▼                   │            │
           │                                        │      ┌─────┐                │            │
           │                                        │      │ D1  │◀───────────────┘            │
           │                                        │      └─────┘                             │
           │                                        └───────────────────▲──────────────────────┘
           │                                                            │ WSS (agent.<domain>)
           │                                              ┌─────────────┴──────────────┐
           │                                              │  Endpoint (Windows)        │
           │       WebRTC media (P2P, DTLS-SRTP)          │  ┌──────────────────────┐  │
           └─────────────────────────────────────────────▶│  │ CtrlSmart.Agent      │  │
                     (STUN for NAT traversal;             │  │ .Service (SYSTEM,    │  │
                      TURN fallback in M5)                │  │  Session 0)          │  │
                                                          │  └─────────┬────────────┘  │
                                                          │            │ named pipe     │
                                                          │  ┌─────────▼────────────┐  │
                                                          │  │ CtrlSmart.Agent      │  │
                                                          │  │ .Desktop (SYSTEM,    │  │
                                                          │  │  user session)       │  │
                                                          │  └──────────────────────┘  │
                                                          └────────────────────────────┘
```

| Component | Runs where | Responsibility |
|---|---|---|
| **Web dashboard** (`apps/web`) | Browser, served as static assets by the Worker | Device list, viewer, enrollment token management |
| **Worker** (`apps/server`) | Cloudflare edge | HTTP API, auth, routes WebSockets to the right Durable Object |
| **DeviceHub DO** (`apps/server`) | Cloudflare, one instance per device | Holds the agent's WebSocket, tracks presence, relays signaling between viewer and agent |
| **D1** | Cloudflare | Devices, enrollment tokens, remote sessions, audit events |
| **Agent Service** (`apps/agent`) | Endpoint, Windows service as LocalSystem in Session 0 | Enrollment, persistent server connection, launches and supervises the Desktop helper |
| **Agent Desktop helper** (`apps/agent`) | Endpoint, launched per session into the user's session as SYSTEM | Screen capture, encoding, WebRTC peer, session indicator, remote input (`SendInput`) |

## Key flows

**Enrollment (M2)**
1. A technician creates an enrollment token in the dashboard. The server stores only its SHA-256 hash and returns the plaintext once.
2. The installer runs the MSI downloaded with that token (the token is in its file name, ADR-0011), the MSI with `ENROLLMENTTOKEN=…`, or `install-dev.ps1 -ServerUrl … -EnrollmentToken …`. The MSI runs `enroll` as SYSTEM before starting the service.
3. The service calls `POST /agent/v1/enroll` with the token and its basic identity.
4. The server validates the token (not expired, not revoked, under its max uses), creates a `devices` row and generates a 32-byte random device secret. It stores the secret's hash and returns `{ deviceId, deviceSecret }`.
5. The agent stores the credentials protected (§8.7) and discards the enrollment token.

**Agent connection and presence (M2)**
1. The service opens `wss://agent.<domain>/agent/v1/connect` with `Authorization: Bearer <deviceId>.<deviceSecret>`.
2. The Worker verifies the secret against D1, then forwards the upgrade to `DeviceHub` (`idFromName(deviceId)`).
3. The DO accepts the socket with the hibernation API and tags it `agent`.
4. The agent sends `agent.hello`. The DO updates `devices.status = 'online'` and `last_seen_at` and replies `server.welcome`.
5. Heartbeat: the agent sends the literal text `ping` every 30 s. The DO answers with `pong` through `setWebSocketAutoResponse`, which **doesn't wake the DO**.
6. A DO alarm runs every 2 minutes while an agent socket is attached. It checks `getWebSocketAutoResponseTimestamp`. If the last ping is more than 90 s old, it closes the socket and marks the device offline.
7. On `webSocketClose`/`webSocketError`, the DO marks the device offline.

**Starting a screen session (M3)**

```
Browser             Worker (app.)          DeviceHub DO          Agent Service        Desktop helper
   │ POST /api/devices/:id/sessions           │                      │                     │
   │──────────────────▶│ verify Access JWT    │                      │                     │
   │                   │ insert remote_session + audit               │                     │
   │◀──────────────────│ {sessionId, ticket, iceServers}             │                     │
   │ WS /api/devices/:id/signal?ticket=… ────▶│ verify ticket        │                     │
   │                   │                      │── session.request ──▶│                     │
   │                   │                      │                      │── launch helper ───▶│
   │                   │                      │                      │◀── ready (pipe) ────│
   │◀──────────────── session.accepted ───────│◀── session.accepted ─│                     │
   │◀──────────────── signal.offer ───────────│◀── signal.offer ─────│◀── offer ───────────│
   │── signal.answer ────────────────────────▶│── signal.answer ────▶│── answer ──────────▶│
   │◀═════════════ signal.ice (both directions, trickled) ═══════════════════════════════▶│
   │◀════════════════════ WebRTC video (peer-to-peer, DTLS-SRTP) ═════════════════════════│
```

- The **agent is the offerer** because it owns the media. The browser answers.
- Only one active session per device in M3. A second request gets `session.rejected` with reason `busy`.

**Ending a session:** either side sends `session.end`. The DO relays it, sets `remote_sessions.ended_at` and `end_reason`, and closes the viewer socket. The helper exits, and the service kills it if it hasn't exited within 10 s.

## Hostnames

| Hostname | Serves | State |
|---|---|---|
| `app.ctrlsmart.com` | Dashboard, `/api/*`, viewer signaling. Behind Cloudflare Access. | Attached to the Worker in M2 |
| `agent.ctrlsmart.com` | `/agent/v1/*` only. Device auth, not Access. | Attached to the Worker in M2 |
| `ctrlsmart.com` (apex) | Not part of the product yet. Currently a GitHub Pages test page, proxied by Cloudflare. | — |

DNS for `ctrlsmart.com` is already hosted on Cloudflare, so the Worker custom domains and the Access application need no DNS move.

## Implementation status

| Piece | State | Since |
|---|---|---|
| Monorepo, tooling, CI | In place | M0 |
| `packages/protocol`: envelope, all M2–M4 messages and HTTP contracts, fixtures | In place | M0, M2, M4 |
| Worker: Hono app, uniform errors, redacting logger, Access JWT verification, host split, enrollment and session APIs | In place | M0, M2 |
| D1: devices, enrollment tokens, remote sessions (with the input-enabled flag), audit events | In place | M0, M2, M4 |
| DeviceHub: agent socket with hibernation, presence and heartbeat alarm, single-use viewer tickets, one session per device, signaling relay | In place | M2, M3 |
| Dashboard: device list, enrollment tokens, live viewer with stats and the control toggle | In place | M2, M3, M4 |
| Agent service: enrollment, protected credentials, server connection with backoff, helper launch and supervision | In place | M2, M3 |
| Desktop helper: DXGI capture, GPU NV12 conversion and scaling, Media Foundation H.264, SIPSorcery peer, session indicator (click-through) | In place | M3 |
| Remote input: `input` data channel, server-recorded control switch, `SendInput` mouse and scan-code keyboard (ADR-0009) | In place | M4 |
| System and browser shortcuts (Windows key, Alt+Tab, Ctrl+W) to the device in full screen via Keyboard Lock, Chrome and Edge (ADR-0009 amendment) | In place | M5 |
| Viewer toolbar: Ctrl+Alt+Del, key combinations, paste as keystrokes, lock, sign out, restart, shut down; capture and input follow the secure desktop (ADR-0012) | In place | M5 |
| Agent MSI (WiX), enrollment at install, download from R2 on the Enrollment page (ADR-0010) | In place | M5 |
| Installer downloads named with a token, server URL built in, so running the file enrolls (ADR-0011) | In place | M5 |
| Code signing of the agent and the MSI | Built into `build-msi.ps1`; waiting for a certificate (ADR-0011) | M5 |
| Deployed to `app.`/`agent.ctrlsmart.com` | Not yet: see `docs/runbooks/deploy.md` | |
| Screen viewing measured on a 4-core endpoint (ADR-0006) | Not yet | |

## Open questions

1. **Static assets on `agent.ctrlsmart.com`.** `wrangler.jsonc` sends only `/api/*` and `/agent/*` to the Worker first; every other path is served from the asset store without running the Worker (free, and outside the 100k requests/day budget). Because both hostnames route to the same Worker, `agent.ctrlsmart.com/` would also serve the dashboard's static files. They hold no secrets, and the host check refuses `/api/*` on that host, but it contradicts "all other paths return 404" in brief §7.1. Options: accept it (and amend §7.1), route every request through the Worker (costs a request per asset), or serve `agent.` from a separate minimal Worker. Still open after M3; it does not block anything. The owner decides.
