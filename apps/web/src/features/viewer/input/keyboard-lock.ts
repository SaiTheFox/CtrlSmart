/**
 * The Keyboard Lock API (navigator.keyboard), which Chromium-based browsers (Chrome, Edge)
 * implement and others do not. While a page in full screen holds the lock, the browser gives it
 * the keys it and the operating system normally keep: the Windows key, Alt+Tab, Ctrl+W, Ctrl+T,
 * Ctrl+N, Esc. Ctrl+Alt+Del always stays with Windows.
 */
export type KeyboardLock = {
  lock(keyCodes?: string[]): Promise<void>;
  unlock(): void;
};

/** `navigator`'s Keyboard Lock API, or undefined where the browser does not implement it. */
export function keyboardLock(browser: object): KeyboardLock | undefined {
  const keyboard = "keyboard" in browser ? browser.keyboard : undefined;
  return isKeyboardLock(keyboard) ? keyboard : undefined;
}

function isKeyboardLock(value: unknown): value is KeyboardLock {
  return (
    typeof value === "object" &&
    value !== null &&
    "lock" in value &&
    typeof value.lock === "function" &&
    "unlock" in value &&
    typeof value.unlock === "function"
  );
}
