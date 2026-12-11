import { useEffect } from "react";
import { keyboardLock } from "./keyboard-lock";

/**
 * Holds the Keyboard Lock while `active`, so shortcuts reach the device instead of the
 * technician's own browser and Windows (ADR-0009). Browsers grant it only in full screen the
 * page asked for; elsewhere, or where the API does not exist, the keys simply stay with the
 * browser. Holding Esc still leaves full screen, which ends the lock.
 */
export function useKeyboardLock(active: boolean): void {
  useEffect(() => {
    const keyboard = keyboardLock(navigator);
    if (!active || keyboard === undefined) {
      return;
    }
    keyboard.lock().catch(() => {
      // Not granted (e.g. full screen ended first): the browser keeps its shortcuts.
    });
    return () => keyboard.unlock();
  }, [active]);
}
