# @ctrlsmart/server

The Cloudflare Worker. It serves the HTTP API, authenticates technicians and agents, routes WebSockets to the right **DeviceHub** Durable Object, stores records in **D1**, and serves the built dashboard (`apps/web/dist`) as static assets. It never carries video (brief §7.6).

## Run

Copy `.dev.vars.example` to `.dev.vars` once (it sets `AUTH_MODE=dev` and a local ticket secret). From the repository root, `pnpm dev` builds the dashboard and runs `wrangler dev` on <http://localhost:8787>. From this folder:

| Command | What |
|---|---|
| `pnpm dev` | `wrangler dev` (expects `../web/dist` to exist; the root `pnpm dev` builds it) |
| `pnpm test` | Vitest inside workerd via `@cloudflare/vitest-plugin`, with D1 migrations applied |
| `pnpm typecheck` | Regenerates `worker-configuration.d.ts` from `wrangler.jsonc`, then typechecks `src` and `test` |
| `pnpm build` | Bundles without deploying (`wrangler deploy --dry-run`) |
| `pnpm db:migrate:local` | Applies migrations to the local D1 database |

## Folder map

```
src/
  index.ts              Entry: builds the app, exports Durable Object classes. Nothing else.
  app.ts                Hono app: host guards, routes, not-found and error handling
  config.ts             Validated vars and secrets (AUTH_MODE, Access settings, hostnames, ticket secret)
  env.ts                Env type (generated from wrangler.jsonc by `wrangler types`)
  routes/               HTTP handlers: parse → authorize → call repos/core → respond
  durable-objects/      DeviceHub: sockets, storage, alarms. Thin shell over core/
  core/                 Pure decision logic. No Env, no cloudflare:*, no db (checked in CI)
    presence/           Heartbeat timing and staleness
    sessions/           One-session-per-device rules, viewer tickets, ICE servers
    signaling/          Which messages are relayed to whom
    hub/                Internal Worker → DeviceHub contract (paths, headers, socket data)
  db/                   D1 repositories, one per table
  auth/                 Access JWT verification, technician middleware, device credentials
  lib/                  Generic building blocks, each named for what it does (crypto, errors, logger, …)
migrations/             Numbered D1 migrations. Never edit an applied one.
test/                   Mirrors src/. setup/ applies migrations before each file.
```

## Configuration

| Name | Kind | Meaning |
|---|---|---|
| `AUTH_MODE` | var | `access` (production) or `dev`. `dev` signs every request in as `dev@localhost` and is refused on any host other than localhost. |
| `ACCESS_TEAM_DOMAIN` | var | e.g. `yourteam.cloudflareaccess.com`. Required when `AUTH_MODE=access`. |
| `ACCESS_AUD` | var | The Access application's audience tag. Required when `AUTH_MODE=access`. |
| `APP_HOSTNAME` / `AGENT_HOSTNAME` | var | Which host serves `/api/*` and which serves `/agent/*`. Empty disables the check (local dev). |
| `SESSION_TICKET_SECRET` | secret | 32+ random characters. Signs viewer tickets. `wrangler secret put SESSION_TICKET_SECRET`. |

A missing or invalid setting makes every authenticated request fail with `auth_misconfigured` instead of running with weaker checks.

## Conventions

- Every non-2xx response is `{ "error": { "code", "message" } }`. Codes live in `src/lib/errors.ts`. Throw `AppError` for expected failures; anything else becomes `internal_error` without leaking details.
- Log with `createLogger(component)` from `src/lib/logger.ts`. It writes one JSON object per line and redacts `authorization`, `ticket`, `deviceSecret` and `token` at any depth.
- `worker-configuration.d.ts` is generated from `wrangler.jsonc` by `pnpm typecheck` (gitignored). Run it once after cloning so your editor has the Worker types.
