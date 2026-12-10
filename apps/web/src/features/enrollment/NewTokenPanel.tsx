import { useState } from "react";
import buttons from "../../shared/styles/buttons.module.css";
import styles from "./EnrollmentPage.module.css";
import { agentServerUrl, installCommand } from "./install-command";

type NewTokenPanelProps = { label: string; plaintext: string; onDismiss: () => void };

/**
 * Shows a new token's plaintext and install command once. After "Done" it is
 * gone: the server keeps only the hash.
 */
export function NewTokenPanel({ label, plaintext, onDismiss }: NewTokenPanelProps) {
  const command = installCommand(agentServerUrl(window.location), plaintext);

  return (
    <section className={styles.newToken} aria-labelledby="new-token-heading">
      <h2 id="new-token-heading">Token “{label}” created</h2>
      <p>Copy it now. It will not be shown again.</p>
      <CopyField label="Token" value={plaintext} />
      <CopyField
        label="Install command (elevated PowerShell, in a clone of the repository)"
        value={command}
      />
      <button type="button" className={buttons.primary} onClick={onDismiss}>
        Done
      </button>
    </section>
  );
}

function CopyField({ label, value }: { label: string; value: string }) {
  const [copied, setCopied] = useState(false);

  async function copy() {
    await navigator.clipboard.writeText(value);
    setCopied(true);
  }

  return (
    <div className={styles.copyField}>
      <span className={styles.copyLabel}>{label}</span>
      <code>{value}</code>
      <button type="button" className={buttons.button} onClick={copy}>
        {copied ? "Copied" : "Copy"}
      </button>
    </div>
  );
}
