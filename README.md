# CtrlSmart

A lightweight RMM (Remote Monitoring & Management) platform. It is built to run at near-zero cost at small scale on Cloudflare, on an architecture that can grow into a production SaaS without a rewrite.

**First objective:** a technician signs in to the dashboard, sees the devices running the CtrlSmart agent with their online/offline status, clicks **View** and sees that device's screen live in the browser. Video goes peer-to-peer over WebRTC; the server never carries pixels.

**Status:** Milestone **M0** (scaffold and tooling) complete. Next: **M1**, a throwaway spike proving screen capture → WebRTC → browser. See §12 of the brief for the plan.

## Quick start

Prerequisites: Node 24, pnpm 12, .NET 10 SDK. Details in [docs/runbooks/local-dev.md](docs/runbooks/local-dev.md).

```powershell
pnpm install
```

```powershell
pnpm dev
```

Then open <http://localhost:8787>. Health check: <http://localhost:8787/api/health>.

Run all checks:

```powershell
pnpm lint; pnpm typecheck; pnpm test; pnpm check-core-imports
```

```powershell
cd apps/agent; dotnet build -warnaserror; dotnet test
```

## Repository map

| Path | What |
|---|---|
| [`apps/server`](apps/server) | Cloudflare Worker: HTTP API, auth, DeviceHub Durable Object, D1 migrations. Serves the dashboard. |
| [`apps/web`](apps/web) | Technician dashboard (Vite + React + TypeScript). |
| [`apps/agent`](apps/agent) | Windows agent (.NET 10): service + per-session desktop helper. Not part of the pnpm workspace. |
| [`packages/protocol`](packages/protocol) | The wire contract shared by server, web and (mirrored in C#) the agent. |
| [`tools`](tools) | Repository checks, e.g. `check-core-imports`. |
| [`docs`](docs) | Brief, architecture, protocol, security, ADRs, runbooks. |

## Documentation

- [Project brief](docs/project-brief.md): scope, architecture, standards and milestones. The source of truth.
- [Architecture](docs/architecture.md), [Protocol](docs/protocol.md), [Security](docs/security.md)
- [Decisions (ADRs)](docs/decisions)
- [Local development](docs/runbooks/local-dev.md)
- [CLAUDE.md](CLAUDE.md): rules for AI coding sessions.
