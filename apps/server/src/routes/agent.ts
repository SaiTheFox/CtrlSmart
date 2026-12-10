import { type EnrollResponse, enrollRequestSchema } from "@ctrlsmart/protocol";
import { Hono } from "hono";
import { authenticateDevice } from "../auth/device-auth";
import { HUB_PATHS } from "../core/hub/internal-api";
import { AUDIT_ACTIONS, agentActor, auditRepo } from "../db/audit-repo";
import { devicesRepo } from "../db/devices-repo";
import { enrollmentTokensRepo } from "../db/enrollment-tokens-repo";
import type { Env } from "../env";
import { systemClock } from "../lib/clock";
import { randomSecret, sha256Hex } from "../lib/crypto";
import { AppError } from "../lib/errors";
import { newId } from "../lib/ids";
import { createLogger } from "../lib/logger";
import { forwardToDeviceHub, isWebSocketUpgrade } from "./hub-forward";
import { parseJsonBody } from "./request-body";

const log = createLogger("agent-api");

/** `/agent/v1/*`: enrollment and the agent's persistent connection (brief §3.1). */
export const agentRoutes = new Hono<{ Bindings: Env }>()
  .post("/enroll", async (c) => {
    const request = await parseJsonBody(c, enrollRequestSchema);
    const now = systemClock();
    const tokenId = await enrollmentTokensRepo(c.env.DB).consume(
      await sha256Hex(request.enrollmentToken),
      now,
    );
    if (tokenId === null) {
      log.warn("Enrollment refused: token unknown, expired, revoked or used up", {
        hostname: request.hostname,
      });
      throw new AppError("enrollment_token_invalid", 401, "The enrollment token is not valid.");
    }
    const deviceId = newId();
    const deviceSecret = randomSecret();
    await devicesRepo(c.env.DB).insert({
      id: deviceId,
      hostname: request.hostname,
      osName: request.osName,
      osVersion: request.osVersion,
      osBuild: request.osBuild,
      agentVersion: request.agentVersion,
      secretHash: await sha256Hex(deviceSecret),
      enrolledAt: now,
      enrolledVia: tokenId,
    });
    await auditRepo(c.env.DB).record({
      actor: agentActor(deviceId),
      action: AUDIT_ACTIONS.deviceEnrolled,
      targetType: "device",
      targetId: deviceId,
      at: now,
      details: { enrollmentTokenId: tokenId, hostname: request.hostname },
    });
    log.info("Device enrolled", { deviceId, enrollmentTokenId: tokenId });
    const response: EnrollResponse = { deviceId, deviceSecret };
    return c.json(response, 201);
  })
  .get("/connect", async (c) => {
    if (!isWebSocketUpgrade(c.req.raw)) {
      throw new AppError("upgrade_required", 426, "Expected a WebSocket upgrade.");
    }
    const auth = await authenticateDevice(c.req.header("Authorization"), devicesRepo(c.env.DB));
    if (!auth.ok) {
      log.warn("Agent connection refused", { reason: auth.reason });
      throw new AppError("unauthorized", 401, "Device credentials are not valid.");
    }
    return forwardToDeviceHub(c.env, auth.deviceId, HUB_PATHS.agentConnect, {});
  });
