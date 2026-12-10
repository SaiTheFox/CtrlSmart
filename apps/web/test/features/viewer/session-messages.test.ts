import { SESSION_END_REASONS, SESSION_REJECTED_REASONS } from "@ctrlsmart/protocol";
import { describe, expect, it } from "vitest";
import { describeSession } from "../../../src/features/viewer/session-messages";

describe("describeSession", () => {
  it("explains every rejection reason in plain words", () => {
    for (const reason of SESSION_REJECTED_REASONS) {
      const text = describeSession({ kind: "failed", reason });
      expect(text).not.toContain("_");
      expect(text.length).toBeGreaterThan(10);
    }
    expect(describeSession({ kind: "failed", reason: "no_interactive_session" })).toBe(
      "No one is signed in on this device, so there is no screen to show.",
    );
  });

  it("explains every end reason", () => {
    for (const reason of SESSION_END_REASONS) {
      expect(describeSession({ kind: "ended", reason })).not.toContain("_");
    }
  });

  it("prefers a failure's detail", () => {
    expect(describeSession({ kind: "failed", reason: "request_failed", detail: "Nope." })).toBe(
      "Nope.",
    );
  });
});
