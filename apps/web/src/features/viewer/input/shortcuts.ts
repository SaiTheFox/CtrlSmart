import { MESSAGE_TYPES } from "@ctrlsmart/protocol";
import type { InputMessage } from "./input-messages";

/** A key combination the toolbar can send, as `KeyboardEvent.code` values in pressing order. */
export type KeyboardShortcut = {
  label: string;
  codes: readonly string[];
};

/**
 * The toolbar's Keyboard shortcuts menu: combinations the technician's own computer would act on
 * instead of sending (outside full screen), or that are awkward to press. Ctrl+Alt+Del has its
 * own button, because Windows only accepts it from the agent's service (ADR-0012).
 */
export const KEYBOARD_SHORTCUTS: readonly KeyboardShortcut[] = [
  { label: "Ctrl+Esc", codes: ["ControlLeft", "Escape"] },
  { label: "Ctrl+Shift+Esc", codes: ["ControlLeft", "ShiftLeft", "Escape"] },
  { label: "Alt+Delete", codes: ["AltLeft", "Delete"] },
  { label: "Alt+Tab", codes: ["AltLeft", "Tab"] },
  { label: "Alt+Shift+Tab", codes: ["AltLeft", "ShiftLeft", "Tab"] },
  { label: "Print Screen", codes: ["PrintScreen"] },
  { label: "Alt+Print Screen", codes: ["AltLeft", "PrintScreen"] },
  { label: "Ctrl+Alt+F12", codes: ["ControlLeft", "AltLeft", "F12"] },
  { label: "F12", codes: ["F12"] },
  { label: "Ctrl+F12", codes: ["ControlLeft", "F12"] },
];

/** Presses each key in order, then releases them in reverse, as a person would. */
export function shortcutMessages(codes: readonly string[]): InputMessage[] {
  const press = codes.map(
    (code): InputMessage => ({ type: MESSAGE_TYPES.inputKey, payload: { code, pressed: true } }),
  );
  const release = [...codes]
    .reverse()
    .map(
      (code): InputMessage => ({ type: MESSAGE_TYPES.inputKey, payload: { code, pressed: false } }),
    );
  return [...press, ...release];
}
