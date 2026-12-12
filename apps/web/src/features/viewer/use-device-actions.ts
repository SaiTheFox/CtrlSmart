import type { SessionCommand } from "@ctrlsmart/protocol";
import { type RefObject, useCallback, useEffect, useState } from "react";
import { encodeInput, type InputMessage } from "./input/input-messages";
import { MAX_PASTE_LENGTH, pasteMessages } from "./input/paste-text";
import { type KeyboardShortcut, shortcutMessages } from "./input/shortcuts";

/** How long a toolbar notice ("Sent Ctrl+Alt+Del") stays up. */
const NOTICE_DURATION_MS = 4000;

const COMMAND_NOTICES: Record<SessionCommand, string> = {
  ctrl_alt_del: "Sent Ctrl+Alt+Del",
  lock: "Locking the device",
  sign_out: "Signing the user out",
  restart: "Restarting the device",
  shut_down: "Shutting the device down",
};

type DeviceActionsInput = {
  channel: RTCDataChannel | null;
  sendCommand: (command: SessionCommand) => void;
  video: RefObject<HTMLVideoElement | null>;
  controlling: boolean;
};

/**
 * The toolbar's device actions (ADR-0012): key combinations and pasted text go over the `input`
 * data channel like typed keys; commands go through the server, which records them. Each action
 * leaves a short notice and gives the keyboard back to the remote screen.
 */
export function useDeviceActions({ channel, sendCommand, video, controlling }: DeviceActionsInput) {
  const [notice, setNotice] = useState<string | null>(null);
  useEffect(() => {
    if (notice === null) {
      return;
    }
    const timer = setTimeout(() => setNotice(null), NOTICE_DURATION_MS);
    return () => clearTimeout(timer);
  }, [notice]);

  const refocus = useCallback(() => {
    if (controlling) {
      video.current?.focus();
    }
  }, [controlling, video]);
  const sendInput = useCallback(
    (messages: InputMessage[]) => {
      if (channel?.readyState === "open") {
        for (const message of messages) {
          channel.send(encodeInput(message));
        }
      }
    },
    [channel],
  );

  const shortcut = useCallback(
    (combination: KeyboardShortcut) => {
      sendInput(shortcutMessages(combination.codes));
      setNotice(`Sent ${combination.label}`);
      refocus();
    },
    [sendInput, refocus],
  );
  const command = useCallback(
    (name: SessionCommand) => {
      sendCommand(name);
      setNotice(COMMAND_NOTICES[name]);
      refocus();
    },
    [sendCommand, refocus],
  );
  const typeText = useCallback(
    (text: string) => {
      if (text.length === 0) {
        setNotice("The clipboard has no text");
      } else if (text.length > MAX_PASTE_LENGTH) {
        setNotice(`Too long to type: ${MAX_PASTE_LENGTH.toLocaleString()} characters at most`);
      } else {
        sendInput(pasteMessages(text));
        setNotice(`Typing ${text.length.toLocaleString()} characters`);
      }
      refocus();
    },
    [sendInput, refocus],
  );

  return { notice, shortcut, command, typeText, refocus };
}

/** The clipboard's text, or null when the browser will not share it. */
export async function readClipboardText(): Promise<string | null> {
  try {
    return (await navigator.clipboard?.readText()) ?? null;
  } catch {
    // Permission refused or not supported: the caller offers a paste box instead.
    return null;
  }
}
