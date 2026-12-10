# Runbook: local development

What works today (M0): the Worker with `/api/health`, the placeholder dashboard, all tests, and the agent service in console mode. Steps for enrollment and running the agent on a VM arrive with M2 (`docs/runbooks/agent-dev-install.md`).

## 1. Prerequisites

| Tool | Version | Notes |
|---|---|---|
| Node.js | 24.x (Active LTS), see `.nvmrc` | Keep it on the latest 24.x patch for security fixes. |
| pnpm | 12.28.0, see `packageManager` in `package.json` | See below. |
| .NET SDK | 10.0.401 or a later 10.0 feature band, see `apps/agent/global.json` | Windows only (the agent targets `net10.0-windows`). |
| Git | any recent | |
| Windows 11 test VM | | Needed from M2 to run the agent as a service. Hyper-V on the home server is ideal. |

Wrangler is a dev dependency of `apps/server`; there is nothing to install globally.

### Installing pnpm 12

pnpm 12 ships as a native binary. The Corepack bundled with Node 24.8 (Corepack 0.34) cannot launch it (`Cannot find module …\pnpm\12.28.0\bin\pnpm.cjs`). Either of these works; the first is simplest:

```powershell
npm install --global pnpm@12.28.0
```

or update Corepack, then enable pnpm through it (in an elevated PowerShell if Node is installed under `C:\Program Files`):

```powershell
npm install --global corepack@latest
```

```powershell
corepack enable pnpm
```

Once any pnpm 12 is on your PATH, it switches itself to the exact version in `packageManager`.

## 2. Install

```powershell
pnpm install
```

pnpm refuses to run dependency install scripts that are not allow-listed in `pnpm-workspace.yaml` (`allowBuilds`). If an install stops with `ERR_PNPM_IGNORED_BUILDS` after adding a dependency, decide whether that package really needs its script and record the decision there.

## 3. Run the Worker and dashboard

```powershell
pnpm dev
```

This builds `apps/web` once, then runs `wrangler dev` on <http://localhost:8787>:

- <http://localhost:8787/> redirects to `/devices` (placeholder page).
- <http://localhost:8787/api/health> returns `{"ok":true,"version":"0.1.0"}`.

Local D1 data lives in `apps/server/.wrangler/` (gitignored). Apply migrations to it with:

```powershell
pnpm --filter server db:migrate:local
```

For UI work with hot reload, keep `pnpm dev` running and start Vite in a second terminal. It serves on <http://localhost:5173> and proxies `/api` to the Worker:

```powershell
pnpm --filter web dev
```

To reach the Worker from a VM (M2 onward), pass `--ip 0.0.0.0` to wrangler: `pnpm --filter server dev --ip 0.0.0.0`.

Local secrets will live in `apps/server/.dev.vars` (gitignored), copied from `apps/server/.dev.vars.example` when the first secret is introduced (M2/M3).

## 4. Check before you push

These are what CI runs:

```powershell
pnpm lint
```

```powershell
pnpm typecheck
```

```powershell
pnpm test
```

```powershell
pnpm check-core-imports
```

`pnpm format` applies formatting and safe lint fixes.

## 5. Agent

```powershell
cd apps/agent; dotnet build -warnaserror; dotnet test
```

Run the service in console mode (no install, no admin needed). Stop it with Ctrl+C:

```powershell
dotnet run --project apps/agent/src/CtrlSmart.Agent.Service
```

It logs to the console and to `C:\ProgramData\CtrlSmart\logs\service-yyyyMMdd.log` (JSON lines, one file per day, 7 days kept).

## 6. Logs

- Server: the `wrangler dev` console. Each log line is one JSON object.
- Agent: `C:\ProgramData\CtrlSmart\logs\` (on the VM from M2).
