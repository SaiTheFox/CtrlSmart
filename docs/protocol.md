# Protocol

Every message between agent ↔ server ↔ viewer is JSON in one envelope.

- **Source of truth:** `packages/protocol` (TypeScript + zod).
- **C# mirror:** `apps/agent/src/CtrlSmart.Agent.Protocol`, written by hand.
- **Kept in sync by shared fixtures:** `packages/protocol/fixtures/<type>.json`, one per message type. The TypeScript tests parse every fixture; the C# tests read every fixture into the typed records and write it back unchanged.

Update this document in the same PR as any protocol change.

## Envelope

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
| `type` | string | Lowercase dot-case `family.action` (or one word, e.g. `error`). Must exist in `message-types.ts` / `MessageTypes.cs`. |
| `id` | string (UUID v4) | Unique per message. Used to correlate `error` replies and in logs. |
| `sessionId` | string (UUID v4), optional | Required for all `session.*` and `signal.*` messages. |
| `payload` | object | Validated against the schema for `type`. |

**Heartbeats** are the literal text frames `ping` and `pong`, deliberately outside the envelope so the Durable Object auto-response can answer without waking.

## Message catalog

| Type | Direction | Payload | Since |
|---|---|---|---|
| `error` | Any | `code`, `message`, `refId?` (the `id` being replied to) | M0 |
| `agent.hello` | Agent → Server | `agentVersion`, `hostname`, `osName`, `osVersion`, `osBuild` | M2 |
| `server.welcome` | Server → Agent | `deviceId`, `serverTime`, `heartbeatIntervalSec` | M2 |
| `session.request` | Server → Agent | `technician { email, displayName }`, `iceServers[] { urls[], username?, credential? }` | M3 |
| `session.accepted` | Agent → Server → Viewer | `display { width, height }` (size of the video sent, after any downscale) | M3 |
| `session.rejected` | Agent/Server → Viewer | `reason`: `no_interactive_session` \| `helper_failed` \| `busy` \| `agent_offline` \| `policy_denied` | M3 |
| `signal.offer` | Agent → Server → Viewer | `sdp` (1 B – 64 KiB) | M3 |
| `signal.answer` | Viewer → Server → Agent | `sdp` (1 B – 64 KiB) | M3 |
| `signal.ice` | Both ways | `candidate`, `sdpMid`, `sdpMLineIndex`, all present and nullable (`candidate: null` = end of candidates) | M3 |
| `session.end` | Any → others | `reason`: `viewer_closed` \| `agent_closed` \| `timeout` \| `error` \| `revoked` | M3 |
| `session.control` | Viewer → Server → Agent | `enabled`: boolean. Switches remote control on or off; every session starts view-only (ADR-0009). | M4 |
| `session.command` | Viewer → Server → Agent | `command`: `ctrl_alt_del` \| `lock` \| `sign_out` \| `restart` \| `shut_down`. Runs one command on the endpoint, only while control is on (ADR-0012). | M5 |

All `session.*` and `signal.*` messages carry `sessionId`. The agent offers and the viewer answers: the agent is the side with the media track (ADR-0006).

### Input (data channel, viewer → agent)

Mouse and keyboard input travels peer to peer over the session's WebRTC data channel `input` (reliable, ordered), which the agent creates before its offer. It never reaches the server: the DeviceHub drops `input.*` on the WebSocket. Each data channel message is one envelope of the format above, without `sessionId` (the channel belongs to one session). The agent applies input only while the session's control is on (`session.control`), and releases every key and button it holds when control goes off, on `input.release`, or when the channel or session ends. Design: ADR-0009.

| Type | Payload |
|---|---|
| `input.move` | `x`, `y`: 0–1, the pointer position as a fraction of the shared screen; (0, 0) is the top left |
| `input.button` | `button`: `left` \| `middle` \| `right` \| `back` \| `forward`; `pressed`: boolean. Acts at the current position: the viewer sends `input.move` first. |
| `input.wheel` | `dx`, `dy`: integers, −1200 to 1200, in Windows wheel units (120 = one notch). Positive `dy` scrolls down, positive `dx` right, as `WheelEvent`. |
| `input.key` | `code`: a `KeyboardEvent.code` value (1–32 letters or digits, e.g. `KeyA`, `ShiftLeft`); `pressed`: boolean. Mapped to a scan code, so it names a physical key. |
| `input.release` | (empty object) Release everything held, e.g. when the viewer loses focus. |
| `input.text` | `text`: 1–4000 UTF-16 code units. Typed as characters, not keys, so the result does not depend on either side's keyboard layout ("paste as keystrokes", ADR-0012). Line breaks (`\n`, `\r\n` or `\r`) press Enter and tabs press Tab; other control characters are skipped. The agent types about 2,000 characters a second and queues at most 16,000; text beyond that is dropped. Turning control off stops typing. |

