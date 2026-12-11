# CtrlSmart — Project Kickoff Brief

> **Version:** v1.1 · **Created:** 2026-12-09 · **Updated:** 2026-12-09 (§7.1 and §16: domain and repo decided)
> **Save in the repo as:** `docs/project-brief.md`
> **Status:** Source of truth for scope, architecture and engineering standards. When a decision in here changes, write an ADR (`docs/decisions/`) and update this file in the same PR.

---

## 0. How to use this document

**Humans:** sections 1–4 cover what we're building and why. Sections 5–11 cover how. Section 12 is the plan.

**Claude Code (or any AI assistant):**
1. Read this whole document before writing any code.
2. Start at **Milestone M0** (§12). Don't start a milestone until the previous milestone's acceptance criteria pass.
3. In M0, create `CLAUDE.md` exactly as given in §15, and create the docs listed in §14.
4. If something in here is ambiguous or seems wrong, **stop and ask**. Don't guess and don't silently deviate.
5. Never add a dependency, change the protocol, or change the security model without an ADR.

---

## 1. Vision and first objective

**CtrlSmart** is a lightweight RMM (Remote Monitoring & Management) platform in the spirit of NinjaOne. It is built to run at near-zero cost at small scale, on an architecture that can grow into a production SaaS without a rewrite.

### First objective (Milestones M0–M3)

> A technician signs in to the CtrlSmart web dashboard, sees a **list of devices** with the CtrlSmart agent installed and their **online/offline status**, clicks **View** on one, and sees **that device's screen live in the browser**.

Remote input (mouse/keyboard control) is the very next step (M4) but is **not** part of the first objective.

### Guiding principles

1. **The server never carries pixels.** The server handles signaling, identity and records. Video goes peer-to-peer over WebRTC, and only falls back to a TURN relay when it has to.
2. **Cheap by default.** At under ~25 devices, the whole system fits in Cloudflare's free tiers.
3. **Secure by default.** This is a remote-access tool, which makes it a backdoor by definition. Every design choice assumes an attacker is trying to use it.
4. **Boring, documented, testable code.** Small modules, explicit contracts, no cleverness without a comment explaining why.
5. **Portable seam.** Core server logic doesn't depend on Cloudflare APIs, so the hosting can change later.
6. **De-risk first.** The riskiest piece (getting the screen into a browser fast enough) gets a spike before anything gets built on top of it.

---

## 2. Scope

### In scope: first objective (M0–M3)
- Monorepo scaffold, tooling, CI, docs (M0)
- Spike to prove the screen → WebRTC → browser pipeline and pick the video transport (M1)
- Agent enrollment, a persistent agent connection, a device list with online/offline status (M2)
- View-only live screen sharing of the **primary monitor** of the **active console session** (M3)
- An on-screen indicator on the endpoint while it's being viewed (M3)
- An audit record of every remote session (M3)

### Next (M4–M5)
- Remote mouse and keyboard input, view-only/control toggle (M4)
- TURN relay fallback, UAC/secure-desktop handling, login-screen sessions, multi-monitor, reconnect mid-session, MSI installer and signing plan (M5)

### Explicitly out of scope until further notice
- Inventory beyond basic identity (hostname, OS, agent version)
- Scripting, patching, software deployment, monitoring and alerts
- Multi-tenancy (organizations/sites), RBAC beyond "authenticated technician"
- macOS/Linux agents
- File transfer, clipboard sync, audio
- Session recording
- Mobile apps, ticketing, backup, documentation features

---

## 3. System architecture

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
| **Agent Desktop helper** (`apps/agent`) | Endpoint, launched per session into the user's session as SYSTEM | Screen capture, encoding, WebRTC peer, session indicator (and input in M4) |

### 3.1 Key flows

**Enrollment (M2)**
1. A technician creates an enrollment token in the dashboard. The server stores only its SHA-256 hash and returns the plaintext once.
2. The installer runs `install-dev.ps1 -ServerUrl … -EnrollmentToken …`.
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

---

## 4. Tech stack (decided)

| Area | Choice | Why |
|---|---|---|
| Repo | Monorepo, **pnpm workspaces** | One place for the protocol contract, docs and CI |
| Server runtime | **Cloudflare Workers + Durable Objects (SQLite-backed) + D1** | Hibernating WebSockets suit idle agents, free tier, no servers to manage |
| Server framework | **Hono** + **zod** | Small, typed, the standard Workers router, validation at the edges |
| Server tests | **Vitest** + `@cloudflare/vitest-pool-workers` | Runs tests inside the real Workers runtime, including DOs |
| Web | **Vite + React + TypeScript**, React Router, TanStack Query | Well known, fast, easy for AI and humans to work in |
| Web styling | CSS Modules + design tokens as CSS variables | No UI-kit lock-in, easy to theme |
| Lint/format (TS) | **Biome** | One fast tool for lint and format |
| Agent | **C# / .NET 10 (LTS)**, `net10.0-windows`, Worker Service hosting | Your strongest language, long-term support |
| Agent WebRTC | **SIPSorcery** | Pure C# WebRTC stack |
| Agent DirectX | **Vortice.Windows** (DXGI/D3D11) | Maintained managed bindings for Desktop Duplication |
| Agent Win32 interop | **Microsoft.Windows.CsWin32** source generator | Generated, correct P/Invoke instead of hand-written `DllImport` |
| Agent logging | Microsoft.Extensions.Logging + **Serilog** (rolling file) | Structured logs |
| Agent JSON | System.Text.Json with **source generation** | Trimming-safe and fast |
| Agent tests | **xUnit** | Standard |
| Tech auth | **Cloudflare Access** (Zero Trust) in front of `app.<domain>` | Gets SSO/MFA without building login |
| NAT traversal | `stun.cloudflare.com` (M3), Cloudflare Realtime TURN (M5) | Free STUN, generous free TURN allowance |
| CI | GitHub Actions | |
| Node | Current Active LTS (24.x at time of writing), pinned via `.nvmrc` and `packageManager` | |

**Versions:** use the latest stable version of each package at scaffold time, pinned by the lockfile (`pnpm-lock.yaml`) and central package management (`Directory.Packages.props`). Never use floating versions.

---

## 5. Repository layout

