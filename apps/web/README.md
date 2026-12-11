# @ctrlsmart/web

The technician dashboard: a Vite + React + TypeScript single-page app. In production (and with the root `pnpm dev`) the Worker serves its build output as static assets.

## Run

| Command | What |
|---|---|
| `pnpm dev` | Vite with hot reload on <http://localhost:5173>; `/api` (including the viewer's signaling WebSocket) is proxied to the Worker on :8787 (run the root `pnpm dev` too) |
| `pnpm build` | Production build into `dist/` |
| `pnpm test` | Vitest |
| `pnpm typecheck` | `tsc --noEmit` |

## Folder map

```
src/
  main.tsx              Mounts the query client and the browser router
  app/                  Route table, paths, layout shell
  features/<feature>/   One folder per feature. Features never import each other's internals.
    devices/            Device list (refreshes every 15 s)
    enrollment/         Create, list and revoke enrollment tokens
    viewer/             Live screen (/devices/:id/view): one session state machine the page renders from,
                        signaling-client (WebSocket only), peer-connection (RTCPeerConnection only),
                        wired by use-remote-session; stats overlay from getStats();
                        input/ sends mouse and keyboard over the agent's data channel while control is on
  shared/
    api/                apiRequest (validates every response against packages/protocol), ApiError, query client
    format/             Display formatting (relative time)
    styles/             tokens.css (all colors, spacing, type), reset.css, page and button modules
test/                   Vitest. Pages render with renderToString and a pre-filled query client (test/render.tsx).
```

## Conventions

- Dark theme first. Every color, space and type size comes from `shared/styles/tokens.css`.
- Styles are CSS Modules next to their component; styles more than one feature uses live in `shared/styles/*.module.css`.
- Server data goes through TanStack Query hooks in the feature (`use-*.ts`) and `apiRequest`, never raw `fetch` in components.
- Accessible by default: real buttons and links, labelled landmarks, visible keyboard focus.
- No pixels or session data in `localStorage`.
