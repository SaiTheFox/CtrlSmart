import { describe, expect, it } from "vitest";
import { call, enrollDevice } from "../support/worker";

describe("devices API", () => {
  it("lists enrolled devices without their secret hash", async () => {
    const { deviceId } = await enrollDevice("LIST-TEST-PC");
    const body = await (await call("/api/devices")).json<{
      devices: Array<Record<string, unknown>>;
    }>();
    const device = body.devices.find((entry) => entry.id === deviceId);

    expect(device).toMatchObject({ hostname: "LIST-TEST-PC", status: "offline", lastSeenAt: null });
    expect(device).not.toHaveProperty("secretHash");
  });

  it("returns one device, or device_not_found", async () => {
    const { deviceId } = await enrollDevice();

    expect((await call(`/api/devices/${deviceId}`)).status).toBe(200);
    const missing = await call("/api/devices/6a2b4c8d-0e1f-4a3b-9c5d-7e9f1a3b5c7d");
    expect(missing.status).toBe(404);
    expect(await missing.json()).toMatchObject({ error: { code: "device_not_found" } });
    expect((await call("/api/devices/not-a-uuid")).status).toBe(404);
  });

  it("refuses AUTH_MODE=dev on a non-local host", async () => {
    const { exports } = await import("cloudflare:workers");
    const response = await exports.default.fetch("https://app.example.com/api/devices");

    expect(response.status).toBe(500);
    expect(await response.json()).toMatchObject({ error: { code: "auth_misconfigured" } });
  });
});
