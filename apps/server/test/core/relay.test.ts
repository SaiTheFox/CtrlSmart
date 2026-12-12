import { describe, expect, it } from "vitest";
import { setControl, startSession } from "../../src/core/sessions/session-state";
import { decideRelay } from "../../src/core/signaling/relay";
import { AGENT_HELLO_PAYLOAD, message } from "../support/messages";

const SESSION_ID = "5f1c3a7e-9b2d-4c8e-b6a4-1d3f5e7a9c0b";
const OTHER_SESSION_ID = "6a2b4c8d-0e1f-4a3b-9c5d-7e9f1a3b5c7d";
const active = startSession(SESSION_ID, { email: "tech@example.com", displayName: "Tech" }, 1);
const offer = message("signal.offer", { sdp: "v=0" }, SESSION_ID);
const answer = message("signal.answer", { sdp: "v=0" }, SESSION_ID);
const ice = message(
  "signal.ice",
  { candidate: null, sdpMid: null, sdpMLineIndex: null },
  SESSION_ID,
);

describe("decideRelay", () => {
  it("relays the agent's offer and ICE to the viewer", () => {
    expect(decideRelay({ from: "agent", message: offer, active })).toEqual({
      kind: "relay",
      to: "viewer",
    });
    expect(decideRelay({ from: "agent", message: ice, active })).toEqual({
      kind: "relay",
      to: "viewer",
    });
  });

  it("relays the viewer's answer and ICE to the agent", () => {
    const input = { from: "viewer", active, viewerSessionId: SESSION_ID } as const;

    expect(decideRelay({ ...input, message: answer })).toEqual({ kind: "relay", to: "agent" });
    expect(decideRelay({ ...input, message: ice })).toEqual({ kind: "relay", to: "agent" });
  });

  it("relays session.control from the viewer to the agent only", () => {
    const control = message("session.control", { enabled: true }, SESSION_ID);

    expect(
      decideRelay({ from: "viewer", message: control, active, viewerSessionId: SESSION_ID }),
    ).toEqual({ kind: "relay", to: "agent" });
    expect(decideRelay({ from: "agent", message: control, active })).toMatchObject({
      kind: "drop",
    });
  });

  it("relays session.command only while control is on", () => {
    const command = message("session.command", { command: "restart" }, SESSION_ID);
    const input = { from: "viewer", message: command, viewerSessionId: SESSION_ID } as const;

    expect(decideRelay({ ...input, active })).toMatchObject({ kind: "drop" });
    expect(decideRelay({ ...input, active: setControl(active, false) })).toMatchObject({
      kind: "drop",
    });
    expect(decideRelay({ ...input, active: setControl(active, true) })).toEqual({
      kind: "relay",
      to: "agent",
    });
    expect(
      decideRelay({ from: "agent", message: command, active: setControl(active, true) }),
    ).toMatchObject({
      kind: "drop",
    });
  });

  it("drops input sent over a WebSocket: input belongs on the data channel", () => {
    const key = message("input.key", { code: "KeyA", pressed: true });

    expect(
      decideRelay({ from: "viewer", message: key, active, viewerSessionId: SESSION_ID }),
    ).toMatchObject({ kind: "drop" });
  });

  it("lets the DeviceHub handle agent.hello itself", () => {
    const hello = message("agent.hello", AGENT_HELLO_PAYLOAD);

    expect(decideRelay({ from: "agent", message: hello, active: undefined })).toEqual({
      kind: "handle",
    });
  });

  it("drops messages sent in the wrong direction", () => {
    expect(
      decideRelay({ from: "viewer", message: offer, active, viewerSessionId: SESSION_ID }),
    ).toMatchObject({
      kind: "drop",
    });
    expect(decideRelay({ from: "agent", message: answer, active })).toMatchObject({ kind: "drop" });
  });

  it("drops messages for a session that is not the active one", () => {
    const stale = message("signal.offer", { sdp: "v=0" }, OTHER_SESSION_ID);

    expect(decideRelay({ from: "agent", message: stale, active })).toMatchObject({ kind: "drop" });
    expect(decideRelay({ from: "agent", message: offer, active: undefined })).toMatchObject({
      kind: "drop",
    });
  });

  it("drops a viewer message whose socket was admitted for another session", () => {
    expect(
      decideRelay({ from: "viewer", message: answer, active, viewerSessionId: OTHER_SESSION_ID }),
    ).toMatchObject({ kind: "drop" });
  });
});
