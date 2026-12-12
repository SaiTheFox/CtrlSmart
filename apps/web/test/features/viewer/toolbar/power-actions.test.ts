import { describe, expect, it } from "vitest";
import {
  POWER_ITEMS,
  powerConfirmation,
} from "../../../../src/features/viewer/toolbar/power-actions";

describe("power actions", () => {
  it("lists Disconnect first, and only Disconnect works without control", () => {
    expect(POWER_ITEMS.map((item) => [item.label, item.needsControl])).toEqual([
      ["Disconnect", false],
      ["Lock", true],
      ["Sign out", true],
      ["Shut down", true],
      ["Restart", true],
    ]);
  });

  it("asks first only for actions that close the user's apps", () => {
    expect(powerConfirmation("disconnect", "PC-1")).toBeNull();
    expect(powerConfirmation("lock", "PC-1")).toBeNull();
    expect(powerConfirmation("sign_out", "PC-1")?.title).toBe("Sign out of PC-1?");
    expect(powerConfirmation("restart", "PC-1")?.confirmLabel).toBe("Restart");
    expect(powerConfirmation("shut_down", "PC-1")?.body).toContain("without saving");
  });
});
