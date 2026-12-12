import { Link } from "react-router";
import { PATHS } from "../../../app/paths";
import { KEYBOARD_SHORTCUTS, type KeyboardShortcut } from "../input/shortcuts";
import { describeSession } from "../session-messages";
import { isFinished, type SessionState } from "../session-state";
import { Icon } from "./icons";
import { POWER_ITEMS, type PowerAction } from "./power-actions";
import { ToolbarMenu } from "./ToolbarMenu";
import styles from "./ViewerToolbar.module.css";

/** What the toolbar can ask the viewer to do. */
export type ToolbarActions = {
  toggleControl: () => void;
  ctrlAltDel: () => void;
  shortcut: (shortcut: KeyboardShortcut) => void;
  paste: () => void;
  power: (action: PowerAction) => void;
  toggleActualSize: () => void;
  toggleStats: () => void;
  toggleFullscreen: () => void;
  reconnect: () => void;
};

type ViewerToolbarProps = {
  hostname: string;
  state: SessionState;
  /** A short confirmation of the last action ("Sent Ctrl+Alt+Del"), or null. */
  notice: string | null;
  canControl: boolean;
  controlling: boolean;
  fullscreen: boolean;
  actualSize: boolean;
  showStats: boolean;
  actions: ToolbarActions;
};

const NEEDS_CONTROL = "Take control first";

/**
 * The bar above the remote screen, shown windowed and in full screen: the device on the left,
 * what to do to it in the middle, how to view it on the right.
 */
export function ViewerToolbar(props: ViewerToolbarProps) {
  const { hostname, state, notice, fullscreen, actions } = props;
  return (
    <header className={styles.toolbar}>
      <div className={styles.identity}>
        <Link to={PATHS.devices} className={styles.back} title="Back to devices">
          <Icon name="back" className={styles.icon} />
          <span className={styles.label}>Devices</span>
        </Link>
        <span className={styles.device}>
          <Icon name="monitor" className={styles.icon} />
          <h1 className={styles.hostname} title={hostname}>
            {hostname}
          </h1>
        </span>
        <output className={`${styles.state} ${styles[`state-${state.kind}`] ?? ""}`}>
          {describeSession(state)}
        </output>
        <span className={styles.notice} aria-live="polite">
          {notice}
        </span>
      </div>
      {isFinished(state) ? (
        <div className={styles.controls}>
          <button
            type="button"
            className={`${styles.tool} ${styles.toolOn}`}
            onClick={actions.reconnect}
          >
            Reconnect
          </button>
        </div>
      ) : (
        <DeviceControls {...props} />
      )}
      <div className={styles.view}>
        <button
          type="button"
          className={styles.tool}
          aria-pressed={props.actualSize}
          title={
            props.actualSize ? "Fit the screen to the window" : "Show the screen pixel for pixel"
          }
          onClick={actions.toggleActualSize}
        >
          <Icon name="actualSize" className={styles.icon} />
          <span className={styles.label}>Actual size</span>
        </button>
        <button
          type="button"
          className={styles.tool}
          aria-pressed={props.showStats}
          title="Connection statistics"
          onClick={actions.toggleStats}
        >
          <Icon name="stats" className={styles.icon} />
          <span className={styles.label}>Stats</span>
        </button>
        <button
          type="button"
          className={`${styles.tool} ${styles.toolStrong}`}
          title={
            fullscreen
              ? "Back to a window (or hold Esc)"
              : "While you control the device in full screen, shortcuts such as the Windows key, Alt+Tab and Ctrl+W go to the device (Chrome and Edge). Hold Esc to leave."
          }
          onClick={actions.toggleFullscreen}
        >
          <Icon name={fullscreen ? "exitFullscreen" : "enterFullscreen"} className={styles.icon} />
          <span className={styles.label}>{fullscreen ? "Windowed" : "Full screen"}</span>
        </button>
      </div>
    </header>
  );
}

/** The middle group: control, then everything that needs it, then Power. */
function DeviceControls({ canControl, controlling, actions }: ViewerToolbarProps) {
  const locked = !controlling;
  return (
    <div className={styles.controls}>
      <button
        type="button"
        className={controlling ? `${styles.tool} ${styles.toolOn}` : styles.tool}
        aria-pressed={controlling}
        disabled={!canControl}
        title="While on, the mouse and keyboard act on the device. Click the screen to type."
        onClick={actions.toggleControl}
      >
        <Icon name="pointer" className={styles.icon} />
        <span className={styles.label}>{controlling ? "Stop control" : "Take control"}</span>
      </button>
      <span className={styles.divider} aria-hidden="true" />
      <button
        type="button"
        className={styles.tool}
        disabled={locked}
        title={
          locked
            ? NEEDS_CONTROL
            : "Show the Windows security screen (lock, switch user, Task Manager)"
        }
        onClick={actions.ctrlAltDel}
      >
        <Icon name="shield" className={styles.icon} />
        <span className={styles.label}>Ctrl+Alt+Del</span>
      </button>
      <ToolbarMenu
        label="Shortcuts"
        icon="keyboard"
        title={locked ? NEEDS_CONTROL : "Send a key combination"}
        disabled={locked}
        items={KEYBOARD_SHORTCUTS.map((shortcut) => ({
          key: shortcut.label,
          label: shortcut.label,
          onSelect: () => actions.shortcut(shortcut),
        }))}
      />
      <button
        type="button"
        className={styles.tool}
        disabled={locked}
        title={locked ? NEEDS_CONTROL : "Type your clipboard's text on the device, key by key"}
        onClick={actions.paste}
      >
        <Icon name="clipboard" className={styles.icon} />
        <span className={styles.label}>Paste as keystrokes</span>
      </button>
      <span className={styles.divider} aria-hidden="true" />
      <ToolbarMenu
        label="Power"
        icon="power"
        title="Disconnect, or lock, sign out, restart or shut down the device"
        items={POWER_ITEMS.map((item) => ({
          key: item.action,
          label: item.label,
          disabled: item.needsControl && locked,
          danger: item.action === "restart" || item.action === "shut_down",
          separated: item.action === "lock",
          onSelect: () => actions.power(item.action),
        }))}
      />
    </div>
  );
}
