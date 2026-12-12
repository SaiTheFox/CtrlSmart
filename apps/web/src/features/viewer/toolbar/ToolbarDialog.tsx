import { type ReactNode, useEffect, useId, useRef } from "react";
import styles from "./ViewerToolbar.module.css";

type ToolbarDialogProps = {
  open: boolean;
  title: string;
  /** Called when the dialog closes without its action: Cancel, Esc. */
  onCancel: () => void;
  children: ReactNode;
};

/**
 * A modal dialog for the viewer. Native `<dialog>` opens in the browser's top layer, so it shows
 * over the viewer in full screen too, where `window.confirm` would leave full screen.
 */
export function ToolbarDialog({ open, title, onCancel, children }: ToolbarDialogProps) {
  const dialog = useRef<HTMLDialogElement>(null);
  const titleId = useId();
  useEffect(() => {
    const element = dialog.current;
    if (element === null) {
      return;
    }
    if (open && !element.open) {
      element.showModal();
    } else if (!open && element.open) {
      element.close();
    }
  }, [open]);
  return (
    <dialog ref={dialog} className={styles.dialog} aria-labelledby={titleId} onClose={onCancel}>
      {open && (
        <>
          <h2 id={titleId} className={styles.dialogTitle}>
            {title}
          </h2>
          {children}
        </>
      )}
    </dialog>
  );
}
