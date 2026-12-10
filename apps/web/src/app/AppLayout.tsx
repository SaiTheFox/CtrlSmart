import { NavLink, Outlet } from "react-router";
import styles from "./AppLayout.module.css";
import { PATHS } from "./paths";

/** Page chrome shared by every dashboard page: product name, main navigation, content. */
export function AppLayout() {
  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <span className={styles.brand}>CtrlSmart</span>
        <nav aria-label="Main">
          <NavLink
            to={PATHS.devices}
            className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}
          >
            Devices
          </NavLink>
        </nav>
      </header>
      <main className={styles.main}>
        <Outlet />
      </main>
    </div>
  );
}
