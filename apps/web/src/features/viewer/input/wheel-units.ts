import { MAX_WHEEL_UNITS, WHEEL_DELTA } from "@ctrlsmart/protocol";

/** Chromium-based browsers on Windows report one notch as 100 px at default settings. */
const PIXELS_PER_NOTCH = 100;
/** Firefox reports lines; Windows scrolls 3 lines per notch by default. */
const LINES_PER_NOTCH = 3;
/** A page scroll (rare: some mice and settings) counts as this many notches. */
const NOTCHES_PER_PAGE = 3;

/** `WheelEvent.deltaMode` values, as numbers so this module also runs where `WheelEvent` does not. */
const DELTA_MODE = { line: 1, page: 2 } as const;

/**
 * Converts a `WheelEvent`'s deltas into wheel units (120 per notch), clamped to what one
 * message may carry. Positive is down/right, as in the browser.
 */
export function wheelUnits(
  deltaMode: number,
  deltaX: number,
  deltaY: number,
): { dx: number; dy: number } {
  const unitsPer = unitsPerDelta(deltaMode);
  return { dx: toUnits(deltaX * unitsPer), dy: toUnits(deltaY * unitsPer) };
}

function unitsPerDelta(deltaMode: number): number {
  switch (deltaMode) {
    case DELTA_MODE.line:
      return WHEEL_DELTA / LINES_PER_NOTCH;
    case DELTA_MODE.page:
      return WHEEL_DELTA * NOTCHES_PER_PAGE;
    default:
      return WHEEL_DELTA / PIXELS_PER_NOTCH;
  }
}

function toUnits(value: number): number {
  // `|| 0` turns -0 into 0 so a still axis reads as zero.
  return Math.round(Math.min(MAX_WHEEL_UNITS, Math.max(-MAX_WHEEL_UNITS, value))) || 0;
}
