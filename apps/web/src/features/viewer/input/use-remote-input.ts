import { MESSAGE_TYPES } from "@ctrlsmart/protocol";
import { type RefObject, useEffect } from "react";
import { encodeInput, type InputMessage, mouseButton } from "./input-messages";
import { pointerPosition, type ScreenFraction } from "./pointer-position";
import { wheelUnits } from "./wheel-units";

/**
 * Sends the technician's mouse and keyboard to the agent over the `input` data channel while
 * `enabled` (ADR-0009). Listens on the video element itself: positions are worked out from its
 * image, and it takes keyboard focus when clicked. Moves go out at most once per animation
 * frame, and the latest position always goes out before a button. Losing focus or switching
 * control off releases everything held on the endpoint.
 */
export function useRemoteInput(
  video: RefObject<HTMLVideoElement | null>,
  channel: RTCDataChannel | null,
  enabled: boolean,
): void {
  useEffect(() => {
    const element = video.current;
    if (!enabled || channel === null || element === null) {
      return;
    }
    const send = (message: InputMessage) => {
      if (channel.readyState === "open") {
        channel.send(encodeInput(message));
      }
    };
    const listeners = inputListeners(element, send);
    for (const [type, listener] of listeners) {
      element.addEventListener(type, listener, { passive: false });
    }
    // Leaving full screen takes the keyboard back, often mid-keypress (Esc is held to leave),
    // so the key-up may never arrive.
    const release = () => send({ type: MESSAGE_TYPES.inputRelease, payload: {} });
    document.addEventListener("fullscreenchange", release);
    return () => {
      for (const [type, listener] of listeners) {
        element.removeEventListener(type, listener);
      }
      document.removeEventListener("fullscreenchange", release);
      release();
    };
  }, [video, channel, enabled]);
}

type Listener = (event: Event) => void;

function inputListeners(
  element: HTMLVideoElement,
  send: (message: InputMessage) => void,
): Array<[string, Listener]> {
  const moves = new MoveThrottle((position) =>
    send({ type: MESSAGE_TYPES.inputMove, payload: position }),
  );
  const locate = (event: MouseEvent) =>
    pointerPosition(event.clientX, event.clientY, element.getBoundingClientRect(), {
      width: element.videoWidth,
      height: element.videoHeight,
    });
  const onButton = (event: PointerEvent, pressed: boolean) => {
    const button = mouseButton(event.button);
    const located = locate(event);
    if (button === undefined || located === null || (pressed && !located.onImage)) {
      return;
    }
    event.preventDefault();
    if (pressed) {
      element.focus();
      element.setPointerCapture(event.pointerId);
    }
    moves.flush(located.position);
    send({ type: MESSAGE_TYPES.inputButton, payload: { button, pressed } });
  };
  const onKey = (event: KeyboardEvent, pressed: boolean) => {
    if (event.code === "") {
      return;
    }
    // Keep the browser from acting on the keys itself (e.g. Backspace, F5, Ctrl+S).
    event.preventDefault();
    send({ type: MESSAGE_TYPES.inputKey, payload: { code: event.code, pressed } });
  };
  return [
    [
      "pointermove",
      (event) => {
        const located = locate(event as PointerEvent);
        // Over the bars, only a drag that started on the image keeps moving the pointer.
        if (located !== null && (located.onImage || (event as PointerEvent).buttons !== 0)) {
          moves.queue(located.position);
        }
      },
    ],
    ["pointerdown", (event) => onButton(event as PointerEvent, true)],
    ["pointerup", (event) => onButton(event as PointerEvent, false)],
    [
      "wheel",
      (event) => {
        const wheel = event as WheelEvent;
        wheel.preventDefault();
        const { dx, dy } = wheelUnits(wheel.deltaMode, wheel.deltaX, wheel.deltaY);
        if (dx !== 0 || dy !== 0) {
          send({ type: MESSAGE_TYPES.inputWheel, payload: { dx, dy } });
        }
      },
    ],
    ["contextmenu", (event) => event.preventDefault()],
    ["keydown", (event) => onKey(event as KeyboardEvent, true)],
    ["keyup", (event) => onKey(event as KeyboardEvent, false)],
    ["blur", () => send({ type: MESSAGE_TYPES.inputRelease, payload: {} })],
  ];
}

/** Coalesces pointer moves to one per animation frame; pointer events can fire far faster. */
class MoveThrottle {
  private pending: ScreenFraction | null = null;
  private frame = 0;

  constructor(private readonly send: (position: ScreenFraction) => void) {}

  queue(position: ScreenFraction): void {
    this.pending = position;
    if (this.frame === 0) {
      this.frame = requestAnimationFrame(() => {
        this.frame = 0;
        this.sendPending();
      });
    }
  }

  /** Sends `position` now (dropping any queued move), e.g. right before a button event. */
  flush(position: ScreenFraction): void {
    cancelAnimationFrame(this.frame);
    this.frame = 0;
    this.pending = position;
    this.sendPending();
  }

  private sendPending(): void {
    if (this.pending !== null) {
      this.send(this.pending);
      this.pending = null;
    }
  }
}
