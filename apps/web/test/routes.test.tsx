import type { DeviceSummary } from "@ctrlsmart/protocol";
import { createMemoryRouter } from "react-router";
import { describe, expect, it, vi } from "vitest";
import { PATHS } from "../src/app/paths";
import { routes } from "../src/app/routes";
import { DEVICES_QUERY_KEY } from "../src/features/devices/use-devices";
import { renderRoute } from "./render";

const DEVICE: DeviceSummary = {
  id: "0b7c6d5e-4f3a-4b2c-9d1e-0f9a8b7c6d5e",
  hostname: "FRONT-DESK-01",
  osName: "Windows 11 Pro",
  osVersion: "10.0",
  osBuild: "26100.2605",
  agentVersion: "0.1.0",
  status: "online",
  lastSeenAt: 1_800_000_000_000,
  enrolledAt: 1_799_000_000_000,
};

describe("routes", () => {
  it("redirects / to the device list", async () => {
    const router = createMemoryRouter(routes, { initialEntries: ["/"] });

    await vi.waitFor(() => expect(router.state.location.pathname).toBe(PATHS.devices));
  });

  it("renders the layout with navigation to both pages", () => {
    const html = renderRoute(PATHS.devices);

    expect(html).toContain('aria-label="Main"');
    expect(html).toContain(`href="${PATHS.devices}"`);
    expect(html).toContain(`href="${PATHS.enrollment}"`);
  });

  it("shows a loading state before devices arrive", () => {
    expect(renderRoute(PATHS.devices)).toContain("Loading devices");
  });

  it("renders each device with its status", () => {
    const html = renderRoute(PATHS.devices, (client) =>
      client.setQueryData(DEVICES_QUERY_KEY, [DEVICE]),
    );

    expect(html).toContain("FRONT-DESK-01");
    expect(html).toContain("Online");
    expect(html).toContain("Windows 11 Pro");
  });

  it("points an empty device list to enrollment", () => {
    const html = renderRoute(PATHS.devices, (client) => client.setQueryData(DEVICES_QUERY_KEY, []));

    expect(html).toContain("No devices enrolled yet");
    expect(html).toContain(`href="${PATHS.enrollment}"`);
  });

  it("renders the enrollment form", () => {
    const html = renderRoute(PATHS.enrollment);

    expect(html).toContain("Create token");
    expect(html).toContain('name="maxUses"');
  });
});