```
ctrlsmart/
├── CLAUDE.md                        # Short, strict rules for AI sessions (§15)
├── README.md                        # What this is, quick start, links to docs
├── package.json                     # Root scripts only (dev, build, test, lint, typecheck, format)
├── pnpm-workspace.yaml              # apps/server, apps/web, packages/*
├── biome.json
├── tsconfig.base.json               # Strict shared TS config
├── .editorconfig  .gitattributes  .gitignore  .nvmrc
├── .github/
│   └── workflows/ci.yml
│
├── docs/
│   ├── project-brief.md             # THIS document
│   ├── architecture.md              # Living architecture doc (starts as copy of §3, kept current)
│   ├── protocol.md                  # Human-readable message catalog (§6)
│   ├── security.md                  # Threat model + controls (§10)
│   ├── decisions/                   # ADRs: 0001-monorepo-and-tooling.md, …
│   │   └── _template.md
│   └── runbooks/
│       ├── local-dev.md
│       └── agent-dev-install.md
│
├── packages/
│   └── protocol/                    # THE CONTRACT. Shared by server + web, mirrored in C#
│       ├── src/
│       │   ├── envelope.ts          # Envelope schema + version constant
│       │   ├── messages/            # One file per message family
│       │   │   ├── agent.ts         # agent.hello, server.welcome
│       │   │   ├── session.ts       # session.request/accepted/rejected/end
│       │   │   ├── signal.ts        # signal.offer/answer/ice
│       │   │   └── error.ts
│       │   ├── message-types.ts     # Const map of every type string (no magic strings)
│       │   └── index.ts
│       ├── fixtures/                # Canonical JSON examples, one per message type
│       │   ├── agent.hello.json
│       │   └── …
│       ├── test/fixtures.test.ts    # Every fixture parses; every type has a fixture
│       └── package.json
│
├── apps/
│   ├── server/                      # Cloudflare Worker
│   │   ├── src/
│   │   │   ├── index.ts             # Entry: builds the app, exports DO classes. Nothing else.
│   │   │   ├── app.ts               # Hono app composition + middleware
│   │   │   ├── env.ts               # Typed Env bindings
│   │   │   ├── routes/              # HTTP handlers: parse → call service → respond
│   │   │   │   ├── health.ts
│   │   │   │   ├── devices.ts
│   │   │   │   ├── sessions.ts
│   │   │   │   ├── enrollment-tokens.ts
│   │   │   │   └── agent.ts         # /agent/v1/* (enroll, connect)
│   │   │   ├── durable-objects/
│   │   │   │   └── device-hub.ts    # THIN shell: socket plumbing → delegates to core/
│   │   │   ├── core/                # PURE logic. No Env, no `cloudflare:*` imports. Portable seam.
│   │   │   │   ├── signaling/relay.ts
│   │   │   │   ├── sessions/tickets.ts
│   │   │   │   ├── sessions/session-state.ts
│   │   │   │   └── presence/presence.ts
│   │   │   ├── db/                  # D1 repositories, one per aggregate
│   │   │   │   ├── devices-repo.ts
│   │   │   │   ├── enrollment-tokens-repo.ts
│   │   │   │   ├── remote-sessions-repo.ts
│   │   │   │   └── audit-repo.ts
│   │   │   ├── auth/
│   │   │   │   ├── access-jwt.ts    # Cloudflare Access JWT verification
│   │   │   │   └── device-auth.ts   # Bearer deviceId.secret verification
│   │   │   └── lib/                 # Genuinely generic helpers, each named for what it does
│   │   │       ├── crypto.ts        # random bytes, sha256, hmac, constant-time compare
│   │   │       ├── ids.ts
│   │   │       ├── errors.ts        # AppError + error codes
│   │   │       └── logger.ts        # Structured JSON logger
│   │   ├── migrations/
│   │   │   └── 0001_initial.sql
│   │   ├── test/                    # Mirrors src/ structure
│   │   ├── wrangler.jsonc
│   │   ├── README.md
│   │   └── package.json
│   │
│   ├── web/                         # Dashboard (built to static assets, served by the Worker)
│   │   ├── src/
│   │   │   ├── main.tsx
│   │   │   ├── app/                 # Router, providers, layout shell
│   │   │   ├── features/
│   │   │   │   ├── devices/         # DeviceListPage, DeviceRow, devices-api.ts
│   │   │   │   ├── viewer/          # ViewerPage, use-remote-session.ts, signaling-client.ts,
│   │   │   │   │                    # peer-connection.ts, stats-overlay
│   │   │   │   └── enrollment/      # EnrollmentTokensPage, create dialog
│   │   │   └── shared/
│   │   │       ├── api/             # Typed fetch client, error mapping
│   │   │       ├── components/      # Button, StatusDot, Table, EmptyState…
│   │   │       └── styles/          # tokens.css, reset.css
│   │   ├── test/
│   │   ├── index.html
│   │   ├── vite.config.ts
│   │   ├── README.md
│   │   └── package.json
│   │
│   └── agent/                       # .NET solution (not part of the pnpm workspace)
│       ├── CtrlSmart.Agent.sln
│       ├── Directory.Build.props    # Shared MSBuild settings (nullable, warnings-as-errors, version…)
│       ├── Directory.Packages.props # Central package versions
│       ├── src/
│       │   ├── CtrlSmart.Agent.Protocol/   # Message records + STJ source-gen context (mirrors packages/protocol)
│       │   ├── CtrlSmart.Agent.Core/       # Config, paths, logging setup, IPC contracts, shared abstractions
│       │   ├── CtrlSmart.Agent.Windows/    # CsWin32 + Vortice wrappers: sessions, tokens, process launch, desktops
│       │   ├── CtrlSmart.Agent.Service/    # Windows service host
│       │   │   ├── Connection/      # ServerConnection, ReconnectPolicy, MessageDispatcher
│       │   │   ├── Enrollment/      # EnrollmentClient, CredentialStore
│       │   │   ├── Sessions/        # SessionCoordinator, HelperLauncher, HelperSupervisor
│       │   │   ├── Ipc/             # PipeServer (per-session)
│       │   │   └── Program.cs
│       │   └── CtrlSmart.Agent.Desktop/    # Per-session helper (WinExe)
│       │       ├── Capture/         # IScreenCapturer, DxgiScreenCapturer
│       │       ├── Encoding/        # IVideoEncoder + implementation chosen in M1
│       │       ├── Rtc/             # PeerSession (SIPSorcery wrapper)
│       │       ├── Indicator/       # SessionIndicatorWindow
│       │       ├── Ipc/             # PipeClient
│       │       └── Program.cs
│       ├── tests/
│       │   ├── CtrlSmart.Agent.Protocol.Tests/  # Loads ../../packages/protocol/fixtures/*.json
│       │   ├── CtrlSmart.Agent.Core.Tests/
│       │   └── CtrlSmart.Agent.Service.Tests/
│       ├── spikes/                  # Throwaway experiments. NOT referenced by src/. (M1)
│       ├── scripts/
│       │   ├── install-dev.ps1
│       │   └── uninstall-dev.ps1
│       └── README.md
│
└── tools/                           # Repo scripts (e.g., check-core-imports, new-adr)
```

### Layering rules (enforced by review, and by lint/scripts where possible)

| Layer | May import | Must not import |
|---|---|---|
| `server/routes/*` | core, db, auth, lib, protocol | durable-objects internals |
| `server/durable-objects/*` | core, db, lib, protocol | routes |
| `server/core/*` | lib (pure parts), protocol | `Env`, `cloudflare:*`, db, routes, durable-objects |
| `server/db/*` | lib | core, routes |
| `web/features/X` | `shared/*`, protocol | other features' internals (go through `shared` or lift it up) |
| `Agent.Protocol` | System.Text.Json | everything else |
| `Agent.Core` | Protocol | Windows, Service, Desktop |
| `Agent.Windows` | Core | Service, Desktop |
| `Agent.Service` / `Agent.Desktop` | Core, Windows, Protocol | each other |

