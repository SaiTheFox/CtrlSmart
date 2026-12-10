import { describe, expect, it } from "vitest";
import {
  AGENT_STALE_AFTER_MS,
  HEARTBEAT_INTERVAL_SEC,
  isAgentStale,
  lastHeardAt,
  PRESENCE_CHECK_INTERVAL_MS,
} from "../../src/core/presence/presence";

describe("presence", () => {
  it("allows three missed heartbeats before an agent is stale", () => {
    expect(AGENT_STALE_AFTER_MS).toBe(HEARTBEAT_INTERVAL_SEC * 1000 * 3);
    expect(PRESENCE_CHECK_INTERVAL_MS).toBeGreaterThan(AGENT_STALE_AFTER_MS);
  });

  it("is stale only after more than the stale window", () => {
    expect(isAgentStale(1_000, 1_000 + AGENT_STALE_AFTER_MS)).toBe(false);
    expect(isAgentStale(1_000, 1_001 + AGENT_STALE_AFTER_MS)).toBe(true);
  });

  it("uses the latest heartbeat, or the connect time before the first one", () => {
    expect(lastHeardAt(5_000, null)).toBe(5_000);
    expect(lastHeardAt(5_000, 9_000)).toBe(9_000);
    // A heartbeat timestamp from a previous connection must not count.
    expect(lastHeardAt(5_000, 4_000)).toBe(5_000);
  });
});
