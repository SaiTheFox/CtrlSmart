import { env } from "cloudflare:workers";
import { agentInstallerResponseSchema } from "@ctrlsmart/protocol";
import { afterEach, describe, expect, it } from "vitest";
import { call, createEnrollmentToken } from "../support/worker";

const OLDER = "CtrlSmart.Agent-0.1.0-x64.msi";
const NEWER = "CtrlSmart.Agent-0.2.0-x64.msi";
const MSI_BYTES = new Uint8Array([0xd0, 0xcf, 0x11, 0xe0, 1, 2, 3, 4]);

async function upload(name: string, bytes: Uint8Array = MSI_BYTES) {
  await env.INSTALLERS.put(`agent/${name}`, bytes);
}

/** Posts the dashboard's download form, as the browser does from the dashboard's own page. */
function postDownloadForm(token: string, headers: Record<string, string> = SAME_ORIGIN) {
  return call("/api/agent-installer/download", {
    method: "POST",
    headers: { "Content-Type": "application/x-www-form-urlencoded", ...headers },
    body: new URLSearchParams({ token }).toString(),
  });
}

const SAME_ORIGIN = { Origin: "http://localhost", "Sec-Fetch-Site": "same-origin" };

describe("agent installer API", () => {
  afterEach(async () => {
    const listed = await env.INSTALLERS.list();
    await Promise.all(listed.objects.map((object) => env.INSTALLERS.delete(object.key)));
  });

  it("reports no installer until one is uploaded", async () => {
    const response = await call("/api/agent-installer");

    expect(response.status).toBe(200);
    expect(await response.json()).toEqual({ installer: null });
  });

  it("offers the newest uploaded version", async () => {
    await upload(NEWER);
    await upload(OLDER);
    await env.INSTALLERS.put("agent/readme.txt", "not an installer");

    const body = agentInstallerResponseSchema.parse(
      await (await call("/api/agent-installer")).json(),
    );

    expect(body.installer).toMatchObject({
      fileName: NEWER,
      version: "0.2.0",
      sizeBytes: MSI_BYTES.length,
    });
  });

  it("downloads an installer as an attachment", async () => {
    await upload(OLDER);

    const response = await call(`/api/agent-installer/${OLDER}`);

    expect(response.status).toBe(200);
    expect(response.headers.get("Content-Type")).toBe("application/x-msi");
    expect(response.headers.get("Content-Disposition")).toBe(`attachment; filename="${OLDER}"`);
    expect(response.headers.get("X-Content-Type-Options")).toBe("nosniff");
    expect(new Uint8Array(await response.arrayBuffer())).toEqual(MSI_BYTES);
  });

  it("returns installer_not_found for a missing file or a name outside the pattern", async () => {
    await env.INSTALLERS.put("agent/readme.txt", "not an installer");

    for (const name of [OLDER, "readme.txt", "..%2Freadme.txt"]) {
      const response = await call(`/api/agent-installer/${name}`);
      expect(response.status).toBe(404);
      expect(await response.json()).toMatchObject({ error: { code: "installer_not_found" } });
    }
  });
});

describe("agent installer download with a token", () => {
  afterEach(async () => {
    const listed = await env.INSTALLERS.list();
    await Promise.all(listed.objects.map((object) => env.INSTALLERS.delete(object.key)));
  });

  it("names the newest installer with the token and audits the download without it", async () => {
    await upload(OLDER);
    await upload(NEWER);
    const { plaintext, token } = await createEnrollmentToken();

    const response = await postDownloadForm(plaintext);

    expect(response.status).toBe(200);
    expect(response.headers.get("Content-Disposition")).toBe(
      `attachment; filename="CtrlSmart.Agent-0.2.0-x64_${plaintext}.msi"`,
    );
    expect(response.headers.get("Cache-Control")).toBe("no-store");
    expect(new Uint8Array(await response.arrayBuffer())).toEqual(MSI_BYTES);
    const audit = await env.DB.prepare(
      "SELECT actor, target_type, details_json FROM audit_events WHERE action = 'agent_installer.downloaded' AND target_id = ?",
    )
      .bind(token.id)
      .first<{ actor: string; target_type: string; details_json: string }>();
    expect(audit).toMatchObject({ target_type: "enrollment_token" });
    expect(JSON.parse(audit?.details_json ?? "null")).toEqual({ version: "0.2.0" });
    expect(JSON.stringify(audit)).not.toContain(plaintext);
  });

  it("refuses a post from another site", async () => {
    await upload(OLDER);
    const { plaintext } = await createEnrollmentToken();

    for (const headers of [
      { Origin: "https://evil.example", "Sec-Fetch-Site": "cross-site" },
      { "Sec-Fetch-Site": "same-site" },
      {},
    ]) {
      const response = await postDownloadForm(plaintext, headers);
      expect(response.status).toBe(403);
      expect(await response.json()).toMatchObject({ error: { code: "cross_origin_request" } });
    }
  });

  it("refuses a revoked, unknown or malformed token", async () => {
    await upload(OLDER);
    const { plaintext, token } = await createEnrollmentToken();
    await call(`/api/enrollment-tokens/${token.id}`, { method: "DELETE" });

    const revoked = await postDownloadForm(plaintext);
    expect(revoked.status).toBe(400);
    expect(await revoked.json()).toMatchObject({ error: { code: "enrollment_token_invalid" } });

    const unknown = await postDownloadForm("A".repeat(43));
    expect(await unknown.json()).toMatchObject({ error: { code: "enrollment_token_invalid" } });

    const malformed = await postDownloadForm('../evil"name');
    expect(malformed.status).toBe(400);
    expect(await malformed.json()).toMatchObject({ error: { code: "validation_failed" } });
  });

  it("returns installer_not_found when nothing is uploaded", async () => {
    const { plaintext } = await createEnrollmentToken();

    const response = await postDownloadForm(plaintext);

    expect(response.status).toBe(404);
    expect(await response.json()).toMatchObject({ error: { code: "installer_not_found" } });
  });
});