The agent ignores, and logs, input that fails validation or names a key it does not know. Input over the data channel gets no `error` reply.

### Relay rules (DeviceHub)

The server relays a message only between the agent and the viewer of the device's **one active session**, only in the direction the catalog lists, and only when its `sessionId` matches that session (and, for a viewer, the session its ticket admitted). Anything else is dropped and logged. `agent.hello` and `error` from the agent are handled by the server, never relayed. `session.command` is relayed only while the session's control is on, as the last relayed `session.control` set it. Logic: `apps/server/src/core/signaling/relay.ts`.

### Session lifecycle

1. The technician calls `POST /api/devices/:id/sessions`. The server writes a `remote_sessions` row (`requested_at`) and returns a one-time ticket (60 s).
2. The viewer opens `GET /api/devices/:id/signal?ticket=…` (WebSocket). The DeviceHub admits each ticket once. If another session is active it replies `session.rejected { busy }`; if the agent is not connected, `session.rejected { agent_offline }`. Otherwise it sends `session.request` to the agent.
3. The agent replies `session.accepted` (helper running) or `session.rejected`. **`started_at` is recorded when `session.accepted` arrives**: the protocol has no "media flowing" message, so acceptance is the start.
4. Offer, answer and ICE are relayed until WebRTC connects; video then flows peer to peer and never touches the server.
5. The viewer may send `session.control` at any time. The server relays it to the agent, sets `input_enabled` on the `remote_sessions` row the first time it is enabled, and records each change as a `session.control_changed` audit event. While control is on, the viewer may send `session.command`; the server relays it and records a `session.command_sent` audit event with the command. The agent checks control again before acting.
6. Either side sends `session.end`, or a socket closes. When the viewer's socket closes the server sends `session.end { viewer_closed }` to the agent. When the agent's socket closes it sends `session.end { agent_closed }` to the viewer. `ended_at` and `end_reason` are recorded once; rejections are stored as `rejected:<reason>`.

### `error` codes

`code` is an open string on the wire, so an older receiver can still read an `error` that carries a code added later. Known codes:

| Code | Meaning |
|---|---|
| `invalid_message` | The message failed envelope or payload validation. |

**Heartbeat timing:** the agent sends `ping` every `heartbeatIntervalSec` (30 s, from `server.welcome`). The DeviceHub checks every 2 minutes and disconnects an agent it has not heard from in 90 s, then marks the device offline.

## Rules

