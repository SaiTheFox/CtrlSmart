import type { ReactNode } from "react";

/** Line icons for the viewer toolbar, drawn on a 24-unit grid in the current text colour. */
const PATHS = {
  back: <path d="M19 12H5m6-6-6 6 6 6" />,
  monitor: (
    <>
      <rect x="3" y="4" width="18" height="12" rx="2" />
      <path d="M8 20h8m-4-4v4" />
    </>
  ),
  pointer: <path d="M5 3l14 7-6.5 2L10 19z" />,
  shield: <path d="M12 3l7 3v5c0 4.6-3 7.9-7 10-4-2.1-7-5.4-7-10V6z" />,
  keyboard: (
    <>
      <rect x="2" y="6" width="20" height="12" rx="2" />
      <path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M7 14h10" />
    </>
  ),
  clipboard: (
    <>
      <rect x="5" y="4" width="14" height="17" rx="2" />
      <path d="M9 4V3h6v1M9 10h6m-6 4h6m-6 4h3" />
    </>
  ),
  power: <path d="M12 3v8m-5.7-4.7a8 8 0 1 0 11.4 0" />,
  chevron: <path d="M6 9l6 6 6-6" />,
  enterFullscreen: <path d="M4 9V4h5m6 0h5v5m0 6v5h-5m-6 0H4v-5" />,
  exitFullscreen: <path d="M9 4v5H4m16 0h-5V4m0 16v-5h5M4 15h5v5" />,
  stats: <path d="M3 12h4l3-8 4 16 3-8h4" />,
  actualSize: (
    <>
      <rect x="4" y="4" width="16" height="16" rx="1" />
      <path d="M9 9h6v6H9z" />
    </>
  ),
} satisfies Record<string, ReactNode>;

export type IconName = keyof typeof PATHS;

/** A decorative icon: the button it sits in carries the accessible name. */
export function Icon({ name, className }: { name: IconName; className?: string | undefined }) {
  return (
    <svg
      className={className}
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="2"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      focusable="false"
    >
      {PATHS[name]}
    </svg>
  );
}
