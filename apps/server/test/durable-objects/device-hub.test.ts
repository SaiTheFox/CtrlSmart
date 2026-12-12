import { env } from "cloudflare:workers";
import { describe, expect, it, vi } from "vitest";
import { AGENT_HELLO_PAYLOAD, message } from "../support/messages";
import { TestSocket } from "../support/socket";
import { bearer, call, enrollDevice } from "../support/worker";

type SessionRow = {
  started_at: number | null;
  ended_at: number | null;
  end_reason: string | null;
  input_enabled: 0 | 1;
};

async function connectAgent() {
  const device = await enrollDevice();
  const agent = await TestSocket.open("/agent/v1/connect", { Authorization: bearer(device) });
  agent.send(message("agent.hello", AGENT_HELLO_PAYLOAD));
  const welcome = await agent.next("server.welcome");
  return { device, agent, welcome };
}

async function createSession(deviceId: string) {
  const response = await call(`/api/devices/${deviceId}/sessions`, { method: "POST" });
  expect(response.status).toBe(201);
  return response.json<{ sessionId: string; ticket: string }>();
}

function openViewer(deviceId: string, ticket: string) {
  return TestSocket.open(`/api/devices/${deviceId}/signal?ticket=${encodeURIComponent(ticket)}`);
}

function sessionRow(sessionId: string) {
  return env.DB.prepare(
    "SELECT started_at, ended_at, end_reason, input_enabled FROM remote_sessions WHERE id = ?",
  )
    .bind(sessionId)
    .first<SessionRow>();
}

describe("agent connection", () => {
  it("welcomes the agent and marks the device online, then offline on close", async () => {
    const { device, agent, welcome } = await connectAgent();

    expect(welcome.payload).toMatchObject({ deviceId: device.deviceId, heartbeatIntervalSec: 30 });
    const online = await (await call(`/api/devices/${device.deviceId}`)).json<{
      device: { status: string };
    }>();
    expect(online.device.status).toBe("online");

    agent.ws.close(1000, "bye");
    await vi.waitFor(async () => {
      const offline = await (await call(`/api/devices/${device.deviceId}`)).json<{
        device: { status: string };
      }>();
      expect(offline.device.status).toBe("offline");
    });
  });

  it("refuses a wrong secret and a missing upgrade", async () => {
    const device = await enrollDevice();
    const wrong = await call("/agent/v1/connect", {
      headers: { Upgrade: "websocket", Authorization: `Bearer ${device.deviceId}.wrong-secret` },
    });
    const noUpgrade = await call("/agent/v1/connect", {
      headers: { Authorization: bearer(device) },
    });

    expect(wrong.status).toBe(401);
    expect(noUpgrade.status).toBe(426);
  });

  it("answers an invalid message with an error and ignores unknown types", async () => {
    const { agent } = await connectAgent();

    agent.send(JSON.stringify({ v: 1, type: "made.up", id: crypto.randomUUID(), payload: {} }));
    agent.send(JSON.stringify({ v: 1, type: "agent.hello", id: "not-a-uuid", payload: {} }));

    expect((await agent.next("error")).payload.code).toBe("invalid_message");
  });
});