Add `tools/check-core-imports` (a small script that runs in CI) to fail the build if `apps/server/src/core/**` imports anything forbidden.

---

## 6. Protocol (the contract)

Every message between agent ↔ server ↔ viewer is JSON in one envelope. **`packages/protocol` is the source of truth.** `CtrlSmart.Agent.Protocol` mirrors it by hand, and **shared fixtures** keep the two in sync: TS and C# tests both parse every file in `packages/protocol/fixtures/`.

### 6.1 Envelope

```json
{
  "v": 1,
  "type": "signal.offer",
  "id": "0b6f6a3e-6d1c-4a8f-9a63-0d6f2a1f9c11",
  "sessionId": "5f1c…",
  "payload": { }
}
```

| Field | Type | Rules |
|---|---|---|
| `v` | int | Protocol major version. Currently `1`. |
| `type` | string | Lowercase dot-case, `family.action`. Must exist in `message-types.ts`. |
| `id` | string (UUID) | Unique per message. Used to correlate `error` replies and in logs. |
| `sessionId` | string \| omitted | Required for all `session.*` and `signal.*` messages. |
| `payload` | object | Validated against the message's schema. |

Heartbeats are the **literal text frames** `ping` / `pong`, deliberately outside the envelope so the DO auto-response can answer without waking.

### 6.2 Message catalog (first objective)

| Type | Direction | Payload | Milestone |
|---|---|---|---|
| `agent.hello` | Agent → Server | `agentVersion`, `hostname`, `osName`, `osVersion`, `osBuild` | M2 |
| `server.welcome` | Server → Agent | `deviceId`, `serverTime`, `heartbeatIntervalSec` | M2 |
| `session.request` | Server → Agent | `technician { email, displayName }`, `iceServers[]` | M3 |
| `session.accepted` | Agent → Server → Viewer | `display { width, height }` | M3 |
| `session.rejected` | Agent/Server → Viewer | `reason`: `no_interactive_session` \| `helper_failed` \| `busy` \| `agent_offline` \| `policy_denied` | M3 |
| `signal.offer` | Agent → Server → Viewer | `sdp` | M3 |
| `signal.answer` | Viewer → Server → Agent | `sdp` | M3 |
| `signal.ice` | Both ways | `candidate`, `sdpMid`, `sdpMLineIndex` (`candidate: null` = end of candidates) | M3 |
| `session.end` | Any → others | `reason`: `viewer_closed` \| `agent_closed` \| `timeout` \| `error` \| `revoked` | M3 |
| `error` | Any | `code`, `message`, `refId?` (the `id` being replied to) | M2 |

### 6.3 Protocol rules
- **Unknown `type`:** log at warning level and ignore. Never crash.
- **Invalid payload:** reply `error` with code `invalid_message`, then ignore.
- **Additive changes** (a new optional field, a new message type) keep `v` the same.
- **Breaking changes** (rename, remove, change meaning) bump `v` and need an ADR plus a migration note.
- **Any protocol change requires**, in the same PR: the TS schema, the C# record, a fixture, and an updated `docs/protocol.md`.
- JSON field names are `camelCase`. Timestamps are integer Unix epoch **milliseconds**. IDs are UUID v4 strings.

---

## 7. Server design (Cloudflare)

### 7.1 Hostnames and routing

| Hostname | Protected by | Serves |
|---|---|---|
| `app.<domain>` | **Cloudflare Access** (technicians) | Dashboard static assets, `/api/*`, viewer signaling WebSocket |
| `agent.<domain>` | Not behind Access; device auth instead | `/agent/v1/*` only. All other paths return 404. |

Both hostnames route to the **same Worker**. The Worker checks the hostname and rejects paths that don't belong to it. Local development uses `localhost:8787` with `AUTH_MODE=dev` (§7.5).

> The domain is **`ctrlsmart.com`**, already a Cloudflare zone, so the hostnames are `app.ctrlsmart.com` and `agent.ctrlsmart.com`. Until they are attached to the Worker (M2), `*.workers.dev` plus local dev is fine.

### 7.2 HTTP API (first objective)

| Method & path | Auth | Purpose |
|---|---|---|
| `GET /api/health` | none | Liveness check, returns `{ ok: true, version }` |
| `GET /api/devices` | Access | List devices: id, hostname, os, agentVersion, status, lastSeenAt |
| `GET /api/devices/:id` | Access | Single device |
| `POST /api/devices/:id/sessions` | Access | Start session → `{ sessionId, ticket, iceServers }` |
| `GET /api/devices/:id/signal?ticket=…` | Ticket | WebSocket upgrade → DeviceHub (viewer) |
| `GET /api/enrollment-tokens` | Access | List tokens (never the plaintext) |
| `POST /api/enrollment-tokens` | Access | Create → plaintext returned **once** |
| `DELETE /api/enrollment-tokens/:id` | Access | Revoke |
| `POST /agent/v1/enroll` | Enrollment token | Enroll → `{ deviceId, deviceSecret }` |
| `GET /agent/v1/connect` | Device bearer | WebSocket upgrade → DeviceHub (agent) |

**Error shape (all endpoints):**
```json
{ "error": { "code": "device_not_found", "message": "No device with that id." } }
```
Error codes live in one place (`lib/errors.ts`) as a typed union. Every non-2xx response uses this shape.

### 7.3 DeviceHub Durable Object

- One instance per device: `env.DEVICE_HUB.idFromName(deviceId)`.
- Uses the **WebSocket Hibernation API** (`ctx.acceptWebSocket(ws, tags)`, `webSocketMessage`, `webSocketClose`, `webSocketError`).
- **Socket tags:** `["agent"]` for the agent and `["viewer", sessionId]` for a viewer.
- **Per-socket state** (survives hibernation) goes through `ws.serializeAttachment()`: role, deviceId, sessionId, technician email.
- **Heartbeat:** `ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair("ping", "pong"))`.
- **Stale detection:** an alarm every 2 min while an agent socket exists checks `ctx.getWebSocketAutoResponseTimestamp(agentWs)`.
- **Relay:** messages from the viewer go to the agent and vice versa, only for the matching `sessionId`. The DO validates every message with the protocol schemas before forwarding.
- **Session rules:** one active session per device. A ticket can be used once, because the DO records the sessionId as attached and refuses a second attach.
- **Thin shell rule:** the DO class only handles sockets, storage and alarms. All decisions (may this message be relayed? is this session valid? is the device stale?) are pure functions in `core/` that are unit tested without the Workers runtime.

### 7.4 D1 schema (`migrations/0001_initial.sql`)

