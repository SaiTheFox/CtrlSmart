import { describe, expect, it } from "vitest";
import { formatRelativeTime } from "../../src/shared/format/relative-time";

const NOW = 1_800_000_000_000;
const MINUTE = 60_000;

describe("formatRelativeTime", () => {
  it.each([
    [0, "just now"],
    [59_999, "just now"],
    [5 * MINUTE, "5 minutes ago"],
    [3 * 60 * MINUTE, "3 hours ago"],
    [24 * 60 * MINUTE, "yesterday"],
    [3 * 24 * 60 * MINUTE, "3 days ago"],
  ])("formats %i ms ago as %s", (elapsed, expected) => {
    expect(formatRelativeTime(NOW - elapsed, NOW)).toBe(expected);
  });

  it("treats a timestamp in the future (clock skew) as just now", () => {
    expect(formatRelativeTime(NOW + MINUTE, NOW)).toBe("just now");
  });
});
