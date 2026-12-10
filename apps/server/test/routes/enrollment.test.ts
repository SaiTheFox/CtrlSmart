import { env } from "cloudflare:workers";
import { describe, expect, it } from "vitest";
import { sha256Hex } from "../../src/lib/crypto";
import { AGENT_HELLO_PAYLOAD } from "../support/messages";
import { call, createEnrollmentToken, postJson } from "../support/worker";

describe("enrollment tokens API", () => {
  it("creates a token, returns the plaintext once and stores only its hash", async () => {
    const created = await createEnrollmentToken({
      label: "Office PCs",
      maxUses: 3,
      expiresInHours: 2,
    });

    expect(created.token).toMatchObject({
      label: "Office PCs",
      maxUses: 3,
      uses: 0,
      status: "active",
    });
    expect(created.token.createdBy).toBe("dev@localhost");
    const row = await env.DB.prepare("SELECT token_hash FROM enrollment_tokens WHERE id = ?")
      .bind(created.token.id)
      .first<{ token_hash: string }>();
    expect(row?.token_hash).toBe(await sha256Hex(created.plaintext));

    const listed = await (await call("/api/enrollment-tokens")).json<{
      tokens: Array<Record<string, unknown>>;
    }>();
    const entry = listed.tokens.find((token) => token.id === created.token.id);
    expect(entry).toBeDefined();
    expect(JSON.stringify(listed)).not.toContain(created.plaintext);
  });

  it.each([
    { label: "", maxUses: 1, expiresInHours: 1 },
    { label: "x", maxUses: 0, expiresInHours: 1 },
    { label: "x", maxUses: 1, expiresInHours: 1000 },
  ])("rejects an invalid create request %j", async (body) => {
    const response = await postJson("/api/enrollment-tokens", body);

    expect(response.status).toBe(400);
    expect(await response.json()).toMatchObject({ error: { code: "validation_failed" } });
  });

  it("revokes a token so it can no longer enroll", async () => {
    const { token, plaintext } = await createEnrollmentToken();

    expect((await call(`/api/enrollment-tokens/${token.id}`, { method: "DELETE" })).status).toBe(
      204,
    );
    const enroll = await postJson("/agent/v1/enroll", {
      ...AGENT_HELLO_PAYLOAD,
      enrollmentToken: plaintext,
    });

    expect(enroll.status).toBe(401);
    expect(await enroll.json()).toMatchObject({ error: { code: "enrollment_token_invalid" } });
  });

  it("returns 404 when revoking an unknown token", async () => {
    const response = await call("/api/enrollment-tokens/6a2b4c8d-0e1f-4a3b-9c5d-7e9f1a3b5c7d", {
      method: "DELETE",
    });

    expect(response.status).toBe(404);
  });
});

describe("POST /agent/v1/enroll", () => {
  it("enrolls a device, stores a hashed secret and audits it", async () => {
    const { token, plaintext } = await createEnrollmentToken();
    const response = await postJson("/agent/v1/enroll", {
      ...AGENT_HELLO_PAYLOAD,
      enrollmentToken: plaintext,
    });

    expect(response.status).toBe(201);
    const { deviceId, deviceSecret } = await response.json<{
      deviceId: string;
      deviceSecret: string;
    }>();
    const row = await env.DB.prepare(
      "SELECT secret_hash, status, enrolled_via FROM devices WHERE id = ?",
    )
      .bind(deviceId)
      .first<{ secret_hash: string; status: string; enrolled_via: string }>();
    expect(row).toEqual({
      secret_hash: await sha256Hex(deviceSecret),
      status: "offline",
      enrolled_via: token.id,
    });
    const audit = await env.DB.prepare("SELECT action FROM audit_events WHERE target_id = ?")
      .bind(deviceId)
      .all();
    expect(audit.results).toEqual([{ action: "device.enrolled" }]);
  });

  it("stops accepting a token once its uses run out", async () => {
    const { plaintext } = await createEnrollmentToken({ maxUses: 1 });
    const body = { ...AGENT_HELLO_PAYLOAD, enrollmentToken: plaintext };

    expect((await postJson("/agent/v1/enroll", body)).status).toBe(201);
    expect((await postJson("/agent/v1/enroll", body)).status).toBe(401);
  });

  it("rejects an unknown token and an invalid body", async () => {
    const unknown = await postJson("/agent/v1/enroll", {
      ...AGENT_HELLO_PAYLOAD,
      enrollmentToken: "nope",
    });
    const invalid = await postJson("/agent/v1/enroll", { hostname: "x" });

    expect(unknown.status).toBe(401);
    expect(invalid.status).toBe(400);
  });
});
