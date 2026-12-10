/** Largest unit first; anything under a minute reads as "just now". */
const UNITS: ReadonlyArray<[Intl.RelativeTimeFormatUnit, number]> = [
  ["day", 86_400_000],
  ["hour", 3_600_000],
  ["minute", 60_000],
];

const formatter = new Intl.RelativeTimeFormat("en", { numeric: "auto" });

/** "just now", "5 minutes ago", "yesterday", … for a past Unix-ms timestamp. */
export function formatRelativeTime(timestampMs: number, nowMs: number): string {
  const elapsed = Math.max(0, nowMs - timestampMs);
  for (const [unit, unitMs] of UNITS) {
    if (elapsed >= unitMs) {
      return formatter.format(-Math.floor(elapsed / unitMs), unit);
    }
  }
  return "just now";
}
