import { Link } from "react-router";
import { PATHS } from "../../app/paths";
import { errorMessage } from "../../shared/api/api-error";
import page from "../../shared/styles/page.module.css";
import styles from "./DeviceListPage.module.css";
import { DeviceTable } from "./DeviceTable";
import { useDevices } from "./use-devices";

/** Every enrolled device with its live status (brief §9.1). */
export function DeviceListPage() {
  const devices = useDevices();

  return (
    <section aria-labelledby="devices-heading">
      <h1 id="devices-heading" className={page.heading}>
        Devices
      </h1>
      {devices.isPending ? (
        <p className={page.muted}>Loading devices…</p>
      ) : devices.isError ? (
        <p role="alert" className={page.error}>
          {errorMessage(devices.error)}
        </p>
      ) : devices.data.length === 0 ? (
        <p className={styles.empty}>
          No devices enrolled yet. <Link to={PATHS.enrollment}>Create an enrollment token</Link> to
          add one.
        </p>
      ) : (
        <DeviceTable devices={devices.data} now={devices.dataUpdatedAt} />
      )}
    </section>
  );
}