describe("screen session signaling", () => {
  it("refuses to create a session for an offline device", async () => {
    const device = await enrollDevice();
    const response = await call(`/api/devices/${device.deviceId}/sessions`, { method: "POST" });

    expect(response.status).toBe(409);
    expect(await response.json()).toMatchObject({ error: { code: "device_offline" } });
  });

  it("relays a full offer/answer exchange and records start and end", async () => {
    const { device, agent } = await connectAgent();
    const { sessionId, ticket } = await createSession(device.deviceId);
    const viewer = await openViewer(device.deviceId, ticket);

    const request = await agent.next("session.request");
    expect(request.sessionId).toBe(sessionId);
    expect(request.payload.technician.email).toBe("dev@localhost");

    agent.send(message("session.accepted", { display: { width: 1920, height: 1080 } }, sessionId));
    expect((await viewer.next("session.accepted")).payload.display.width).toBe(1920);
    agent.send(message("signal.offer", { sdp: "v=0 offer" }, sessionId));
    expect((await viewer.next("signal.offer")).payload.sdp).toBe("v=0 offer");
    viewer.send(message("signal.answer", { sdp: "v=0 answer" }, sessionId));
    expect((await agent.next("signal.answer")).payload.sdp).toBe("v=0 answer");
    viewer.send(
      message("signal.ice", { candidate: null, sdpMid: null, sdpMLineIndex: null }, sessionId),
    );
    expect((await agent.next("signal.ice")).payload.candidate).toBeNull();
    await vi.waitFor(async () => expect((await sessionRow(sessionId))?.started_at).not.toBeNull());

    viewer.ws.close(1000, "done");
    expect((await agent.next("session.end")).payload.reason).toBe("viewer_closed");
    await vi.waitFor(async () =>
      expect((await sessionRow(sessionId))?.end_reason).toBe("viewer_closed"),
    );
  });

  it("relays control to the agent and records it on the session and in the audit log", async () => {
    const { device, agent } = await connectAgent();
    const { sessionId, ticket } = await createSession(device.deviceId);
    const viewer = await openViewer(device.deviceId, ticket);
    await agent.next("session.request");
    expect((await sessionRow(sessionId))?.input_enabled).toBe(0);

    viewer.send(message("session.control", { enabled: true }, sessionId));
    expect((await agent.next("session.control")).payload.enabled).toBe(true);
    viewer.send(message("session.control", { enabled: false }, sessionId));
    expect((await agent.next("session.control")).payload.enabled).toBe(false);

    // Switching control off again keeps the flag: it records that control was used at all.
    await vi.waitFor(async () => {
      const { results } = await env.DB.prepare(
        "SELECT details_json FROM audit_events WHERE action = 'session.control_changed' AND target_id = ? ORDER BY rowid",
      )
        .bind(sessionId)
        .all<{ details_json: string }>();
      expect(results.map((row) => JSON.parse(row.details_json))).toEqual([
        { enabled: true },
        { enabled: false },
      ]);
    });
    expect((await sessionRow(sessionId))?.input_enabled).toBe(1);
  });

  it("relays and audits session.command only while control is on", async () => {
    const { device, agent } = await connectAgent();
    const { sessionId, ticket } = await createSession(device.deviceId);
    const viewer = await openViewer(device.deviceId, ticket);
    await agent.next("session.request");

    // Before control: dropped, so the agent never sees the lock.
    viewer.send(message("session.command", { command: "lock" }, sessionId));
    viewer.send(message("session.control", { enabled: true }, sessionId));
    await agent.next("session.control");
    viewer.send(message("session.command", { command: "ctrl_alt_del" }, sessionId));

    expect((await agent.next("session.command")).payload.command).toBe("ctrl_alt_del");
    await vi.waitFor(async () => {
      const { results } = await env.DB.prepare(
        "SELECT actor, details_json FROM audit_events WHERE action = 'session.command_sent' AND target_id = ?",
      )
        .bind(sessionId)
        .all<{ actor: string; details_json: string }>();
      expect(results).toEqual([
        { actor: "dev@localhost", details_json: JSON.stringify({ command: "ctrl_alt_del" }) },
      ]);
    });
  });

  it("accepts each ticket once", async () => {
    const { device, agent } = await connectAgent();
    const { ticket } = await createSession(device.deviceId);
    await openViewer(device.deviceId, ticket);
    await agent.next("session.request");

    const reuse = await call(
      `/api/devices/${device.deviceId}/signal?ticket=${encodeURIComponent(ticket)}`,
      {
        headers: { Upgrade: "websocket" },
      },
    );

    expect(reuse.status).toBe(409);
  });

  it("rejects a second viewer while a session is active", async () => {
    const { device, agent } = await connectAgent();
    const first = await createSession(device.deviceId);
    await openViewer(device.deviceId, first.ticket);
    await agent.next("session.request");

    const second = await createSession(device.deviceId);
    const viewer = await openViewer(device.deviceId, second.ticket);

    expect((await viewer.next("session.rejected")).payload.reason).toBe("busy");
    await vi.waitFor(async () =>
      expect((await sessionRow(second.sessionId))?.end_reason).toBe("rejected:busy"),
    );
  });

  it("ends the session for the viewer when the agent disconnects", async () => {
    const { device, agent } = await connectAgent();
    const { sessionId, ticket } = await createSession(device.deviceId);
    const viewer = await openViewer(device.deviceId, ticket);
    await agent.next("session.request");

    agent.ws.close(1000, "service stopping");

    expect((await viewer.next("session.end")).payload.reason).toBe("agent_closed");
    await vi.waitFor(async () =>
      expect((await sessionRow(sessionId))?.end_reason).toBe("agent_closed"),
    );
  });

  it("rejects a forged or wrong-device ticket", async () => {
    const { device } = await connectAgent();
    const other = await enrollDevice();
    const { ticket } = await createSession(device.deviceId);
    const response = await call(
      `/api/devices/${other.deviceId}/signal?ticket=${encodeURIComponent(ticket)}`,
      {
        headers: { Upgrade: "websocket" },
      },
    );

    expect(response.status).toBe(401);
    expect(await response.json()).toMatchObject({ error: { code: "ticket_invalid" } });
  });
});