```sql
-- All timestamps: INTEGER unix epoch milliseconds. All ids: TEXT UUID v4.

CREATE TABLE enrollment_tokens (
  id            TEXT PRIMARY KEY,
  token_hash    TEXT NOT NULL UNIQUE,          -- sha256 hex of plaintext
  label         TEXT NOT NULL,
  max_uses      INTEGER NOT NULL DEFAULT 1,
  uses          INTEGER NOT NULL DEFAULT 0,
  expires_at    INTEGER NOT NULL,
  created_by    TEXT NOT NULL,                 -- technician email
  created_at    INTEGER NOT NULL,
  revoked_at    INTEGER
);

CREATE TABLE devices (
  id             TEXT PRIMARY KEY,
  hostname       TEXT NOT NULL,
  os_name        TEXT NOT NULL,
  os_version     TEXT NOT NULL,
  os_build       TEXT NOT NULL,
  agent_version  TEXT NOT NULL,
  secret_hash    TEXT NOT NULL,                -- sha256 hex of device secret
  status         TEXT NOT NULL DEFAULT 'offline' CHECK (status IN ('online','offline')),
  last_seen_at   INTEGER,
  enrolled_at    INTEGER NOT NULL,
  enrolled_via   TEXT REFERENCES enrollment_tokens(id),
  revoked_at     INTEGER
);
CREATE INDEX idx_devices_status ON devices(status);

CREATE TABLE remote_sessions (
  id               TEXT PRIMARY KEY,
  device_id        TEXT NOT NULL REFERENCES devices(id),
  technician_email TEXT NOT NULL,
  requested_at     INTEGER NOT NULL,
  started_at       INTEGER,                    -- when media connected
  ended_at         INTEGER,
  end_reason       TEXT
);
CREATE INDEX idx_remote_sessions_device ON remote_sessions(device_id, requested_at);

CREATE TABLE audit_events (
  id            TEXT PRIMARY KEY,
  at            INTEGER NOT NULL,
  actor         TEXT NOT NULL,                 -- technician email, 'agent:<deviceId>', or 'system'
  action        TEXT NOT NULL,                 -- e.g. 'enrollment_token.created', 'session.started'
  target_type   TEXT NOT NULL,
  target_id     TEXT NOT NULL,
  details_json  TEXT
);
CREATE INDEX idx_audit_events_target ON audit_events(target_type, target_id, at);
```

Schema changes go **only** through new numbered migration files. Never edit an applied migration.

### 7.5 Configuration and secrets

| Name | Kind | Purpose |
|---|---|---|
| `DB` | D1 binding | Main database |
| `DEVICE_HUB` | DO binding | DeviceHub class (SQLite-backed, declared via `new_sqlite_classes` migration) |
| `ASSETS` | Assets binding | Built `apps/web` output |
| `AUTH_MODE` | var | `access` (prod) or `dev` (local only). The Worker **refuses to start** with `dev` unless the request host is `localhost`/`127.0.0.1`. |
| `ACCESS_TEAM_DOMAIN` | var | e.g. `yourteam.cloudflareaccess.com` |
| `ACCESS_AUD` | var | Access application audience tag |
| `SESSION_TICKET_SECRET` | **secret** | HMAC key for viewer tickets |
| `TURN_KEY_ID` / `TURN_KEY_API_TOKEN` | **secret** (M5) | Generates short-lived TURN credentials server-side |
| `APP_HOSTNAME` / `AGENT_HOSTNAME` | var | Host-based routing |

Local secrets live in `apps/server/.dev.vars`, which is **gitignored**. Commit a `.dev.vars.example`.

### 7.6 Cost guardrails (stay on the free tier)

| Resource | Free-plan limit (verify before relying on these) | How we stay under it |
|---|---|---|
| Worker requests | 100k/day, 10 ms CPU per request | No polling faster than 15 s. API handlers do minimal CPU work. |
| DO requests | 100k/day | Heartbeats use auto-response (no wake). Alarms only every 2 min. |
| D1 rows written | 100k/day | Write status only on change (online/offline), not on every heartbeat |
| D1 size | 500 MB per DB | No time-series data in the first objective |
| TURN (M5) | 1,000 GB/month free | P2P first. TURN credentials only issued per session. |

**Hard rule:** video frames, screenshots or any per-frame data must **never** pass through a Worker or Durable Object.

---

## 8. Agent design (Windows, C#)

### 8.1 Process model

| | **CtrlSmart.Agent.Service** | **CtrlSmart.Agent.Desktop** |
|---|---|---|
| Runs as | Windows service, LocalSystem, Session 0 | SYSTEM token placed in the active console session |
| Lifetime | Always on | One process per remote session |
| Network | WSS to server | WebRTC media (P2P); **no** direct server connection |
| Why separate | Session 0 can't see or capture the user's desktop | Needs to run on the user's desktop to capture it (and inject input in M4) |

Signaling path for the helper: **helper ⇄ named pipe ⇄ service ⇄ WSS ⇄ DeviceHub ⇄ viewer.**

### 8.2 Service responsibilities
- Load config. If not enrolled and an enrollment token was provided, enroll.
- Keep the WSS connection up. Use exponential backoff with **full jitter** (1 s → max 5 min). On `401`, stop retrying and log `re-enrollment required`.
- Send `agent.hello` on connect and heartbeat `ping` every 30 s.
- Dispatch inbound messages through a `MessageDispatcher` (type → handler map). One handler class per message family.
- On `session.request`: find the active console session. If there is none, reply `session.rejected(no_interactive_session)`. Otherwise launch the helper, wait for `ready` over the pipe (timeout 10 s), then relay signaling.
- Supervise the helper: kill it on session end, timeout or a broken pipe, and never leave an orphan.

### 8.3 Desktop helper responsibilities
- Connect back to the service over the pipe named on its command line. Exit if the pipe can't be reached within 5 s.
- Start capture (§8.6), create the SIPSorcery `RTCPeerConnection` with the given ICE servers, add the video, create the **offer**, and send it through the pipe.
- Show the **session indicator**: a small top-most window ("CtrlSmart — *Name* is viewing this screen"), excluded from capture with `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)`.
- Exit cleanly on `session.end`, pipe close or peer-connection failure, and release all D3D/DXGI resources.

### 8.4 IPC (named pipe)
- The service creates one pipe per session: `\\.\pipe\ctrlsmart-<sessionId>-<random>`.
- **Pipe ACL: SYSTEM only.** Standard users and Administrators without SYSTEM can't connect.
- Framing: length-prefixed UTF-8 JSON, reusing the protocol envelope plus a small set of internal types (`ipc.ready`, `ipc.log`, `ipc.shutdown`) defined in `Agent.Core/Ipc`.

