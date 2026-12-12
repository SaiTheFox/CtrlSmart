import { type RefObject, useCallback, useEffect, useState } from "react";

/**
 * Whether `element` is the page's full-screen element, and functions that put it in full
 * screen and take it out. The browser decides when full screen ends (Esc, F11, switching tabs),
 * so this follows `fullscreenchange` rather than tracking its own state.
 */
export function useFullscreen(element: RefObject<HTMLElement | null>): {
  fullscreen: boolean;
  enterFullscreen: () => Promise<void>;
  exitFullscreen: () => Promise<void>;
} {
  const [fullscreen, setFullscreen] = useState(false);
  useEffect(() => {
    const update = () =>
      setFullscreen(element.current !== null && document.fullscreenElement === element.current);
    document.addEventListener("fullscreenchange", update);
    return () => document.removeEventListener("fullscreenchange", update);
  }, [element]);
  const enterFullscreen = useCallback(async () => {
    try {
      await element.current?.requestFullscreen();
    } catch {
      // Refused (no user gesture, or blocked by the browser): the viewer simply stays windowed.
    }
  }, [element]);
  const exitFullscreen = useCallback(async () => {
    if (document.fullscreenElement !== null) {
      await document.exitFullscreen().catch(() => {
        // Already leaving (the user pressed Esc at the same moment): nothing to do.
      });
    }
  }, []);
  return { fullscreen, enterFullscreen, exitFullscreen };
}
