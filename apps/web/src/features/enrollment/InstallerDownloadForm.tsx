import { type SyntheticEvent, useState } from "react";
import buttons from "../../shared/styles/buttons.module.css";
import styles from "./EnrollmentPage.module.css";
import { INSTALLER_DOWNLOAD_PATH, installerDownloadProblem } from "./installer-download";

const DOWNLOAD_FRAME_NAME = "agent-installer-download";

/**
 * Downloads the agent installer named with `token`, so running it installs and enrolls
 * (ADR-0011). A plain form post: the token stays out of URLs, and the browser shows the
 * download's progress. It targets a hidden frame so an error does not replace the page.
 */
export function InstallerDownloadForm({ token }: { token: string }) {
  const [problem, setProblem] = useState<string | null>(null);

  function onFrameLoad(event: SyntheticEvent<HTMLIFrameElement>) {
    const page = event.currentTarget.contentDocument;
    setProblem(installerDownloadProblem(page === null ? null : (page.body?.textContent ?? "")));
  }

  return (
    <form
      className={styles.installerDownload}
      method="post"
      action={INSTALLER_DOWNLOAD_PATH}
      target={DOWNLOAD_FRAME_NAME}
      onSubmit={() => setProblem(null)}
    >
      <input type="hidden" name="token" value={token} />
      <button type="submit" className={buttons.primary}>
        Download installer
      </button>
      <span className={styles.copyLabel}>
        Run it on the machine to install and enroll it. Its file name holds the token, so delete it
        once the machine shows up.
      </span>
      <iframe name={DOWNLOAD_FRAME_NAME} title="Installer download" hidden onLoad={onFrameLoad} />
      {problem !== null && (
        <p className={styles.formProblem} role="alert">
          {problem}
        </p>
      )}
    </form>
  );
}
