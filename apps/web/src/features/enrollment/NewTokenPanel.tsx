import type { AgentInstaller } from "@ctrlsmart/protocol";
import { useState } from "react";
import buttons from "../../shared/styles/buttons.module.css";
import styles from "./EnrollmentPage.module.css";
import { InstallerDownloadForm } from "./InstallerDownloadForm";
import { agentServerUrl, installCommand, msiInstallCommand } from "./install-command";

type NewTokenPanelProps = {
  label: string;
  plaintext: string;
  /** The MSI to install with; without one, the panel shows the dev install script. */
  installer: AgentInstaller | null | undefined;
  onDismiss: () => void;
};

/**
 * Shows a new token's plaintext, its installer download and install command once. After
 * "Done" it is gone: the server keeps only the hash.
 */
export function NewTokenPanel({ label, plaintext, installer, onDismiss }: NewTokenPanelProps) {
  const serverUrl = agentServerUrl(window.location);
  const [commandLabel, command] = installer
    ? [
        "Or install from the command line, e.g. from a deployment tool (elevated, in the folder with the installer from “Download without a token”)",
        msiInstallCommand(installer.fileName, serverUrl, plaintext),
      ]
    : [
        "Install command (elevated PowerShell, in a clone of the repository)",
        installCommand(serverUrl, plaintext),
      ];

  return (
    <section className={styles.newToken} aria-labelledby="new-token-heading">
      <h2 id="new-token-heading">Token “{label}” created</h2>
      <p>Copy it now. It will not be shown again.</p>
      {installer && <InstallerDownloadForm token={plaintext} />}
      <CopyField label="Token" value={plaintext} />
      <CopyField label={commandLabel} value={command} />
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
