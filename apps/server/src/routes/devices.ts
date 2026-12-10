import { Hono } from "hono";
import { requireTechnician, type TechnicianVariables } from "../auth/technician";
import { devicesRepo } from "../db/devices-repo";
import type { Env } from "../env";
import { AppError } from "../lib/errors";
import { requireUuidParam } from "./request-body";

/** `GET /api/devices` and `GET /api/devices/:id` (brief §7.2). */
export const deviceRoutes = new Hono<{ Bindings: Env; Variables: TechnicianVariables }>()
  .get("/devices", requireTechnician, async (c) =>
    c.json({ devices: await devicesRepo(c.env.DB).list() }),
  )
  .get("/devices/:id", requireTechnician, async (c) => {
    const device = await devicesRepo(c.env.DB).findById(
      requireUuidParam(c.req.param("id"), "device_not_found"),
    );
    if (device === null) {
      throw new AppError("device_not_found", 404, "No device with that id.");
    }
    return c.json({ device });
  });
