import type { ConnectionStats } from "./connection-stats";
import styles from "./ViewerPage.module.css";

const CANDIDATE_LABELS: Record<string, string> = {
  host: "Direct (LAN)",
  srflx: "Direct (through NAT)",
  prflx: "Direct (through NAT)",
  relay: "Relayed (TURN)",
};

function formatValue(value: number | null, unit: string): string {
  return value === null ? "–" : `${value.toFixed(0)} ${unit}`;
}

/** The numbers a technician needs to judge the connection (brief §9.1). */
export function StatsOverlay({ stats }: { stats: ConnectionStats | null }) {
  const size =
    stats?.frameWidth == null || stats.frameHeight == null
      ? "–"
      : `${stats.frameWidth}×${stats.frameHeight}`;
  const path =
    stats?.candidateType == null
      ? "–"
      : (CANDIDATE_LABELS[stats.candidateType] ?? stats.candidateType);
  return (
    <dl className={styles.stats} aria-label="Connection statistics">
      <dt>Frame rate</dt>
      <dd>{formatValue(stats?.framesPerSecond ?? null, "fps")}</dd>
      <dt>Bitrate</dt>
      <dd>{formatValue(stats?.bitrateKbps ?? null, "kbit/s")}</dd>
      <dt>Round trip</dt>
      <dd>{formatValue(stats?.roundTripMs ?? null, "ms")}</dd>
      <dt>Resolution</dt>
      <dd>{size}</dd>
      <dt>Path</dt>
      <dd>{path}</dd>
    </dl>
  );
}
