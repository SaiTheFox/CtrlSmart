import type { AgentInstaller } from "@ctrlsmart/protocol";
import { formatFileSize } from "../../shared/format/file-size";
import { formatRelativeTime } from "../../shared/format/relative-time";
import buttons from "../../shared/styles/buttons.module.css";
import page from "../../shared/styles/page.module.css";
import styles from "./EnrollmentPage.module.css";
import { installerDownloadPath } from "./use-agent-installer";

type AgentInstallerPanelProps = {
  /** Undefined while loading or after a failed request. */
  installer: AgentInstaller | null | undefined;
  failed: boolean;
};

/** The agent MSI download, or how to publish one when none has been uploaded (ADR-0010). */
export function AgentInstallerPanel({ installer, failed }: AgentInstallerPanelProps) {
  const note = `${page.muted} ${styles.installerNote}`;
  if (failed) {
    return <p className={note}>Could not check for an agent installer.</p>;
  }
  if (installer === undefined) {
    return <p className={note}>Checking for an agent installer…</p>;
  }
  if (installer === null) {
    return (
      <p className={note}>
        No agent installer has been uploaded yet. Build one with{" "}
        <code>apps/agent/scripts/build-msi.ps1</code> and upload it (see{" "}
        <code>docs/runbooks/agent-installer.md</code>). Until then, install from a clone of the
        repository.
      </p>
    );
  }

  return (
    <div className={styles.installer}>
      <span>
        Agent installer <strong>{installer.fileName}</strong>
        <span className={page.muted}>
          {" "}
          · {formatFileSize(installer.sizeBytes)} · uploaded{" "}
          {formatRelativeTime(installer.uploadedAt, Date.now())}
        </span>
      </span>
      <a
        className={buttons.button}
        href={installerDownloadPath(installer.fileName)}
        download
        title="For upgrades and command-line installs with ENROLLMENTTOKEN. To install on a new machine, create a token and download the installer there."
      >
        Download without a token
      </a>
    </div>
  );
}
