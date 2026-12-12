import { useState } from "react";
import buttons from "../../../shared/styles/buttons.module.css";
import { MAX_PASTE_LENGTH } from "../input/paste-text";
import { ToolbarDialog } from "./ToolbarDialog";
import styles from "./ViewerToolbar.module.css";

type PasteDialogProps = {
  open: boolean;
  onType: (text: string) => void;
  onCancel: () => void;
};

/**
 * Where to paste text when the browser will not let the page read the clipboard (permission
 * refused, or a browser without clipboard reading). The text is typed on the device as keys.
 */
export function PasteDialog({ open, onType, onCancel }: PasteDialogProps) {
  const [text, setText] = useState("");
  const tooLong = text.length > MAX_PASTE_LENGTH;
  const close = (then: () => void) => {
    setText("");
    then();
  };
  return (
    <ToolbarDialog open={open} title="Paste as keystrokes" onCancel={() => close(onCancel)}>
      <p className={styles.dialogBody}>
        This browser did not share the clipboard. Paste the text here (Ctrl+V) to type it on the
        device.
      </p>
      <textarea
        className={styles.pasteText}
        aria-label="Text to type on the device"
        value={text}
        // biome-ignore lint/a11y/noAutofocus: the dialog exists to receive a paste.
        autoFocus
        spellCheck={false}
        onChange={(event) => setText(event.target.value)}
      />
      <p className={styles.pasteCount}>
        {text.length.toLocaleString()} / {MAX_PASTE_LENGTH.toLocaleString()} characters
        {tooLong && " — too long to type"}
      </p>
      <div className={styles.dialogActions}>
        <button type="button" className={buttons.button} onClick={() => close(onCancel)}>
          Cancel
        </button>
        <button
          type="button"
          className={buttons.primary}
          disabled={text.length === 0 || tooLong}
          onClick={() => close(() => onType(text))}
        >
          Type it
        </button>
      </div>
    </ToolbarDialog>
  );
}
