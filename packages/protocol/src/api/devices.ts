import { z } from "zod";

export const DEVICE_STATUSES = ["online", "offline"] as const;

/** One row of the device list (`GET /api/devices`, `GET /api/devices/:id`). */
export const deviceSummarySchema = z.object({
  id: z.uuidv4(),
  hostname: z.string(),
  osName: z.string(),
  osVersion: z.string(),
  osBuild: z.string(),
  agentVersion: z.string(),
  status: z.enum(DEVICE_STATUSES),
  /** Unix epoch milliseconds of the last presence change; null until the agent first connects. */
  lastSeenAt: z.number().int().nullable(),
  enrolledAt: z.number().int(),
});

export const deviceListResponseSchema = z.object({ devices: z.array(deviceSummarySchema) });
export const deviceResponseSchema = z.object({ device: deviceSummarySchema });

export type DeviceStatus = (typeof DEVICE_STATUSES)[number];
export type DeviceSummary = z.infer<typeof deviceSummarySchema>;
export type DeviceListResponse = z.infer<typeof deviceListResponseSchema>;
export type DeviceResponse = z.infer<typeof deviceResponseSchema>;
