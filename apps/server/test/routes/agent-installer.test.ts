import { env } from "cloudflare:workers";
import { agentInstallerResponseSchema } from "@ctrlsmart/protocol";
import { afterEach, describe, expect, it } from "vitest";
import { call } from "../support/worker";

const OLDER = "CtrlSmart.Agent-0.1.0-x64.msi";
const NEWER = "CtrlSmart.Agent-0.2.0-x64.msi";
const MSI_BYTES = new Uint8Array([0xd0, 0xcf, 0x11, 0xe0, 1, 2, 3, 4]);

async function upload(name: string, bytes: Uint8Array = MSI_BYTES) {
  await env.INSTALLERS.put(`agent/${name}`, bytes);
}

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
