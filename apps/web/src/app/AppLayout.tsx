import { NavLink, Outlet } from "react-router";
import styles from "./AppLayout.module.css";
import { PATHS } from "./paths";

const NAV_ITEMS = [
  { to: PATHS.devices, label: "Devices" },
  { to: PATHS.enrollment, label: "Enrollment" },
] as const;

/** Page chrome shared by every dashboard page: product name, main navigation, content. */
export function AppLayout() {
  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <span className={styles.brand}>CtrlSmart</span>
        <nav aria-label="Main" className={styles.nav}>
          {NAV_ITEMS.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}
            >
              {item.label}
            </NavLink>
          ))}
        </nav>
      </header>
      <main className={styles.main}>
        <Outlet />
      </main>
    </div>
  );
}
