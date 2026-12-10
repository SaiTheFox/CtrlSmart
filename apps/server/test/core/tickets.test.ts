import { describe, expect, it } from "vitest";
import { signTicket, TICKET_TTL_MS, verifyTicket } from "../../src/core/sessions/tickets";

const SECRET = "unit-test-ticket-secret-0123456789abcdef";
const SESSION_ID = "5f1c3a7e-9b2d-4c8e-b6a4-1d3f5e7a9c0b";
const DEVICE_ID = "0b7c6d5e-4f3a-4b2c-9d1e-0f9a8b7c6d5e";
const OTHER_DEVICE_ID = "1c2d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f";
const TECHNICIAN = { email: "tech@example.com", displayName: "Tech" };
const NOW = 1_800_000_000_000;

async function ticket(): Promise<string> {
  return signTicket(
    { sessionId: SESSION_ID, deviceId: DEVICE_ID, technician: TECHNICIAN, now: NOW },
    SECRET,
  );
}

describe("session tickets", () => {
  it("verifies a fresh ticket for its device and returns its claims", async () => {
    const result = await verifyTicket(await ticket(), SECRET, {
      deviceId: DEVICE_ID,
      now: NOW + 1,
    });

    expect(result).toEqual({
      ok: true,
      claims: {
        sessionId: SESSION_ID,
        deviceId: DEVICE_ID,
        technician: TECHNICIAN,
        exp: NOW + TICKET_TTL_MS,
      },
    });
  });

  it("rejects an expired ticket", async () => {
    const result = await verifyTicket(await ticket(), SECRET, {
      deviceId: DEVICE_ID,
      now: NOW + TICKET_TTL_MS,
    });

    expect(result).toEqual({ ok: false, reason: "expired" });
  });

  it("rejects a ticket for another device", async () => {
    const result = await verifyTicket(await ticket(), SECRET, {
      deviceId: OTHER_DEVICE_ID,
      now: NOW,
    });

    expect(result).toEqual({ ok: false, reason: "wrong_device" });
  });

  it("rejects a ticket signed with another secret or with edited claims", async () => {
    const signed = await ticket();
    const [, signature] = signed.split(".");
    const forgedBody = btoa(JSON.stringify({ sessionId: SESSION_ID, deviceId: OTHER_DEVICE_ID }));

    expect(await verifyTicket(signed, `${SECRET}x`, { deviceId: DEVICE_ID, now: NOW })).toEqual({
      ok: false,
      reason: "bad_signature",
    });
    expect(
      await verifyTicket(`${forgedBody}.${signature}`, SECRET, {
        deviceId: OTHER_DEVICE_ID,
        now: NOW,
      }),
    ).toEqual({ ok: false, reason: "bad_signature" });
  });

  it.each(["", "no-dot", "a.b.c"])("rejects malformed ticket %j", async (value) => {
    expect(await verifyTicket(value, SECRET, { deviceId: DEVICE_ID, now: NOW })).toMatchObject({
      ok: false,
    });
  });
});
