import { useRef, useState } from "react";
import { useParams } from "react-router";
import { useKeyboardLock } from "./input/use-keyboard-lock";
import { useRemoteInput } from "./input/use-remote-input";
import { ScreenVideo } from "./ScreenVideo";
import { StatsOverlay } from "./StatsOverlay";
import { describeSession } from "./session-messages";
import { isFinished } from "./session-state";
import { ConfirmDialog } from "./toolbar/ConfirmDialog";
import { PasteDialog } from "./toolbar/PasteDialog";
import { type PowerAction, powerConfirmation } from "./toolbar/power-actions";
import { type ToolbarActions, ViewerToolbar } from "./toolbar/ViewerToolbar";
import { useConnectionStats } from "./use-connection-stats";
import { useDevice } from "./use-device";
import { readClipboardText, useDeviceActions } from "./use-device-actions";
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
  const [pendingPower, setPendingPower] = useState<PowerAction | null>(null);
  const [pasteOpen, setPasteOpen] = useState(false);
  // The whole viewer goes full screen, so the toolbar stays available there.
  const root = useRef<HTMLDivElement>(null);
  const video = useRef<HTMLVideoElement>(null);
  const stats = useConnectionStats(session.getStats, showStats && session.state.kind === "live");
  const { state } = session;
  const finished = isFinished(state);
  const hostname = device.data?.hostname ?? "Device";
  const display = state.kind === "live" || state.kind === "connecting" ? state.display : null;
  const canControl = state.kind === "live" && session.inputChannel !== null;
  const controlling = canControl && session.control;
  useRemoteInput(video, session.inputChannel, controlling);
  const { fullscreen, enterFullscreen, exitFullscreen } = useFullscreen(root);
  useKeyboardLock(fullscreen && controlling);
  const deviceActions = useDeviceActions({
    channel: session.inputChannel,
    sendCommand: session.sendCommand,
    video,
    controlling,
  });

  function runPower(action: PowerAction) {
    if (action === "disconnect") {
      session.disconnect();
    } else {
      deviceActions.command(action);
    }
  }

  const actions: ToolbarActions = {
    toggleControl: () => session.setControl(!session.control),
    ctrlAltDel: () => deviceActions.command("ctrl_alt_del"),
    shortcut: deviceActions.shortcut,
    paste: () => {
      void readClipboardText().then((text) =>
        text === null ? setPasteOpen(true) : deviceActions.typeText(text),
      );
    },
    power: (action) =>
      powerConfirmation(action, hostname) === null ? runPower(action) : setPendingPower(action),
    toggleActualSize: () => setActualSize((value) => !value),
    toggleStats: () => setShowStats((value) => !value),
    toggleFullscreen: () => {
      void (fullscreen ? exitFullscreen() : enterFullscreen()).then(deviceActions.refocus);
    },
    reconnect: session.reconnect,
  };

  return (
    <div ref={root} className={styles.viewer}>
      <ViewerToolbar
        hostname={hostname}
        state={state}
        notice={deviceActions.notice}
        canControl={canControl}
        controlling={controlling}
        fullscreen={fullscreen}
        actualSize={actualSize}
        showStats={showStats}
        actions={actions}
      />
      <div className={actualSize ? styles.stageScroll : styles.stage}>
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
      <ConfirmDialog
        confirmation={pendingPower === null ? null : powerConfirmation(pendingPower, hostname)}
        onConfirm={() => {
          if (pendingPower !== null) {
            runPower(pendingPower);
          }
          setPendingPower(null);
        }}
        onCancel={() => {
          setPendingPower(null);
          deviceActions.refocus();
        }}
      />
      <PasteDialog
        open={pasteOpen}
        onType={(text) => {
          setPasteOpen(false);
          deviceActions.typeText(text);
        }}
        onCancel={() => {
          setPasteOpen(false);
          deviceActions.refocus();
        }}
      />
    </div>
  );
}
