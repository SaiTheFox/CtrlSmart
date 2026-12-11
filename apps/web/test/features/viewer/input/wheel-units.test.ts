import { MAX_WHEEL_UNITS } from "@ctrlsmart/protocol";
import { describe, expect, it } from "vitest";
import { wheelUnits } from "../../../../src/features/viewer/input/wheel-units";

const PIXELS = 0;
const LINES = 1;
const PAGES = 2;

describe("wheelUnits", () => {
  it("turns one notch in pixels (Chromium) or lines (Firefox) into 120 units", () => {
    expect(wheelUnits(PIXELS, 0, 100)).toEqual({ dx: 0, dy: 120 });
    expect(wheelUnits(LINES, 0, -3)).toEqual({ dx: 0, dy: -120 });
  });

  it("keeps small touchpad deltas and both axes", () => {
    expect(wheelUnits(PIXELS, 10, 4)).toEqual({ dx: 12, dy: 5 });
  });

  it("clamps to what one message may carry", () => {
    expect(wheelUnits(PAGES, 0, 50)).toEqual({ dx: 0, dy: MAX_WHEEL_UNITS });
  });
});
