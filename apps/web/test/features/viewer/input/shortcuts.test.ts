import { describe, expect, it } from "vitest";
import {
  KEYBOARD_SHORTCUTS,
  shortcutMessages,
} from "../../../../src/features/viewer/input/shortcuts";

describe("shortcutMessages", () => {
  it("presses the keys in order and releases them in reverse", () => {
    expect(shortcutMessages(["ControlLeft", "ShiftLeft", "Escape"])).toEqual([
      { type: "input.key", payload: { code: "ControlLeft", pressed: true } },
      { type: "input.key", payload: { code: "ShiftLeft", pressed: true } },
      { type: "input.key", payload: { code: "Escape", pressed: true } },
      { type: "input.key", payload: { code: "Escape", pressed: false } },
      { type: "input.key", payload: { code: "ShiftLeft", pressed: false } },
      { type: "input.key", payload: { code: "ControlLeft", pressed: false } },
    ]);
  });

  it("offers the requested combinations, each with codes the protocol accepts", () => {
    expect(KEYBOARD_SHORTCUTS.map((shortcut) => shortcut.label)).toEqual([
      "Ctrl+Esc",
      "Ctrl+Shift+Esc",
      "Alt+Delete",
      "Alt+Tab",
      "Alt+Shift+Tab",
      "Print Screen",
      "Alt+Print Screen",
      "Ctrl+Alt+F12",
      "F12",
      "Ctrl+F12",
    ]);
    for (const shortcut of KEYBOARD_SHORTCUTS) {
      for (const code of shortcut.codes) {
        expect(code).toMatch(/^[A-Za-z0-9]{1,32}$/);
      }
    }
  });
});
