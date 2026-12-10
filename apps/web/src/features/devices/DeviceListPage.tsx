import styles from "./DeviceListPage.module.css";

/**
 * The device list. A placeholder in M0; the table, status and polling arrive
 * with enrollment and presence in M2.
 */
export function DeviceListPage() {
  return (
    <section aria-labelledby="devices-heading">
      <h1 id="devices-heading" className={styles.heading}>
        Devices
      </h1>
      <p className={styles.empty}>No devices enrolled yet.</p>
    </section>
  );
}
