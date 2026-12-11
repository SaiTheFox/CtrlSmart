# Runbook: local development

Everything up to M3 runs on one Windows machine: the Worker and dashboard (signed in as a local developer), enrollment, the agent in console mode, and live viewing of this machine's own screen. Installing the agent as a service on other machines: [agent-dev-install.md](agent-dev-install.md). Deploying: [deploy.md](deploy.md).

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

Once: copy the local settings (dev sign-in, no host split, a local ticket secret) and create the local database. Run the migration command again whenever a migration is added.

```powershell
Copy-Item apps/server/.dev.vars.example apps/server/.dev.vars
```

```powershell
pnpm --filter server db:migrate:local
```

Then:

```powershell
pnpm dev
```

This builds `apps/web` once, then runs `wrangler dev` on <http://localhost:8787>:

- <http://localhost:8787/> redirects to `/devices`. Every request is signed in as `dev@localhost` (`AUTH_MODE=dev`, refused on any host but localhost).
- <http://localhost:8787/api/health> returns `{"ok":true,"version":"0.1.0"}`.

Local D1 data lives in `apps/server/.wrangler/` (gitignored), and so does the local R2 bucket. To try the Enrollment page's installer download, build an MSI for the local Worker (`build-msi.ps1 -ServerUrl http://localhost:8787`, see [agent-installer.md](agent-installer.md)) and put it there:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler r2 object put ctrlsmart-installers/agent/CtrlSmart.Agent-0.1.0-x64.msi --file "apps\agent\artifacts\installer\CtrlSmart.Agent-0.1.0-x64.msi" --content-type application/x-msi --local
```

To try the whole flow on this machine: create a token on **Enrollment**, enroll and run the agent with `--dev-data-dir` and `--helper-path` as shown in `apps/agent/README.md`, then press **View**.

For UI work with hot reload, keep `pnpm dev` running and start Vite in a second terminal. It serves on <http://localhost:5173> and proxies `/api` to the Worker:

```powershell
pnpm --filter web dev
```

To reach the Worker from a VM, pass `--ip 0.0.0.0` to wrangler: `pnpm --filter server dev --ip 0.0.0.0`.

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

Run the agent in console mode, without installing or admin rights, using `--dev-data-dir`: see `apps/agent/README.md`. It logs to the console and to `<dev-data-dir>\logs\` (JSON lines, one file per day, 7 days kept). Stop it with Ctrl+C.

## 6. Logs

- Server: the `wrangler dev` console. Each log line is one JSON object.
- Agent: `<dev-data-dir>\logs\` in console mode, `C:\ProgramData\CtrlSmart\logs\` when installed. `service-*.log` comes from the service, `desktop-*.log` from the per-session helper.
