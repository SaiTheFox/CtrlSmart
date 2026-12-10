# ADR-0002: Hosting on Cloudflare

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
The server's job is signaling, identity and records; it never carries video (brief §1). Most agents sit idle on a persistent WebSocket most of the time. The system should cost close to nothing at under ~25 devices, needs no servers to patch, and should be able to grow into a SaaS without a rewrite.

## Decision
Host the server on Cloudflare:
- **One Worker** (`apps/server`) serves the HTTP API, the viewer and agent WebSocket upgrades, and the built dashboard as static assets. `app.<domain>` and `agent.<domain>` both route to it; the Worker rejects paths that do not belong to the hostname.
- **DeviceHub**, a **SQLite-backed Durable Object**, one instance per device (`idFromName(deviceId)`), holds the agent's socket with the **WebSocket Hibernation API** and relays signaling. Heartbeats use `setWebSocketAutoResponse`, so they do not wake the object.
- **D1** stores devices, enrollment tokens, remote sessions and audit events. Schema changes go only through numbered migrations.
- **Portable seam:** `apps/server/src/core/` holds all decision logic and imports nothing Cloudflare-specific (no `Env`, no `cloudflare:*`, no db). `tools/check-core-imports` enforces this in CI.

## Alternatives considered
- A VPS or container running Node: always-on cost, patching, and idle WebSockets cost memory.
- AWS API Gateway WebSockets + Lambda + DynamoDB: workable, but per-connection-minute pricing and more moving parts for the same result.
- Cloudflare Pages for the dashboard: a separate deployable. Worker static assets serve it from the same Worker and hostname.

## Consequences
- Free-tier limits become design constraints (brief §7.6): no polling faster than 15 s, write status only on change, never route per-frame data through a Worker or Durable Object.
- Durable Object code must stay a thin shell over `core/` so the logic is unit-testable without the Workers runtime and movable to another host.
- Custom hostnames and Cloudflare Access need the domain to be a Cloudflare zone. `ctrlsmart.com` already is, so `app.ctrlsmart.com` and `agent.ctrlsmart.com` can be attached in M2 without moving DNS.
