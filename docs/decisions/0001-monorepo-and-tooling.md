# ADR-0001: Monorepo and tooling

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
CtrlSmart has three deliverables that share one wire contract: a Cloudflare Worker (TypeScript), a React dashboard (TypeScript) and a Windows agent (C#). The contract has to stay in sync across languages, and the project is built largely with AI assistance, so the tooling has to make the rules mechanical (lint, typecheck, layering checks, warnings-as-errors) rather than rely on review alone. The brief (§4) asks for the latest stable version of each tool at scaffold time, pinned.

## Decision
One repository.

**TypeScript side**
- **pnpm workspaces** (pnpm 12.28.0, pinned in `packageManager`). Workspace packages: `apps/server`, `apps/web`, `packages/*` and `tools`. Exact versions in every `package.json`; `pnpm-lock.yaml` committed; CI installs with `--frozen-lockfile`.
- pnpm's default one-day `minimumReleaseAge` stays on: brand-new releases are not picked up until they are a day old. Dependency install scripts are denied unless listed in `allowBuilds` in `pnpm-workspace.yaml` (currently `esbuild` and `workerd`, which fetch platform binaries).
- **TypeScript 7.0** (the native compiler) with the strict settings in `tsconfig.base.json`.
- **Biome 2.6** for lint and format (`biome ci` in CI). Markdown is excluded, so documents that must stay verbatim (`CLAUDE.md`, the brief, accepted ADRs) are never rewritten by the formatter.
- **Vitest 5.1** everywhere. Worker tests run inside workerd through **`@cloudflare/vitest-plugin`**, which is the new name of `@cloudflare/vitest-pool-workers` named in the brief. The old package is deprecated and supports only Vitest 4.
- **TanStack Query** is part of the decided stack but is added in M2, when the dashboard first fetches data, so M0 carries no unused dependency.
- `tools/` is a workspace package (not just loose scripts) so the layering checker has its own typecheck and tests. Its scripts run directly under Node's type stripping.

**.NET side** (`apps/agent`, not part of the pnpm workspace)
- **.NET 10 SDK** pinned in `global.json` (`rollForward: latestFeature`).
- **Central package management** (`Directory.Packages.props`) plus **NuGet lock files** (`packages.lock.json`, restored with `--locked-mode` in CI).
- `Microsoft.Extensions.*` packages use the latest **10.0.x** patch, not 11.x. 11.x belongs to .NET 11 (short-term support); 10.0.x stays on the .NET 10 LTS servicing line we chose the runtime for.
- **xUnit v3** running on **Microsoft Testing Platform** (opted into in `global.json`, as the .NET 10 SDK requires for xUnit v3 4.x). No VSTest packages.
- Classic `CtrlSmart.Agent.sln` as the brief specifies (the .NET 10 default would be `.slnx`).

**CI:** GitHub Actions, one Ubuntu job for TypeScript and one Windows job for the agent. Third-party actions are pinned to commit SHAs.

## Alternatives considered
- Separate repositories per app: the protocol contract and fixtures would need publishing and versioning between them. Too much overhead at this size.
- ESLint + Prettier: two tools and more config to keep consistent. Biome does both.
- Vitest 5 without the Workers plugin (plain Node): Durable Object and D1 behaviour would be mocked rather than real.
- `Microsoft.Extensions.*` 11.x: newest, but its support ends with .NET 11, before the .NET 10 runtime we target.
- VSTest runner for xUnit v3: not supported by xUnit v3 4.x under the .NET 10 SDK.

## Consequences
- One `pnpm install` and one `dotnet build` cover the repository. Protocol fixtures are shared on disk by both test suites.
- New contributors need pnpm 12. The Corepack bundled with Node 24.8 cannot launch pnpm 12, so `docs/runbooks/local-dev.md` explains installing it.
- A package published within the last day may install at an older version than expected. Pin explicitly or wait a day.
- Renovate/Dependabot-style updates must change versions in exactly one place: `package.json` (TS) or `Directory.Packages.props` (.NET), plus the regenerated lock file.
