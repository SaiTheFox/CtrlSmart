import { useEffect, useState } from "react";
import { type ConnectionStats, type StatsSample, summarizeStats } from "./connection-stats";

/** How often the overlay refreshes. */
export const STATS_REFRESH_MS = 1_000;

/** Polls WebRTC stats while `enabled`; null until the first sample. */
export function useConnectionStats(
  getStats: () => Promise<RTCStatsReport | null>,
  enabled: boolean,
): ConnectionStats | null {
  const [stats, setStats] = useState<ConnectionStats | null>(null);
  useEffect(() => {
    if (!enabled) {
      setStats(null);
      return;
    }
    let previous: StatsSample | null = null;
    const timer = window.setInterval(async () => {
      const report = await getStats();
      if (report !== null) {
        const summary = summarizeStats(report, previous);
        previous = summary.sample;
        setStats(summary.stats);
      }
    }, STATS_REFRESH_MS);
    return () => window.clearInterval(timer);
  }, [getStats, enabled]);
  return stats;
}