### 8.5 Launching the helper into the user session (in `Agent.Windows`)
1. `WTSGetActiveConsoleSessionId()`. `0xFFFFFFFF` means no console session, so reject.
2. Open the service's own token and `DuplicateTokenEx` it into a primary token.
3. `SetTokenInformation(TokenSessionId, consoleSessionId)` (requires `SeTcbPrivilege`, which LocalSystem has).
4. `CreateProcessAsUser` with `lpDesktop = "winsta0\\default"`, the pipe name as an argument, and `CREATE_NO_WINDOW` where appropriate.
5. Wrap every handle in a `SafeHandle`. The launcher returns a `HelperProcess` object that owns cleanup.

> M3 targets the normal user desktop (`winsta0\default`) only. UAC prompts and the login screen run on `winsta0\winlogon` and come in M5 (input-desktop switching via `OpenInputDesktop`/`SetThreadDesktop`, plus re-creating duplication after `DXGI_ERROR_ACCESS_LOST`).

### 8.6 Capture and encode pipeline
- **Capture:** DXGI Desktop Duplication (`IDXGIOutputDuplication::AcquireNextFrame`) on the primary output. Keep frames on the GPU as long as possible. Handle `DXGI_ERROR_WAIT_TIMEOUT` (no change: send nothing) and `DXGI_ERROR_ACCESS_LOST` (re-create).
- **Abstractions are mandatory here.** The rest of the code depends only on these interfaces:
  - `IScreenCapturer` → produces frames (texture or CPU buffer + dirty rects + timestamp)
  - `IVideoEncoder` → frames in, encoded samples out
  - `IMediaTransport` → hands samples to the peer connection (video track or data channel)
- **Transport choice is decided by the M1 spike** and recorded in ADR-0006:
  - **Option A (preferred):** a WebRTC **video track, H.264**. The browser decodes in hardware into a `<video>` element and you get congestion control and a jitter buffer for free. Encoder candidates: Media Foundation H.264 MFT (hardware, built into Windows) or FFmpeg via SIPSorcery's FFmpeg package.
  - **Option B (fallback):** **JPEG/WebP dirty-rect tiles over a data channel**, drawn onto a `<canvas>`. Simpler encoder work, but throughput depends on SIPSorcery's SCTP performance.
- **Licensing rule:** ship nothing GPL. That means no `libx264`. LGPL FFmpeg builds (dynamically linked) and OpenH264 are acceptable. Record the choice in the ADR.

**M3 performance targets** (on a 4-core machine, 1080p primary display, LAN):
- ≥ 15 fps while content is changing, near 0 fps when static
- ≤ 200 ms glass-to-glass latency
- Agent CPU ≤ 15% while streaming. Helper not running and service ~0% CPU when idle.
- Service memory ≤ 80 MB

### 8.7 Files, paths and credentials

| What | Where | Protection |
|---|---|---|
| Binaries | `C:\Program Files\CtrlSmart\Agent\` | Default Program Files ACL |
| Config | `C:\ProgramData\CtrlSmart\agent.json` (`serverUrl`, `logLevel`) | ACL: SYSTEM + Administrators |
| Device credentials | `C:\ProgramData\CtrlSmart\credentials.bin` | ACL: **SYSTEM only**, plus DPAPI (LocalMachine) encryption. The ACL is the real protection; DPAPI stops the file working if it's copied to another machine. |
| Logs | `C:\ProgramData\CtrlSmart\logs\service-*.log`, `desktop-*.log` | Rolling daily, keep 7 days, 10 MB cap per file |

The enrollment token is passed **once** at install time and never written to disk, with one exception: an installer downloaded from the dashboard carries a token in its file name (ADR-0011).

### 8.8 Publishing and install (dev)
- Publish **self-contained, single-file, win-x64** so endpoints don't need the .NET runtime installed.
- `scripts/install-dev.ps1 -ServerUrl <url> -EnrollmentToken <token>` publishes both executables, copies them to Program Files, writes the config, creates the service (`New-Service`, automatic start, LocalSystem), and starts it.
- `scripts/uninstall-dev.ps1` stops and deletes the service, removes the binaries, and removes ProgramData only if `-Purge` is passed.
- An MSI (WiX) and code signing come in M5. **Expect Defender/SmartScreen to flag unsigned remote-access binaries.** Develop in a test VM and add exclusions there only.

### 8.9 Known limitations of the first objective (document these in the agent README)
- Primary monitor only
- Console session only (no RDP sessions)
- Requires a logged-in user. No login screen, no UAC prompts.
- View only. No input.
- STUN only. Fails behind symmetric NAT or strict firewalls until TURN arrives in M5.

---

## 9. Web dashboard design

### 9.1 Pages (first objective)

| Route | Purpose |
|---|---|
| `/devices` | Table: status dot, hostname, OS, agent version, last seen (relative), **View** button (disabled when offline). Refreshes every 15 s via TanStack Query. Empty state links to enrollment. |
| `/devices/:id/view` | Full-viewport viewer: connection state banner, `<video>` (or canvas, per ADR-0006), toolbar (Disconnect, Fullscreen, Fit/1:1, Stats toggle), stats overlay (fps, bitrate, RTT, candidate type: host/srflx/relay from `getStats()`). |
| `/enrollment` | List tokens (label, uses/max, expires, status). Create dialog shows the plaintext token **once** plus a copyable install command. Revoke button. |

### 9.2 Viewer behaviour
- `use-remote-session.ts` owns a single **state machine**: `idle → requesting → signaling → connecting → live → ended | failed(reason)`. The UI renders from state only. No scattered booleans.
- `signaling-client.ts` handles WebSocket and protocol only. `peer-connection.ts` handles `RTCPeerConnection` only. The hook wires them together.
- Show `session.rejected` reasons as human-readable messages (e.g., "No one is signed in on this device").
- Closing the tab or navigating away sends `session.end` and tears everything down.
- No pixels or session data go into `localStorage`.

### 9.3 UI standards
- Dark theme first. All colors, spacing and type sizes come from `shared/styles/tokens.css`.
- Accessible by default: real buttons, labels, keyboard focus states, sufficient contrast.
- Shared components go in `shared/components`, but only after a second feature needs them. Until then, keep them in the feature.

---

## 10. Security baseline

**Assume:** stolen enrollment tokens, a stolen device secret, a malicious local user on the endpoint, a compromised technician browser session, and replayed or forged signaling messages.

| Threat | Control |
|---|---|
| Unauthorized technician access | Cloudflare Access (SSO/MFA) on `app.`. The Worker **also** verifies the Access JWT (`Cf-Access-Jwt-Assertion`: signature against team certs, `aud`, `exp`). Never trust the header blindly. |
| Rogue device enrollment | Enrollment tokens are short-lived, usage-capped, revocable, hashed at rest, and every use is audited |
| Stolen device secret | Secret stored SYSTEM-only. Server stores only its hash. Device can be revoked (rejected on next connect). Rotation planned for M5. |
| Viewer WebSocket hijack | Tickets are HMAC-signed `{sessionId, deviceId, technician, exp}` with a 60 s expiry, single use, and bound to the device's DO |
| Forged or malformed messages | Every message is schema-validated at every hop (DO and agent). Unknown types are ignored. |
| Local privilege abuse via IPC | Per-session pipe with a random name and a SYSTEM-only ACL |
| Silent surveillance | Mandatory on-screen indicator during sessions. Every session is recorded in `remote_sessions` and `audit_events`. |
| Media interception | WebRTC DTLS-SRTP (mandatory in WebRTC). TLS for all signaling. No plain `ws://` outside local dev. |
| Secrets leaking into logs | Loggers redact `Authorization`, `ticket`, `deviceSecret` and `token`. Tests assert this. |
| Supply chain | Pinned versions, lockfiles committed, minimal dependencies, any new dependency needs justification (§11.9) |

