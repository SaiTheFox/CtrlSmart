/**
 * Worker bindings. The interface is generated from wrangler.jsonc by
 * `wrangler types` into worker-configuration.d.ts (run by `pnpm typecheck`),
 * so the config file stays the single source of truth for binding names.
 */
export type Env = Cloudflare.Env;