- **Unknown `type`:** log a warning and ignore it. Never crash, never reply with an error.
- **Invalid envelope or payload:** reply `error` with code `invalid_message` (with `refId` set to the message's `id` when it was readable), then ignore the message.
- **Unknown fields are tolerated.** Schemas are not strict, because additive changes do not bump `v`.
- **Additive changes** (a new optional field, a new message type, a new error code) keep `v` the same.
- **Breaking changes** (rename, remove, change meaning) bump `v` and need an ADR plus a migration note.
- JSON field names are `camelCase`. Timestamps are integer Unix epoch **milliseconds**. IDs are UUID v4 strings.

`parseMessage()` in `packages/protocol` implements the first three rules: it returns `ok`, `unknown_type` or `invalid` (with the `refId` to use).

## Service ⇄ helper pipe (agent-internal)

On the endpoint, the service and the desktop helper talk over a per-session named pipe (ADR-0004, ADR-0008). The server never sees this traffic.

- **Framing:** a 4-byte little-endian length, then that many bytes of UTF-8 JSON holding a normal envelope (this document's format and schemas). At most 1 MiB per frame. A bad length or a truncated header ends the session.
- **Order:** the service sends the `session.request` it received. The helper's first message must be `ipc.ready` for the same `sessionId`, within 10 s. Only then does the service send `session.accepted` to the server.
- **Helper → service** after `ipc.ready`: only `signal.offer`, `signal.ice` and `session.end`, with the session's `sessionId`. Anything else is dropped and logged.
- **Service → helper:** `session.request`, `signal.answer`, `signal.ice`, `session.control`, `session.command` (only `lock`, which must run in the user's session; the service runs the other commands itself), `session.end`.
- The service sends the server exactly one terminal message per session (`session.rejected` or `session.end`), whichever way the helper ends.

| Type | Direction | Payload |
|---|---|---|
| `ipc.ready` | Helper → Service | `display { width, height }`: the size of the video the helper will send. Sent once capture, encoder and peer are ready. |

`ipc.*` messages are defined only in C# (`CtrlSmart.Agent.Core/Ipc`), have no fixture in `packages/protocol`, and must never be sent to the server.

## HTTP API

Request and response bodies are schemas in `packages/protocol/src/api/`, so the dashboard, the agent and the server share one definition. Every non-2xx response is `{ "error": { "code", "message" } }`. The server's codes are listed in `apps/server/src/lib/errors.ts`, and clients must handle codes they do not know.

**Dashboard (`app.ctrlsmart.com`, Cloudflare Access JWT required):**

| Method and path | Body → response | Errors |
|---|---|---|
| `GET /api/health` | → `{ ok, version }` (no auth) | |
| `GET /api/devices` | → `{ devices: DeviceSummary[] }` | |
| `GET /api/devices/:id` | → `{ device: DeviceSummary }` | `device_not_found` |
| `GET /api/enrollment-tokens` | → `{ tokens: EnrollmentTokenSummary[] }` | |
| `POST /api/enrollment-tokens` | `{ label, maxUses (1–50), expiresInHours (1–168) }` → 201 `{ token, plaintext }`. The plaintext is returned only here. | `validation_failed` |
| `DELETE /api/enrollment-tokens/:id` | → 204 (also when already revoked) | `enrollment_token_not_found` |
| `POST /api/devices/:id/sessions` | → 201 `{ sessionId, ticket, iceServers }` | `device_not_found`, `device_offline` |
| `GET /api/agent-installer` | → `{ installer: AgentInstaller \| null }`: the highest version uploaded (ADR-0010) | |
| `GET /api/agent-installer/:fileName` | → the MSI as an attachment (`application/x-msi`). `fileName` must match `CtrlSmart.Agent-<x.y.z>-x64.msi`. | `installer_not_found` |
| `POST /api/agent-installer/download` | Form post (`application/x-www-form-urlencoded`), `token=<plaintext>` (base64url, 16–128 characters), from the dashboard's own origin → the newest MSI as `CtrlSmart.Agent-<x.y.z>-x64_<token>.msi`, `Cache-Control: no-store`. Running it enrolls with that token (ADR-0011). | `cross_origin_request` (403), `validation_failed`, `enrollment_token_invalid` (revoked, expired or used up), `installer_not_found` |
| `GET /api/devices/:id/signal?ticket=` | WebSocket upgrade. The ticket is the authentication, because browsers cannot set headers on WebSockets (ADR-0005). | `upgrade_required`, `ticket_invalid`, `ticket_used` |

**Agent (`agent.ctrlsmart.com`):**

| Method and path | Auth | Body → response | Errors |
|---|---|---|---|
| `POST /agent/v1/enroll` | Enrollment token in the body | `agent.hello` payload fields plus `enrollmentToken` → 201 `{ deviceId, deviceSecret }` | `validation_failed`, `enrollment_token_invalid` |
| `GET /agent/v1/connect` | `Authorization: Bearer <deviceId>.<deviceSecret>` | WebSocket upgrade; the agent sends `agent.hello` first and gets `server.welcome` | `upgrade_required`, `unauthorized` |

Each hostname serves only its own prefix: `/api/*` returns 404 on the agent hostname and `/agent/*` returns 404 on the app hostname (`APP_HOSTNAME`, `AGENT_HOSTNAME`).

## Adding or changing a message

All in the same PR:

1. **TypeScript:** schema in `packages/protocol/src/messages/<family>.ts`, type string in `message-types.ts`, add the schema to the union in `message.ts`, export from `index.ts`.
2. **Fixture:** `packages/protocol/fixtures/<type>.json` with realistic values (never real secrets or personal data).
3. **C#:** payload record in `CtrlSmart.Agent.Protocol/Messages/`, constant in `MessageTypes.cs`, `[JsonSerializable]` in `ProtocolJsonContext.cs`, entry in `MessageCatalog.cs`. Optional fields get a default value (`= null`) and go last, or deserialization treats them as required.
4. **This document:** catalog row, payload, rules.
5. **ADR** if the change is breaking.

Both test suites fail if a message type has no fixture, or if a fixture does not round-trip through the C# records.
