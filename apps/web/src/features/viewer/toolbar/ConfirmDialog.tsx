import buttons from "../../../shared/styles/buttons.module.css";
import type { Confirmation } from "./power-actions";
import { ToolbarDialog } from "./ToolbarDialog";
import styles from "./ViewerToolbar.module.css";

type ConfirmDialogProps = {
  /** The question to ask, or null when nothing is waiting. */
  confirmation: Confirmation | null;
  onConfirm: () => void;
  onCancel: () => void;
};

/** Asks before a power action that loses unsaved work. Cancel has focus, so Enter does no harm. */
export function ConfirmDialog({ confirmation, onConfirm, onCancel }: ConfirmDialogProps) {
  return (
    <ToolbarDialog
      open={confirmation !== null}
      title={confirmation?.title ?? ""}
      onCancel={onCancel}
    >
      <p className={styles.dialogBody}>{confirmation?.body}</p>
      <div className={styles.dialogActions}>
        {/* biome-ignore lint/a11y/noAutofocus: a dialog's safe choice should take focus. */}
        <button type="button" className={buttons.button} autoFocus onClick={onCancel}>
          Cancel
        </button>
        <button type="button" className={buttons.danger} onClick={onConfirm}>
          {confirmation?.confirmLabel}
        </button>
      </div>
    </ToolbarDialog>
  );
}
