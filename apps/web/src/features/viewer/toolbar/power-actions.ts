import type { SessionCommand } from "@ctrlsmart/protocol";

/** The Power menu: leaving the session, or a command for the device (ADR-0012). */
export type PowerAction =
  | "disconnect"
  | Extract<SessionCommand, "lock" | "sign_out" | "restart" | "shut_down">;

/** A question to answer before an action that loses the user's unsaved work. */
export type Confirmation = {
  title: string;
  body: string;
  confirmLabel: string;
};

/** The Power menu's items, in order. Only Disconnect works without control. */
export const POWER_ITEMS: ReadonlyArray<{
  action: PowerAction;
  label: string;
  needsControl: boolean;
}> = [
  { action: "disconnect", label: "Disconnect", needsControl: false },
  { action: "lock", label: "Lock", needsControl: true },
  { action: "sign_out", label: "Sign out", needsControl: true },
  { action: "shut_down", label: "Shut down", needsControl: true },
  { action: "restart", label: "Restart", needsControl: true },
];

/**
 * What to ask before `action` on `hostname`, or null when it runs at once. The agent closes apps
 * without asking, so anything that ends the user's session is confirmed here.
 */
export function powerConfirmation(action: PowerAction, hostname: string): Confirmation | null {
  switch (action) {
    case "disconnect":
    case "lock":
      return null;
    case "sign_out":
      return {
        title: `Sign out of ${hostname}?`,
        body: "The signed-in user's apps close without saving.",
        confirmLabel: "Sign out",
      };
    case "restart":
      return {
        title: `Restart ${hostname}?`,
        body: "Apps close without saving. The session ends; reconnect once the device is back online.",
        confirmLabel: "Restart",
      };
    case "shut_down":
      return {
        title: `Shut down ${hostname}?`,
        body: "Apps close without saving, and the device stays off until someone turns it on.",
        confirmLabel: "Shut down",
      };
  }
}
