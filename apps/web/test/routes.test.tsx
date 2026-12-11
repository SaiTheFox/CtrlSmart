import type { DeviceSummary } from "@ctrlsmart/protocol";
import { createMemoryRouter } from "react-router";
import { describe, expect, it, vi } from "vitest";
import { deviceViewPath, PATHS } from "../src/app/paths";
import { routes } from "../src/app/routes";
import { DEVICES_QUERY_KEY } from "../src/features/devices/use-devices";
import { AGENT_INSTALLER_QUERY_KEY } from "../src/features/enrollment/use-agent-installer";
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

  it("links online devices to their viewer and disables View for offline ones", () => {
    const offline = {
      ...DEVICE,
      id: "1b7c6d5e-4f3a-4b2c-9d1e-0f9a8b7c6d5e",
      status: "offline" as const,
    };
    const html = renderRoute(PATHS.devices, (client) =>
      client.setQueryData(DEVICES_QUERY_KEY, [DEVICE, offline]),
    );

    expect(html).toContain(`href="${deviceViewPath(DEVICE.id)}"`);
    expect(html).not.toContain(`href="${deviceViewPath(offline.id)}"`);
    expect(html).toContain('title="The device is offline"');
  });

  it("renders the viewer full-window, starting a session", () => {
    const html = renderRoute(deviceViewPath(DEVICE.id), (client) =>
      client.setQueryData(["devices", DEVICE.id], DEVICE),
    );

    expect(html).toContain("FRONT-DESK-01");
    expect(html).toContain("Starting session");
    expect(html).toContain("Disconnect");
    expect(html).not.toContain('aria-label="Main"');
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

  it("offers the uploaded agent installer for download", () => {
    const html = renderRoute(PATHS.enrollment, (client) =>
      client.setQueryData(AGENT_INSTALLER_QUERY_KEY, {
        fileName: "CtrlSmart.Agent-0.1.0-x64.msi",
        version: "0.1.0",
        sizeBytes: 61_132_800,
        uploadedAt: 1_800_000_000_000,
      }),
    );

    expect(html).toContain('href="/api/agent-installer/CtrlSmart.Agent-0.1.0-x64.msi"');
    expect(html).toContain("58.3 MiB");
    expect(html).toContain("Download without a token");
  });

  it("explains how to publish an installer when none is uploaded", () => {
    const html = renderRoute(PATHS.enrollment, (client) =>
      client.setQueryData(AGENT_INSTALLER_QUERY_KEY, null),
    );

    expect(html).toContain("No agent installer has been uploaded yet");
  });
});
