# @ctrlsmart/web

The technician dashboard: a Vite + React + TypeScript single-page app. In production (and with the root `pnpm dev`) the Worker serves its build output as static assets.

## Run

| Command | What |
|---|---|
| `pnpm dev` | Vite with hot reload on <http://localhost:5173>; `/api` is proxied to the Worker on :8787 (run the root `pnpm dev` too) |
| `pnpm build` | Production build into `dist/` |
| `pnpm test` | Vitest |
| `pnpm typecheck` | `tsc --noEmit` |

## Folder map

```
src/
  main.tsx              Mounts the browser router
  app/                  Route table, paths, layout shell
  features/<feature>/   One folder per feature (devices, viewer, enrollment). Features never import each other's internals.
  shared/
    styles/             tokens.css (all colors, spacing, type), reset.css
    components/, api/   Added when a second feature needs something (not before)
test/
```

## Conventions

- Dark theme first. Every color, space and type size comes from `shared/styles/tokens.css`.
- Styles are CSS Modules next to their component.
- Accessible by default: real buttons and links, labelled landmarks, visible keyboard focus.
- No pixels or session data in `localStorage`.
