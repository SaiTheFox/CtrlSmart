# CtrlSmart — Rules for AI coding sessions

CtrlSmart is an RMM. Current goal: device list + live remote screen viewing.
Full spec: `docs/project-brief.md`. Architecture: `docs/architecture.md`. Protocol: `docs/protocol.md`.

## Before writing code
- Read the relevant section of `docs/project-brief.md` and any ADR in `docs/decisions/` touching the area.
- Work only on the current milestone (see §12 of the brief). Don't build ahead.
- If the spec is ambiguous or seems wrong: stop and ask. Don't guess, don't silently deviate.

## Hard rules
- Video/screen data NEVER passes through the Worker or Durable Objects.
- `apps/server/src/core/` is pure: no `Env`, no `cloudflare:*`, no db imports.
- Durable Object classes are thin shells; decisions live in `core/`.
- Every external input is schema-validated (HTTP, WebSocket, named pipe, config, env).
- Protocol changes = TS schema + C# record + fixture + `docs/protocol.md`, same PR.
- Schema changes = new numbered migration. Never edit an applied migration.
- No new dependency, protocol change, security change, or data-model change without an ADR.
- No secrets, tokens, or device secrets in code, fixtures, or logs.
- Native Windows interop only via CsWin32 or Vortice; handles in SafeHandle/IDisposable.
- No `any` (TS). No warnings (C# builds with warnings-as-errors). No `async void`, `.Result`, `.Wait()`.

## Style
- One responsibility per file (~300 lines soft cap), functions ~40 lines.
- Organize by feature. No `utils`/`helpers`/`misc` dumping grounds.
- No dead code, no commented-out code, no TODO without an issue number: `TODO(#12)`.
- Comments explain why, not what. Public APIs have doc comments.
- Named constants with units: `HEARTBEAT_INTERVAL_MS`, `HelperReadyTimeout`.
- Don't reformat or refactor code unrelated to the task.

## Commands
- JS: `pnpm lint` · `pnpm typecheck` · `pnpm test` · `pnpm dev`
- Agent: `cd apps/agent && dotnet build -warnaserror && dotnet test`

## Finishing a task
- All of the above commands pass.
- Tests added/updated for new behavior.
- Docs/ADRs updated if the change touches architecture, protocol, security, or data model.
- Summarize: what changed, why, how it was tested, anything left for follow-up (with issue refs).
