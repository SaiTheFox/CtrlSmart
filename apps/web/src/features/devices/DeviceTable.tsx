import type { DeviceSummary } from "@ctrlsmart/protocol";
import { formatRelativeTime } from "../../shared/format/relative-time";
import page from "../../shared/styles/page.module.css";
import styles from "./DeviceListPage.module.css";

/** "0.1.0+<commit>" → "0.1.0". The build metadata stays available in the cell's tooltip. */
function releaseVersion(version: string): string {
  return version.split("+")[0] ?? version;
}

type DeviceTableProps = { devices: readonly DeviceSummary[]; now: number };

/** One row per device: status, name, OS, agent version and when it was last seen. */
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
          </tr>
        ))}
      </tbody>
    </table>
  );
}
