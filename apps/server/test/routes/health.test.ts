import { exports } from "cloudflare:workers";
import { describe, expect, it } from "vitest";
import packageJson from "../../package.json" with { type: "json" };

describe("GET /api/health", () => {
  it("returns ok and the server version through the deployed Worker entry", async () => {
    const response = await exports.default.fetch("http://localhost/api/health");

    expect(response.status).toBe(200);
    expect(await response.json()).toEqual({ ok: true, version: packageJson.version });
  });
});
