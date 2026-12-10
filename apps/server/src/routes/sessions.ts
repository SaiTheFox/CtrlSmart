import type { CreateSessionResponse } from "@ctrlsmart/protocol";
import { Hono } from "hono";
import { requireTechnician, type TechnicianVariables } from "../auth/technician";
import { readConfig } from "../config";
import { HUB_HEADERS, HUB_PATHS } from "../core/hub/internal-api";
import { ICE_SERVERS } from "../core/sessions/ice-servers";
import { signTicket, verifyTicket } from "../core/sessions/tickets";
import { AUDIT_ACTIONS, auditRepo } from "../db/audit-repo";
import { devicesRepo } from "../db/devices-repo";
import { remoteSessionsRepo } from "../db/remote-sessions-repo";
import type { Env } from "../env";
import { systemClock } from "../lib/clock";
import { AppError } from "../lib/errors";
import { newId } from "../lib/ids";
import { createLogger } from "../lib/logger";
import { forwardToDeviceHub, isWebSocketUpgrade } from "./hub-forward";
import { requireUuidParam } from "./request-body";

const log = createLogger("sessions");

/**
 * Screen sessions (brief §3.1, §7.2): create a session and its one-time ticket,
 * then the viewer opens the signaling WebSocket with that ticket.
 */
export const sessionRoutes = new Hono<{ Bindings: Env; Variables: TechnicianVariables }>()
  .post("/devices/:id/sessions", requireTechnician, async (c) => {
    const deviceId = requireUuidParam(c.req.param("id"), "device_not_found");
    const device = await devicesRepo(c.env.DB).findById(deviceId);
    if (device === null) {
      throw new AppError("device_not_found", 404, "No device with that id.");
    }
    if (device.status !== "online") {
      throw new AppError("device_offline", 409, "The device is offline.");
    }
    const now = systemClock();
    const sessionId = newId();
    const technician = c.var.technician;
    await remoteSessionsRepo(c.env.DB).insert({
      id: sessionId,
      deviceId,
      technicianEmail: technician.email,
      requestedAt: now,
    });
    await auditRepo(c.env.DB).record({
      actor: technician.email,
      action: AUDIT_ACTIONS.sessionRequested,
      targetType: "remote_session",
      targetId: sessionId,
      at: now,
      details: { deviceId },
    });
    const ticket = await signTicket(
      { sessionId, deviceId, technician, now },
      readConfig(c.env).sessionTicketSecret,
    );
    const response: CreateSessionResponse = { sessionId, ticket, iceServers: [...ICE_SERVERS] };
    return c.json(response, 201);
  })
  .get("/devices/:id/signal", async (c) => {
    const deviceId = requireUuidParam(c.req.param("id"), "device_not_found");
    if (!isWebSocketUpgrade(c.req.raw)) {
      throw new AppError("upgrade_required", 426, "Expected a WebSocket upgrade.");
    }
    const ticket = c.req.query("ticket") ?? "";
    const result = await verifyTicket(ticket, readConfig(c.env).sessionTicketSecret, {
      deviceId,
      now: systemClock(),
    });
    if (!result.ok) {
      log.warn("Viewer ticket rejected", { deviceId, reason: result.reason });
      throw new AppError("ticket_invalid", 401, "The session ticket is invalid or expired.");
    }
    return forwardToDeviceHub(c.env, deviceId, HUB_PATHS.viewerConnect, {
      [HUB_HEADERS.sessionId]: result.claims.sessionId,
      [HUB_HEADERS.technician]: JSON.stringify(result.claims.technician),
    });
  });
