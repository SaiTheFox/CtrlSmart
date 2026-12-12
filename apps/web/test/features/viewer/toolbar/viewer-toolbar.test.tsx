import { renderToString } from "react-dom/server";
import { createMemoryRouter, RouterProvider } from "react-router";
import { describe, expect, it } from "vitest";
import type { SessionState } from "../../../../src/features/viewer/session-state";
import {
  type ToolbarActions,
  ViewerToolbar,
} from "../../../../src/features/viewer/toolbar/ViewerToolbar";

const NO_ACTIONS: ToolbarActions = {
  toggleControl: () => {},
  ctrlAltDel: () => {},
  shortcut: () => {},
  paste: () => {},
  power: () => {},
  toggleActualSize: () => {},
  toggleStats: () => {},
  toggleFullscreen: () => {},
  reconnect: () => {},
};

const LIVE: SessionState = { kind: "live", sessionId: "s", display: { width: 1920, height: 1080 } };

function render(options: { state?: SessionState; controlling?: boolean; fullscreen?: boolean }) {
  const element = (
    <ViewerToolbar
      hostname="FRONT-DESK-01"
      state={options.state ?? LIVE}
      notice={null}
      canControl
      controlling={options.controlling ?? false}
      fullscreen={options.fullscreen ?? false}
      actualSize={false}
      showStats={false}
      actions={NO_ACTIONS}
    />
  );
  const router = createMemoryRouter([{ path: "/", element }], { initialEntries: ["/"] });
  return renderToString(<RouterProvider router={router} />);
}

/** The opening tag of the button whose label is `label`. */
function buttonTag(html: string, label: string): string {
  const end = html.indexOf(`>${label}<`);
  const start = html.lastIndexOf("<button", end);
  expect(start).toBeGreaterThanOrEqual(0);
  return html.slice(start, html.indexOf(">", start) + 1);
}

describe("ViewerToolbar", () => {
  it("shows the device, then the controls, then the view options", () => {
    const html = render({});

    const order = [
      "FRONT-DESK-01",
      "Take control",
      "Ctrl+Alt+Del",
      "Shortcuts",
      "Paste as keystrokes",
      "Power",
      "Actual size",
      "Stats",
      "Full screen",
    ];
    const positions = order.map((label) => html.indexOf(`>${label}<`));
    expect(positions.every((position) => position >= 0)).toBe(true);
    expect([...positions].sort((a, b) => a - b)).toEqual(positions);
  });

  it("disables everything that acts on the device until control is on, except Power", () => {
    const html = render({});

    for (const label of ["Ctrl+Alt+Del", "Shortcuts", "Paste as keystrokes"]) {
      expect(buttonTag(html, label)).toContain("disabled");
    }
    expect(buttonTag(html, "Power")).not.toContain("disabled");
  });

  it("enables the device controls while controlling", () => {
    const html = render({ controlling: true });

    for (const label of ["Stop control", "Ctrl+Alt+Del", "Shortcuts", "Paste as keystrokes"]) {
      expect(buttonTag(html, label)).not.toContain("disabled");
    }
  });

  it("offers Windowed while in full screen", () => {
    expect(render({ fullscreen: true })).toContain(">Windowed<");
  });

  it("offers Reconnect instead of the controls once the session is over", () => {
    const html = render({ state: { kind: "ended", reason: "viewer_closed" } });

    expect(html).toContain(">Reconnect<");
    expect(html).not.toContain(">Ctrl+Alt+Del<");
  });
});
