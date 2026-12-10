import { describe, expect, it } from "vitest";
import { summarizeStats } from "../../../src/features/viewer/connection-stats";

function report(entries: Record<string, unknown>[]): Map<string, Record<string, unknown>> {
  return new Map(entries.map((entry) => [String(entry.id), entry]));
}

const CHROME_REPORT = report([
  {
    id: "in",
    type: "inbound-rtp",
    kind: "video",
    framesPerSecond: 30,
    bytesReceived: 2_000_000,
    timestamp: 2_000,
    frameWidth: 1920,
    frameHeight: 1080,
  },
  { id: "t", type: "transport", selectedCandidatePairId: "pair" },
  { id: "pair", type: "candidate-pair", currentRoundTripTime: 0.012, localCandidateId: "local" },
  { id: "local", type: "local-candidate", candidateType: "host" },
]);

describe("summarizeStats", () => {
  it("reads fps, size, round trip and path from a Chrome-style report", () => {
    const { stats } = summarizeStats(CHROME_REPORT, null);

    expect(stats).toEqual({
      framesPerSecond: 30,
      bitrateKbps: null,
      roundTripMs: 12,
      candidateType: "host",
      frameWidth: 1920,
      frameHeight: 1080,
    });
  });

  it("computes the bitrate from the previous sample", () => {
    const { stats } = summarizeStats(CHROME_REPORT, {
      bytesReceived: 1_000_000,
      timestampMs: 1_000,
    });

    expect(stats.bitrateKbps).toBe(8_000);
  });

  it("finds the pair Firefox flags as selected", () => {
    const firefox = report([
      { id: "pair", type: "candidate-pair", selected: true, localCandidateId: "local" },
      { id: "local", type: "local-candidate", candidateType: "srflx" },
    ]);

    expect(summarizeStats(firefox, null).stats.candidateType).toBe("srflx");
  });

  it("reports nothing it cannot read", () => {
    const { stats, sample } = summarizeStats(new Map(), null);

    expect(Object.values(stats).every((value) => value === null)).toBe(true);
    expect(sample).toBeNull();
  });
});
