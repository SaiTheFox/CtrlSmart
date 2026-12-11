# CtrlSmart

A lightweight RMM (Remote Monitoring & Management) platform. It is built to run at near-zero cost at small scale on Cloudflare, on an architecture that can grow into a production SaaS without a rewrite.

**First objective:** a technician signs in to the dashboard, sees the devices running the CtrlSmart agent with their online/offline status, clicks **View** and sees that device's screen live in the browser. Video goes peer-to-peer over WebRTC; the server never carries pixels.

**Status:** Milestones **M0–M4** are built: enrollment, the device list with live presence, live screen viewing, and remote mouse and keyboard control. Deployed by hand with the [deploy runbook](docs/runbooks/deploy.md). **M5** (hardening) has begun with the agent MSI: downloaded next to a new token, it carries the token and the server URL, so running it enrolls the machine ([installer runbook](docs/runbooks/agent-installer.md)). Signing is built in and waits for a certificate. See §12 of the brief for the plan.

## Quick start

Prerequisites: Node 24, pnpm 12, .NET 10 SDK. Details in [docs/runbooks/local-dev.md](docs/runbooks/local-dev.md).

```powershell
pnpm install
```

```powershell
Copy-Item apps/server/.dev.vars.example apps/server/.dev.vars; pnpm --filter server db:migrate:local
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
- Runbooks: [local development](docs/runbooks/local-dev.md), [install an agent](docs/runbooks/agent-dev-install.md), [deploy](docs/runbooks/deploy.md)
- [CLAUDE.md](CLAUDE.md): rules for AI coding sessions.
