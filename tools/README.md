# @ctrlsmart/tools

Repository checks. Scripts run directly with Node's TypeScript type stripping, so they use `.ts` import paths and only erasable type syntax.

## check-core-imports

```powershell
pnpm check-core-imports
```

Fails if `apps/server/src/core/` or `apps/server/src/lib/` imports something the layering rules forbid (brief §5):

- `core/` may import only `core/`, `lib/`, `@ctrlsmart/protocol` and `zod`. Adding a package means editing `CORE_ALLOWED_PACKAGES` on purpose.
- `lib/` may import only `lib/` and packages that are not Cloudflare-specific.

The rules are in `check-core-imports/find-violations.ts` and tested in `test/`.