The agent **only** performs actions defined in the protocol. In the first objective there is no generic "run this command" capability at all.

---

## 11. Engineering standards (the anti-vibeslop rules)

### 11.1 General
1. **One responsibility per file.** Soft limits: ~300 lines per file, ~40 lines per function. Going over needs a comment explaining why.
2. **Organize by feature, not by type** (except the deliberate layers in §5).
3. **No dumping grounds.** No `utils.ts`, `helpers.cs` or `misc/`. `lib/` files are named for exactly what they do.
4. **No dead code.** No commented-out code. No unused exports, parameters or "for later" scaffolding.
5. **No speculative abstractions**, except the mandated seams (`core/`, `IScreenCapturer`, `IVideoEncoder`, `IMediaTransport`, repositories).
6. **Validate at boundaries, trust types inside.** HTTP bodies, WebSocket messages, pipe messages, config files and env vars are all parsed through schemas.
7. **No magic strings or numbers.** Message types come from the protocol constants. Timeouts and intervals are named constants with units in the name (`HEARTBEAT_INTERVAL_MS`, `HelperReadyTimeout`).
8. **Every TODO references an issue:** `// TODO(#12): handle multi-monitor`. A bare TODO fails review.
9. **Comments explain *why*, not *what*.** Public APIs get doc comments (TSDoc or XML docs).
10. **Don't reformat or refactor unrelated code** in a feature PR.
11. **Fail loudly in development, degrade safely in production.** Never swallow errors without logging them with context.

### 11.2 TypeScript
- `tsconfig.base.json`: `strict`, `noUncheckedIndexedAccess`, `noImplicitOverride`, `noFallthroughCasesInSwitch`, `verbatimModuleSyntax`, `exactOptionalPropertyTypes`.
- No `any`. Use `unknown` and narrow it. No non-null assertions (`!`) without a comment.
- **Named exports only** (except where a framework requires a default export).
- Use discriminated unions for state and messages, with exhaustive `switch` checks (`assertNever`).
- `async`/`await` only. Never leave a floating promise.
- Biome runs lint and format. CI runs `biome ci`.

