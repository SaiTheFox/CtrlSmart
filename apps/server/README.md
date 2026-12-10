# @ctrlsmart/server

The Cloudflare Worker. It serves the HTTP API, authenticates technicians and agents, routes WebSockets to the right **DeviceHub** Durable Object, stores records in **D1**, and serves the built dashboard (`apps/web/dist`) as static assets. It never carries video (brief §7.6).

## Run

From the repository root, `pnpm dev` builds the dashboard and runs `wrangler dev` on <http://localhost:8787>. From this folder:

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
  app.ts                Hono app: middleware, routes, not-found and error handling
  env.ts                Env type (generated from wrangler.jsonc by `wrangler types`)
  routes/               HTTP handlers: parse → call service → respond
  durable-objects/      Thin shells over core/: sockets, storage, alarms
  core/                 Pure decision logic. No Env, no cloudflare:*, no db (checked in CI)
  db/                   D1 repositories, one per aggregate
  auth/                 Access JWT and device credential verification
  lib/                  Generic helpers, each named for what it does (errors, logger, …)
migrations/             Numbered D1 migrations. Never edit an applied one.
test/                   Mirrors src/. setup/ applies migrations before each file.
```

`core/`, `db/` and `auth/` arrive with M2.

## Conventions

- Every non-2xx response is `{ "error": { "code", "message" } }`. Codes live in `src/lib/errors.ts`. Throw `AppError` for expected failures; anything else becomes `internal_error` without leaking details.
- Log with `createLogger(component)` from `src/lib/logger.ts`. It writes one JSON object per line and redacts `authorization`, `ticket`, `deviceSecret` and `token` at any depth.
- `worker-configuration.d.ts` is generated from `wrangler.jsonc` by `pnpm typecheck` (gitignored). Run it once after cloning so your editor has the Worker types.
