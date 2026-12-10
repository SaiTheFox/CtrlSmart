import { cloudflareTest, readD1Migrations } from "@cloudflare/vitest-plugin";
import { defineConfig } from "vitest/config";

export default defineConfig(async () => {
  // Read on the Node side and handed to the Worker as a binding, so tests run
  // against the real migration files (see test/setup/apply-migrations.ts).
  const migrations = await readD1Migrations("./migrations");

  return {
    plugins: [
      cloudflareTest({
        wrangler: { configPath: "./wrangler.jsonc" },
        miniflare: {
          bindings: {
            TEST_MIGRATIONS: migrations,
            AUTH_MODE: "dev",
            APP_HOSTNAME: "",
            AGENT_HOSTNAME: "",
            SESSION_TICKET_SECRET: "test-ticket-secret-0123456789abcdef0123456789",
          },
        },
      }),
    ],
    test: {
      setupFiles: ["./test/setup/apply-migrations.ts"],
    },
  };
});