### 11.3 C#
- `Directory.Build.props`: `Nullable=enable`, `TreatWarningsAsErrors=true`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild=true`, `ImplicitUsings=enable`, `LangVersion=latest`, plus shared `Version`.
- `Directory.Packages.props` is the **only** place package versions appear.
- File-scoped namespaces. Classes are `sealed` by default. `record` for DTOs and messages.
- `async` all the way. `CancellationToken` is the last parameter on every async method. No `async void` except event handlers. No `.Result`/`.Wait()`.
- DI through `Microsoft.Extensions.DependencyInjection`. Options pattern for config.
- **Native interop only through CsWin32 or Vortice.** Every native handle goes in a `SafeHandle` or `IDisposable` owner. No hand-written `DllImport` without an ADR-level reason in a comment.
- `.editorconfig` enforces naming and style. Builds fail on violations.

### 11.4 Naming conventions

| Thing | Convention | Example |
|---|---|---|
| TS files | kebab-case | `signaling-client.ts` |
| React components | PascalCase file + export | `DeviceListPage.tsx` |
| TS types/interfaces | PascalCase, no `I` prefix | `DeviceSummary` |
| TS functions/variables | camelCase | `createSessionTicket` |
| TS constants | SCREAMING_SNAKE for true constants | `TICKET_TTL_MS` |
| C# types/methods/properties | PascalCase | `HelperLauncher.LaunchAsync` |
| C# interfaces | `I` prefix | `IScreenCapturer` |
| C# private fields | `_camelCase` | `_connection` |
| SQL tables/columns | snake_case, plural tables | `remote_sessions.ended_at` |
| Protocol message types | lowercase `family.action` | `signal.offer` |
| JSON fields | camelCase | `agentVersion` |
| Env vars / bindings | SCREAMING_SNAKE | `SESSION_TICKET_SECRET` |
| Branches | `type/short-description` | `feat/device-list` |

### 11.5 Errors and logging
- **Server:** throw `AppError(code, httpStatus, message)`. One error middleware maps it to the §7.2 shape. Unexpected errors are logged with stack and return `internal_error` with no internals leaked.
- **Agent:** exceptions for unexpected failures. Expected outcomes (no session, helper timeout) are typed results.
- **Structured logs everywhere** with consistent keys: `deviceId`, `sessionId`, `messageId`, `requestId`, `component`.
- Log levels: `Debug` (dev noise), `Information` (lifecycle events), `Warning` (recoverable/unexpected), `Error` (failed operation). No `Information` logging inside per-frame loops.

### 11.6 Testing strategy

| Layer | Tool | Must cover |
|---|---|---|
| `packages/protocol` | Vitest | Every fixture parses, every message type has a fixture, invalid examples are rejected |
| `server/core` | Vitest (plain) | Relay rules, ticket sign/verify/expiry, session state transitions, staleness logic |
| `server/routes` + DO | Vitest + workers pool | Auth required, enrollment flow, ticket single-use, viewer↔agent relay end-to-end with fake sockets |
| `server/db` | Vitest + local D1 | Repos against the real migrations |
| `web` | Vitest | Session state machine, signaling client message handling |
| `Agent.Protocol` | xUnit | Every shared fixture round-trips through the C# records |
| `Agent.Core/Service` | xUnit | Reconnect/backoff math, dispatcher routing, credential store (with an injected file system), config validation |
| Manual (per milestone) | Checklist in PR | Real agent in a Windows 11 VM + one physical machine, viewer in Chrome and Edge |

Rules: a bug fix starts with a failing test where practical. No real network or time in unit tests. Inject clocks (`TimeProvider` in .NET, a `now()` parameter in TS).

### 11.7 Documentation rules
- Each app has a `README.md` covering purpose, how to run, how to test, and its folder map.
- `docs/architecture.md` is updated in the same PR as any architectural change.
- `docs/protocol.md` is updated in the same PR as any protocol change.
- **ADRs** are required for: a new dependency in production code, a protocol change, a security-model change, a data-model change, or a hosting/stack change. ADRs are never edited after acceptance. Supersede them with a new one.

### 11.8 Git workflow
- `main` is always green and deployable. Work happens on short-lived branches and merges via PR (squash merge).
- **Conventional Commits** with scopes: `feat(agent):`, `fix(server):`, `docs:`, `chore(repo):`, `test(protocol):`, `ci:`, `refactor(web):`.
- One logical change per PR. Each PR description says **what**, **why** and **how it was tested**, plus screenshots for UI.

### 11.9 Dependency policy
Before adding a package, answer in the PR or ADR: what problem it solves, why the platform or existing deps can't, its maintenance health, its license (no GPL in shipped code), and its size. Prefer the platform (Web APIs, Workers runtime, .NET BCL).

### 11.10 Definition of Done (every PR)
- [ ] Builds with zero warnings (TS typecheck, `dotnet build -warnaserror`)
- [ ] `biome ci` clean
- [ ] Tests added or updated, and all passing
- [ ] Docs, protocol doc and ADR updated if applicable
- [ ] No secrets, tokens or personal data in code, fixtures or logs
- [ ] No TODOs without issue numbers, no dead or commented-out code
- [ ] Manual test steps listed in the PR description

---

## 12. Milestones and acceptance criteria

### M0 — Scaffold and tooling
**Goal:** an empty but complete, green, well-documented skeleton.

Tasks:
1. Root: git init, `.gitignore` (node, dotnet `bin/obj`, `.wrangler/`, `.dev.vars`, `*.user`), `.gitattributes` (LF for text, CRLF for `.ps1`/`.sln`), `.editorconfig`, `.nvmrc`, `biome.json`, `tsconfig.base.json`, `pnpm-workspace.yaml`, root `package.json` scripts: `dev`, `build`, `test`, `lint`, `typecheck`, `format`.
2. `packages/protocol`: envelope + `error` message + one fixture + fixture test.
3. `apps/server`: Hono app, `GET /api/health`, `wrangler.jsonc` with D1 + DO (`new_sqlite_classes`) + assets bindings, empty `DeviceHub` class, `0001_initial.sql`, Vitest workers pool set up with one passing test.
4. `apps/web`: Vite + React + TS, router with placeholder `/devices` page, tokens.css, served by the Worker in dev.
5. `apps/agent`: solution with all projects from §5, `Directory.Build.props`, `Directory.Packages.props`, a Service that starts and logs "started" (console mode + Windows service mode), protocol fixture test reading `packages/protocol/fixtures`.
6. `tools/check-core-imports`.
7. `.github/workflows/ci.yml`: **js job** (ubuntu: pnpm install --frozen-lockfile, biome ci, typecheck, test, check-core-imports) and **agent job** (windows: restore, build -warnaserror, test).
8. Docs: `README.md`, `CLAUDE.md` (§15 verbatim), `docs/project-brief.md` (this file), `docs/architecture.md`, `docs/protocol.md`, `docs/security.md`, `docs/decisions/_template.md` + ADRs 0001–0005 (§14), `docs/runbooks/local-dev.md`.

**Acceptance:**
- `pnpm install && pnpm lint && pnpm typecheck && pnpm test` pass from a clean clone
- `dotnet build -warnaserror && dotnet test` pass in `apps/agent`
- `pnpm dev` serves the placeholder dashboard and `/api/health` on `localhost:8787`
- CI is green on the first PR

### M1 — Spike: prove the pixel pipeline (throwaway)
**Goal:** prove that captured screen frames can reach a browser over WebRTC from C# at the target quality, and pick the transport.

Tasks:
1. In `apps/agent/spikes/PixelPipeline/`, build a console app run interactively as the logged-in user (not a service). It does DXGI capture → encode → SIPSorcery peer, with a tiny built-in WebSocket signaling server and a single static HTML page.
2. Try **Option A** (H.264 video track) first. If it can't reach the targets within reasonable effort, try **Option B** (JPEG tiles over a data channel).
3. Measure from another LAN machine: fps (static vs. moving content), latency (stopwatch-on-screen photo method), agent CPU, memory, bitrate.
4. Write **ADR-0006 Video transport and encoder** with the measurements, decision and licensing notes.

**Acceptance:** the browser on another machine shows the live desktop at ≥ 15 fps at 1080p, the measurements are recorded, and ADR-0006 is accepted.
**Rule:** spike code is **never** copied into `src/` as-is. It's rewritten to the §11 standards in M3. Delete the spike folder at the end of M3.

### M2 — Agent skeleton: enroll, connect, device list
**Goal:** installed agents appear in the dashboard with accurate online/offline status.

Tasks:
1. Protocol: `agent.hello`, `server.welcome` (+ fixtures, C# records, doc).
2. Server: enrollment-token API + repo, `/agent/v1/enroll`, `/agent/v1/connect`, Access JWT middleware (with `AUTH_MODE=dev` guard), DeviceHub presence (hello, auto-response heartbeat, alarm staleness, close handling), devices API.
3. Agent: config loading + validation, `EnrollmentClient`, `CredentialStore`, `ServerConnection` with `ReconnectPolicy`, `MessageDispatcher`, heartbeat.
4. Web: `/enrollment` page and `/devices` list.
5. `install-dev.ps1` / `uninstall-dev.ps1` + `docs/runbooks/agent-dev-install.md`.
6. Audit events for token created/revoked and device enrolled.

**Acceptance:**
- Fresh VM: create a token → run the install script → the device appears **online** within 10 s
- Stop the service → **offline** within ~10 s (clean close). Unplug the VM's network → **offline** within 5 min (staleness).
- Restart the service or redeploy the Worker → the agent reconnects automatically with backoff
- A revoked or expired token can't enroll. A bad device secret gets a 401 and the agent stops retrying.
- Tests for all of the above that can be automated

### M3 — Live screen viewing (first objective complete)
**Goal:** click **View** and see the device's screen live.

Tasks:
1. Protocol: all `session.*` and `signal.*` messages.
2. Server: `POST /sessions` (ticket + STUN `iceServers`), viewer WebSocket route, DeviceHub relay + single-session rules, `remote_sessions` + audit writes.
3. Agent Service: `SessionCoordinator`, `HelperLauncher` (§8.5), `PipeServer`, `HelperSupervisor`.
4. Agent Desktop: `PipeClient`, `DxgiScreenCapturer`, the encoder/transport chosen in ADR-0006 (rewritten properly), `PeerSession`, `SessionIndicatorWindow`.
5. Web: `/devices/:id/view` with the state machine, stats overlay and rejection messages.
6. Delete `spikes/PixelPipeline`.

**Acceptance:**
- From the device list, **View** shows the live screen of a Windows 11 VM and of one physical PC on the LAN, meeting the §8.6 targets
- Indicator is visible on the endpoint during the session and absent from the captured stream
- Disconnect from the viewer ends the session within 2 s. The helper process exits. A `remote_sessions` row has `ended_at` and `end_reason`.
- Stopping the service mid-session ends the session gracefully on the viewer with a clear message
- A second concurrent viewer gets a clear "busy" message. No signed-in user gives a clear "No one is signed in" message.
- No frame data passes through Cloudflare (verified by DO request counts staying flat during a session)

### M4 — Remote input (next)
Data channel `input` (reliable, ordered), mouse (absolute coordinates normalized 0–1 → mapped to the display), keyboard (`KeyboardEvent.code` → scan codes via `SendInput`), view-only/control toggle in the viewer, input-enabled flag in the audit log.

### M5 — Hardening (next)
TURN via Cloudflare Realtime (short-lived credentials generated server-side per session), secure-desktop/UAC/login-screen support, multi-monitor selection, viewer auto-reconnect, device-secret rotation, device revoke kicking live sockets, rate limiting on enroll/session endpoints, MSI (WiX) + code-signing plan, agent auto-update design ADR.

---

## 13. Local development (outline for `docs/runbooks/local-dev.md`)

1. Prerequisites: Node (Active LTS) + pnpm via Corepack, .NET 10 SDK, Wrangler (dev dependency), Git, a Windows 11 test VM (Hyper-V on the home server is ideal).
2. `pnpm install`
3. `cp apps/server/.dev.vars.example apps/server/.dev.vars` and fill in the values
4. `pnpm --filter server db:migrate:local` (applies D1 migrations locally)
5. `pnpm dev` runs the Worker + built dashboard on `http://localhost:8787`. Use `--ip 0.0.0.0` so the VM can reach it.
6. On the VM: `apps/agent/scripts/install-dev.ps1 -ServerUrl http://<dev-machine-ip>:8787 -EnrollmentToken <token>`
7. Logs: `wrangler dev` console for the server, `C:\ProgramData\CtrlSmart\logs\` on the VM.

---

## 14. ADRs to create in M0

| # | Title | Decision (summary) |
|---|---|---|
| 0001 | Monorepo and tooling | pnpm workspaces, Biome, Vitest, .NET 10 with central package management, GitHub Actions |
| 0002 | Hosting on Cloudflare | Workers + SQLite-backed Durable Objects + D1 + static assets. `core/` stays platform-free for portability. |
| 0003 | Media path | WebRTC peer-to-peer. Server does signaling only. Agent is the offerer. STUN now, TURN in M5. |
| 0004 | Agent process model | LocalSystem service in Session 0 + per-session SYSTEM helper in the user session, linked by a SYSTEM-only named pipe |
| 0005 | Authentication model | Cloudflare Access + JWT verification for technicians. Enrollment tokens → hashed device secrets for agents. HMAC tickets for viewer sockets. |
| 0006 | Video transport and encoder | *Written at the end of M1 from spike measurements* |

**`docs/decisions/_template.md`:**

````markdown
# ADR-NNNN: Title

- **Status:** Proposed | Accepted | Superseded by ADR-XXXX
- **Date:** YYYY-MM-DD

## Context
What problem or force makes this decision necessary? What constraints apply?

## Decision
What we're doing, stated plainly.

## Alternatives considered
- Option — why not

## Consequences
What gets easier, what gets harder, what we must now do or watch.
````

---

## 15. `CLAUDE.md` (create at repo root, verbatim)

````markdown
# CtrlSmart — Rules for AI coding sessions

CtrlSmart is an RMM. Current goal: device list + live remote screen viewing.
Full spec: `docs/project-brief.md`. Architecture: `docs/architecture.md`. Protocol: `docs/protocol.md`.

## Before writing code
- Read the relevant section of `docs/project-brief.md` and any ADR in `docs/decisions/` touching the area.
- Work only on the current milestone (see §12 of the brief). Don't build ahead.
- If the spec is ambiguous or seems wrong: stop and ask. Don't guess, don't silently deviate.

## Hard rules
- Video/screen data NEVER passes through the Worker or Durable Objects.
- `apps/server/src/core/` is pure: no `Env`, no `cloudflare:*`, no db imports.
- Durable Object classes are thin shells; decisions live in `core/`.
- Every external input is schema-validated (HTTP, WebSocket, named pipe, config, env).
- Protocol changes = TS schema + C# record + fixture + `docs/protocol.md`, same PR.
- Schema changes = new numbered migration. Never edit an applied migration.
- No new dependency, protocol change, security change, or data-model change without an ADR.
- No secrets, tokens, or device secrets in code, fixtures, or logs.
- Native Windows interop only via CsWin32 or Vortice; handles in SafeHandle/IDisposable.
- No `any` (TS). No warnings (C# builds with warnings-as-errors). No `async void`, `.Result`, `.Wait()`.

## Style
- One responsibility per file (~300 lines soft cap), functions ~40 lines.
- Organize by feature. No `utils`/`helpers`/`misc` dumping grounds.
- No dead code, no commented-out code, no TODO without an issue number: `TODO(#12)`.
- Comments explain why, not what. Public APIs have doc comments.
- Named constants with units: `HEARTBEAT_INTERVAL_MS`, `HelperReadyTimeout`.
- Don't reformat or refactor code unrelated to the task.

## Commands
- JS: `pnpm lint` · `pnpm typecheck` · `pnpm test` · `pnpm dev`
- Agent: `cd apps/agent && dotnet build -warnaserror && dotnet test`

## Finishing a task
- All of the above commands pass.
- Tests added/updated for new behavior.
- Docs/ADRs updated if the change touches architecture, protocol, security, or data model.
- Summarize: what changed, why, how it was tested, anything left for follow-up (with issue refs).
````

---

## 16. Open questions (decide before or during M0)

1. ~~**Domain name** for `app.` / `agent.` hostnames (needed for Access and custom hostnames in M2).~~ **Decided:** `ctrlsmart.com` (DNS already on Cloudflare): `app.ctrlsmart.com`, `agent.ctrlsmart.com`.
2. **License:** private/all-rights-reserved for now, or open source later? This affects dependency licensing choices.
3. ~~**Repo hosting:** GitHub private repo assumed (CI is GitHub Actions).~~ **Decided:** private GitHub repo `SaiTheFox/CtrlSmart`.
4. **Test hardware:** which VM(s) and physical machine(s) count as the M3 acceptance targets.
5. **Indicator wording and position** on the endpoint during sessions.

---

## 17. Glossary

| Term | Meaning |
|---|---|
| **RMM** | Remote Monitoring & Management |
| **Agent** | CtrlSmart software installed on a managed device |
| **Service** | The always-on agent process (Session 0, LocalSystem) |
| **Desktop helper** | Per-session agent process running in the user's session |
| **DeviceHub** | The Durable Object holding one device's live connection and relaying signaling |
| **Signaling** | Exchange of WebRTC offer/answer/ICE candidates so two peers can connect |
| **STUN / TURN** | NAT traversal: STUN discovers public addresses; TURN relays media when direct fails |
| **Session 0** | The isolated Windows session where services run, with no access to user desktops |
| **Ticket** | Short-lived signed token authorizing one viewer WebSocket for one session |
| **ADR** | Architecture Decision Record |
