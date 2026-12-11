import { describe, expect, it } from "vitest";
import { keyboardLock } from "../../../../src/features/viewer/input/keyboard-lock";

describe("keyboardLock", () => {
  it("returns the API where the browser has it", () => {
    const keyboard = { lock: async () => {}, unlock: () => {} };

    expect(keyboardLock({ keyboard })).toBe(keyboard);
  });

  it("is undefined where the browser has no Keyboard Lock", () => {
    expect(keyboardLock({})).toBeUndefined();
    expect(keyboardLock({ keyboard: null })).toBeUndefined();
    // Firefox-style partial objects without lock/unlock.
    expect(keyboardLock({ keyboard: { getLayoutMap: () => {} } })).toBeUndefined();
  });
});
