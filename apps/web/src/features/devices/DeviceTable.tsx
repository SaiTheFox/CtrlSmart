import type { DeviceSummary } from "@ctrlsmart/protocol";
import { Link } from "react-router";
import { deviceViewPath } from "../../app/paths";
import { formatRelativeTime } from "../../shared/format/relative-time";
import buttons from "../../shared/styles/buttons.module.css";
import page from "../../shared/styles/page.module.css";
import styles from "./DeviceListPage.module.css";

/** "0.1.0+<commit>" → "0.1.0". The build metadata stays available in the cell's tooltip. */
function releaseVersion(version: string): string {
  return version.split("+")[0] ?? version;
}

type DeviceTableProps = { devices: readonly DeviceSummary[]; now: number };

/** One row per device: status, name, OS, agent version, when it was last seen, and View. */
export function DeviceTable({ devices, now }: DeviceTableProps) {
  return (
    <table className={page.table}>
      <thead>
        <tr>
          <th scope="col">Status</th>
          <th scope="col">Hostname</th>
          <th scope="col">Operating system</th>
          <th scope="col">Agent</th>
          <th scope="col">Last seen</th>
          <th scope="col">
            <span className={page.visuallyHidden}>Actions</span>
          </th>
        </tr>
      </thead>
      <tbody>
        {devices.map((device) => (
          <tr key={device.id}>
            <td>
              <span className={device.status === "online" ? styles.online : styles.offline}>
                {device.status === "online" ? "Online" : "Offline"}
              </span>
            </td>
            <td className={styles.hostname}>{device.hostname}</td>
            <td>
              {device.osName} <span className={page.muted}>({device.osBuild})</span>
            </td>
            <td title={device.agentVersion}>{releaseVersion(device.agentVersion)}</td>
            <td>
              {device.status === "online"
                ? "Now"
                : device.lastSeenAt === null
                  ? "Never"
                  : formatRelativeTime(device.lastSeenAt, now)}
            </td>
            <td>
              {device.status === "online" ? (
                <Link to={deviceViewPath(device.id)} className={buttons.primary}>
                  View
                </Link>
              ) : (
                <button
                  type="button"
                  className={buttons.button}
                  disabled
                  title="The device is offline"
                >
                  View
                </button>
              )}
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
