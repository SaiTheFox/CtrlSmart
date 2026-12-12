import { type KeyboardEvent, useEffect, useId, useRef, useState } from "react";
import { Icon, type IconName } from "./icons";
import styles from "./ViewerToolbar.module.css";

export type ToolbarMenuItem = {
  key: string;
  label: string;
  disabled?: boolean;
  danger?: boolean;
  /** Draws a line above this item. */
  separated?: boolean;
  onSelect: () => void;
};

type ToolbarMenuProps = {
  label: string;
  icon: IconName;
  title: string;
  items: readonly ToolbarMenuItem[];
  disabled?: boolean;
  /** Opens towards the left, for a menu near the right edge. */
  alignEnd?: boolean;
};

/**
 * A toolbar button with a drop-down menu. It is rendered inside the viewer, so it also shows in
 * full screen. Arrow keys move between items; Esc or a click elsewhere closes it.
 */
export function ToolbarMenu({ label, icon, title, items, disabled, alignEnd }: ToolbarMenuProps) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const button = useRef<HTMLButtonElement>(null);
  const menuId = useId();

  useEffect(() => {
    if (!open) {
      return;
    }
    root.current?.querySelector<HTMLButtonElement>("[role=menuitem]:not(:disabled)")?.focus();
    const closeOutside = (event: PointerEvent) => {
      if (!root.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    document.addEventListener("pointerdown", closeOutside);
    return () => document.removeEventListener("pointerdown", closeOutside);
  }, [open]);

  function onMenuKey(event: KeyboardEvent<HTMLDivElement>) {
    if (event.key === "Escape") {
      event.preventDefault();
      setOpen(false);
      button.current?.focus();
    } else if (event.key === "ArrowDown" || event.key === "ArrowUp") {
      event.preventDefault();
      moveFocus(root.current, event.key === "ArrowDown" ? 1 : -1);
    }
  }

  return (
    <div ref={root} className={styles.menu}>
      <button
        ref={button}
        type="button"
        className={styles.tool}
        title={title}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        disabled={disabled}
        onClick={() => setOpen((value) => !value)}
      >
        <Icon name={icon} className={styles.icon} />
        <span className={styles.label}>{label}</span>
        <Icon name="chevron" className={styles.chevron} />
      </button>
      {open && (
        <div
          id={menuId}
          role="menu"
          aria-label={label}
          onKeyDown={onMenuKey}
          className={alignEnd ? `${styles.menuList} ${styles.menuListEnd}` : styles.menuList}
        >
          {items.map((item) => (
            <button
              key={item.key}
              type="button"
              role="menuitem"
              className={menuItemClass(item)}
              disabled={item.disabled}
              onClick={() => {
                setOpen(false);
                item.onSelect();
              }}
            >
              {item.label}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}

function menuItemClass(item: ToolbarMenuItem): string {
  return [
    styles.menuItem,
    item.danger ? styles.menuItemDanger : "",
    item.separated ? styles.menuItemSeparated : "",
  ]
    .filter(Boolean)
    .join(" ");
}

/** Moves focus to the next or previous enabled item, wrapping around. */
function moveFocus(root: HTMLElement | null, step: 1 | -1) {
  const items = [
    ...(root?.querySelectorAll<HTMLButtonElement>("[role=menuitem]:not(:disabled)") ?? []),
  ];
  if (items.length === 0) {
    return;
  }
  const current = items.indexOf(document.activeElement as HTMLButtonElement);
  items[(current + step + items.length) % items.length]?.focus();
}
