import { renderToString } from "react-dom/server";
import { createMemoryRouter, RouterProvider } from "react-router";
import { describe, expect, it, vi } from "vitest";
import { PATHS } from "../src/app/paths";
import { routes } from "../src/app/routes";

describe("routes", () => {
  it("redirects / to the device list", async () => {
    const router = createMemoryRouter(routes, { initialEntries: ["/"] });

    await vi.waitFor(() => expect(router.state.location.pathname).toBe(PATHS.devices));
  });

  it("renders the device list inside the app layout", () => {
    const router = createMemoryRouter(routes, { initialEntries: [PATHS.devices] });

    const html = renderToString(<RouterProvider router={router} />);

    expect(html).toContain('aria-label="Main"');
    expect(html).toContain("<h1");
    expect(html).toContain("Devices");
  });
});
