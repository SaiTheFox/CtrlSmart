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

| Type | Direction | Payload | Milestone | Status |
|---|---|---|---|---|
| `error` | Any | `code`, `message`, `refId?` (the `id` being replied to) | M2 | **Defined (M0)** |
| `agent.hello` | Agent → Server | `agentVersion`, `hostname`, `osName`, `osVersion`, `osBuild` | M2 | Planned |
| `server.welcome` | Server → Agent | `deviceId`, `serverTime`, `heartbeatIntervalSec` | M2 | Planned |
| `session.request` | Server → Agent | `technician { email, displayName }`, `iceServers[]` | M3 | Planned |
| `session.accepted` | Agent → Server → Viewer | `display { width, height }` | M3 | Planned |
| `session.rejected` | Agent/Server → Viewer | `reason`: `no_interactive_session` \| `helper_failed` \| `busy` \| `agent_offline` \| `policy_denied` | M3 | Planned |
| `signal.offer` | Agent → Server → Viewer | `sdp` | M3 | Planned |
| `signal.answer` | Viewer → Server → Agent | `sdp` | M3 | Planned |
| `signal.ice` | Both ways | `candidate`, `sdpMid`, `sdpMLineIndex` (`candidate: null` = end of candidates) | M3 | Planned |
| `session.end` | Any → others | `reason`: `viewer_closed` \| `agent_closed` \| `timeout` \| `error` \| `revoked` | M3 | Planned |

### `error` codes

`code` is an open string on the wire, so an older receiver can still read an `error` that carries a code added later. Known codes:

| Code | Meaning |
|---|---|
| `invalid_message` | The message failed envelope or payload validation. |

## Rules

- **Unknown `type`:** log a warning and ignore it. Never crash, never reply with an error.
- **Invalid envelope or payload:** reply `error` with code `invalid_message` (with `refId` set to the message's `id` when it was readable), then ignore the message.
- **Unknown fields are tolerated.** Schemas are not strict, because additive changes do not bump `v`.
- **Additive changes** (a new optional field, a new message type, a new error code) keep `v` the same.
- **Breaking changes** (rename, remove, change meaning) bump `v` and need an ADR plus a migration note.
- JSON field names are `camelCase`. Timestamps are integer Unix epoch **milliseconds**. IDs are UUID v4 strings.

`parseMessage()` in `packages/protocol` implements the first three rules: it returns `ok`, `unknown_type` or `invalid` (with the `refId` to use).

## Adding or changing a message

All in the same PR:

1. **TypeScript:** schema in `packages/protocol/src/messages/<family>.ts`, type string in `message-types.ts`, add the schema to the union in `message.ts`, export from `index.ts`.
2. **Fixture:** `packages/protocol/fixtures/<type>.json` with realistic values (never real secrets or personal data).
3. **C#:** payload record in `CtrlSmart.Agent.Protocol/Messages/`, constant in `MessageTypes.cs`, `[JsonSerializable]` in `ProtocolJsonContext.cs`, entry in `MessageCatalog.cs`. Optional fields get a default value (`= null`) and go last, or deserialization treats them as required.
4. **This document:** catalog row, payload, rules.
5. **ADR** if the change is breaking.

Both test suites fail if a message type has no fixture, or if a fixture does not round-trip through the C# records.
