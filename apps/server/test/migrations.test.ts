import { env } from "cloudflare:workers";
import { describe, expect, it } from "vitest";

const EXPECTED_TABLES = ["audit_events", "devices", "enrollment_tokens", "remote_sessions"];

describe("D1 migrations", () => {
  it("create every table in the initial schema", async () => {
    const { results } = await env.DB.prepare(
      "SELECT name FROM sqlite_master WHERE type = 'table' AND name IN (?, ?, ?, ?) ORDER BY name",
    )
      .bind(...EXPECTED_TABLES)
      .all<{ name: string }>();

    expect(results.map((row) => row.name)).toEqual(EXPECTED_TABLES);
  });

  it("enforce the devices.status check constraint", async () => {
    const insert = env.DB.prepare(
      `INSERT INTO devices (id, hostname, os_name, os_version, os_build, agent_version,
                            secret_hash, status, enrolled_at)
       VALUES ('d1', 'host', 'Windows', '11', '26100', '0.1.0', 'hash', 'sleeping', 0)`,
    );

    await expect(insert.run()).rejects.toThrow(/CHECK constraint failed/);
  });
});
