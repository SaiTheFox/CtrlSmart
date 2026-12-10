/** What the stats overlay shows (brief §9.1). Null when the browser has not reported it yet. */
export type ConnectionStats = {
  framesPerSecond: number | null;
  bitrateKbps: number | null;
  roundTripMs: number | null;
  /** `host` (direct on the LAN), `srflx` (through NAT), `prflx` or `relay` (through TURN). */
  candidateType: string | null;
  frameWidth: number | null;
  frameHeight: number | null;
};

/** The byte counter and time of the previous sample, to turn totals into a bitrate. */
export type StatsSample = { bytesReceived: number; timestampMs: number };

type StatsEntry = Readonly<Record<string, unknown>>;

/**
 * Reduces a `getStats()` report to the overlay's figures. Pure, so it can be tested with
 * plain objects: entries are read defensively because browsers differ in what they report.
 */
export function summarizeStats(
  report: ReadonlyMap<string, StatsEntry>,
  previous: StatsSample | null,
): { stats: ConnectionStats; sample: StatsSample | null } {
  const entries = [...report.values()];
  const video = entries.find((entry) => entry.type === "inbound-rtp" && entry.kind === "video");
  const pair = selectedCandidatePair(report, entries);
  const local = pair === undefined ? undefined : report.get(String(pair.localCandidateId));
  const bytes = numberField(video, "bytesReceived");
  const timestamp = numberField(video, "timestamp");
  const sample =
    bytes === null || timestamp === null ? null : { bytesReceived: bytes, timestampMs: timestamp };
  const roundTrip = numberField(pair, "currentRoundTripTime");
  return {
    stats: {
      framesPerSecond: numberField(video, "framesPerSecond"),
      bitrateKbps: bitrateKbps(previous, sample),
      roundTripMs: roundTrip === null ? null : Math.round(roundTrip * 1000),
      candidateType: typeof local?.candidateType === "string" ? local.candidateType : null,
      frameWidth: numberField(video, "frameWidth"),
      frameHeight: numberField(video, "frameHeight"),
    },
    sample,
  };
}

function selectedCandidatePair(
  report: ReadonlyMap<string, StatsEntry>,
  entries: readonly StatsEntry[],
): StatsEntry | undefined {
  const transport = entries.find((entry) => entry.type === "transport");
  const selectedId = transport?.selectedCandidatePairId;
  if (typeof selectedId === "string") {
    return report.get(selectedId);
  }
  // Firefox has no transport entry; it flags the pair instead.
  return entries.find(
    (entry) =>
      entry.type === "candidate-pair" && (entry.selected === true || entry.nominated === true),
  );
}

function bitrateKbps(previous: StatsSample | null, current: StatsSample | null): number | null {
  if (previous === null || current === null || current.timestampMs <= previous.timestampMs) {
    return null;
  }
  const bits = (current.bytesReceived - previous.bytesReceived) * 8;
  return Math.round(bits / (current.timestampMs - previous.timestampMs));
}

function numberField(entry: StatsEntry | undefined, name: string): number | null {
  const value = entry?.[name];
  return typeof value === "number" && Number.isFinite(value) ? value : null;
}
