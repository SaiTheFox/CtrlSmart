import { useRef, useState } from "react";
import { Link, useParams } from "react-router";
import { PATHS } from "../../app/paths";
import buttons from "../../shared/styles/buttons.module.css";
import { useKeyboardLock } from "./input/use-keyboard-lock";
import { useRemoteInput } from "./input/use-remote-input";
import { ScreenVideo } from "./ScreenVideo";
import { StatsOverlay } from "./StatsOverlay";
import { describeSession } from "./session-messages";
import { isFinished } from "./session-state";
import { useConnectionStats } from "./use-connection-stats";
import { useDevice } from "./use-device";
import { useFullscreen } from "./use-fullscreen";
import { useRemoteSession } from "./use-remote-session";
import styles from "./ViewerPage.module.css";

/** `/devices/:deviceId/view`: the full-window live view of one device's screen (brief §9.1). */
export function ViewerPage() {
  const { deviceId = "" } = useParams();
  const device = useDevice(deviceId);
  const session = useRemoteSession(deviceId);
  const [showStats, setShowStats] = useState(false);
  const [actualSize, setActualSize] = useState(false);
  const stage = useRef<HTMLDivElement>(null);
  const video = useRef<HTMLVideoElement>(null);
  const stats = useConnectionStats(session.getStats, showStats && session.state.kind === "live");
  const { state } = session;
  const finished = isFinished(state);
  const display = state.kind === "live" || state.kind === "connecting" ? state.display : null;
  const canControl = state.kind === "live" && session.inputChannel !== null;
  const controlling = canControl && session.control;
  useRemoteInput(video, session.inputChannel, controlling);
  const { fullscreen, enterFullscreen } = useFullscreen(stage);
  useKeyboardLock(fullscreen && controlling);

  async function goFullscreen() {
    await enterFullscreen();
    // The toolbar button that had focus is hidden now: give the keys to the screen.
    if (controlling) {
      video.current?.focus();
    }
  }

  return (
    <div className={styles.viewer}>
      <header className={styles.toolbar}>
        <Link to={PATHS.devices} className={styles.back}>
          ← Devices
        </Link>
        <h1 className={styles.title}>{device.data?.hostname ?? "Device"}</h1>
        <output className={styles[`state-${state.kind}`]}>{describeSession(state)}</output>
        <div className={styles.actions}>
          {finished ? (
            <button type="button" className={buttons.primary} onClick={session.reconnect}>
              Reconnect
            </button>
          ) : (
            <>
              <button
                type="button"
                className={controlling ? buttons.primary : buttons.button}
                aria-pressed={controlling}
                disabled={!canControl}
                title="While on, the mouse and keyboard act on the device. Click the screen to type."
                onClick={() => session.setControl(!session.control)}
              >
                {controlling ? "Stop control" : "Take control"}
              </button>
              <button
                type="button"
                className={buttons.button}
                aria-pressed={actualSize}
                onClick={() => setActualSize((value) => !value)}
              >
                {actualSize ? "Fit to window" : "Actual size"}
              </button>
              <button
                type="button"
                className={buttons.button}
                aria-pressed={showStats}
                onClick={() => setShowStats((value) => !value)}
              >
                Stats
              </button>
              <button
                type="button"
                className={buttons.button}
                title="While you control the device in full screen, shortcuts such as the Windows key, Alt+Tab and Ctrl+W go to the device (Chrome and Edge). Hold Esc to leave full screen."
                onClick={() => void goFullscreen()}
              >
                Full screen
              </button>
              <button type="button" className={buttons.danger} onClick={session.disconnect}>
                Disconnect
              </button>
            </>
          )}
        </div>
      </header>
      <div ref={stage} className={actualSize ? styles.stageScroll : styles.stage}>
        {session.stream !== null && !finished ? (
          <ScreenVideo
            stream={session.stream}
            actualSize={actualSize ? display : null}
            videoRef={video}
            controlling={controlling}
          />
        ) : (
          <p className={styles.placeholder}>{describeSession(state)}</p>
        )}
        {showStats && !finished && <StatsOverlay stats={stats} />}
      </div>
    </div>
  );
}
