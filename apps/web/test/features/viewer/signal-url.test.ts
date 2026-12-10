import { describe, expect, it } from "vitest";
import { signalUrl } from "../../../src/features/viewer/signaling-client";

describe("signalUrl", () => {
  it("uses wss on an https dashboard", () => {
    expect(signalUrl("abc", "t.1", new URL("https://app.ctrlsmart.com/devices/abc/view"))).toBe(
      "wss://app.ctrlsmart.com/api/devices/abc/signal?ticket=t.1",
    );
  });

  it("uses ws locally and encodes the ticket", () => {
    expect(signalUrl("abc", "a+b/c=", new URL("http://localhost:5173/x"))).toBe(
      "ws://localhost:5173/api/devices/abc/signal?ticket=a%2Bb%2Fc%3D",
    );
  });
});
