import {
  type CreateSessionResponse,
  createSessionResponseSchema,
  MESSAGE_TYPES,
  type Message,
  type SessionCommand,
} from "@ctrlsmart/protocol";
import { useCallback, useEffect, useReducer, useRef, useState } from "react";
import { apiRequest } from "../../shared/api/api-client";
import { errorMessage } from "../../shared/api/api-error";
import { ViewerPeer } from "./peer-connection";
import { INITIAL_SESSION_STATE, type SessionEvent, sessionReducer } from "./session-state";
import { SignalingClient, signalUrl } from "./signaling-client";

type SessionCallbacks = {
  dispatch: (event: SessionEvent) => void;
  setStream: (stream: MediaStream | null) => void;
  setInputChannel: (channel: RTCDataChannel | null) => void;
};

/** A session past the HTTP request: the signaling socket and peer connection. */
type OpenSession = {
  /** Tells the agent the viewer is leaving and tears everything down. */
  leave: () => void;
  getStats: () => Promise<RTCStatsReport>;
  /** Asks the agent, through the server (which records it), to accept or ignore input. */
  setControl: (enabled: boolean) => void;
  /** Asks the agent, through the server (which records it), to run a command (ADR-0012). */
  sendCommand: (command: SessionCommand) => void;
};

/**
 * One remote screen session for `deviceId` (brief §9.2): owns the state machine and wires
 * the API request, the signaling client and the peer connection together. Every session starts
 * view-only; `setControl` switches remote control (ADR-0009), and while it is on `sendCommand`
 * runs Ctrl+Alt+Del, lock, sign out, restart or shut down (ADR-0012). Leaving the page (unmount, tab
 * close) ends the session.
 */
export function useRemoteSession(deviceId: string) {
  const [state, dispatch] = useReducer(sessionReducer, INITIAL_SESSION_STATE);
  const [stream, setStream] = useState<MediaStream | null>(null);
  const [inputChannel, setInputChannel] = useState<RTCDataChannel | null>(null);
  const [control, setControlState] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const open = useRef<OpenSession | null>(null);

  // biome-ignore lint/correctness/useExhaustiveDependencies: `attempt` is the reconnect trigger.
  useEffect(() => {
    const abort = new AbortController();
    dispatch({ type: "start" });
    setControlState(false);
    void startSession(deviceId, { dispatch, setStream, setInputChannel }, abort.signal).then(
      (session) => {
        open.current = session;
      },
    );
    const leave = () => open.current?.leave();
    window.addEventListener("pagehide", leave);
    return () => {
      abort.abort();
      window.removeEventListener("pagehide", leave);
      leave();
      open.current = null;
      setStream(null);
      setInputChannel(null);
    };
  }, [deviceId, attempt]);

  const disconnect = useCallback(() => {
    open.current?.leave();
    dispatch({ type: "ended", reason: "viewer_closed" });
  }, []);
  const reconnect = useCallback(() => setAttempt((count) => count + 1), []);
  const getStats = useCallback(() => open.current?.getStats() ?? Promise.resolve(null), []);
  const setControl = useCallback((enabled: boolean) => {
    open.current?.setControl(enabled);
    setControlState(enabled);
  }, []);

  const sendCommand = useCallback((command: SessionCommand) => {
    open.current?.sendCommand(command);
  }, []);

  return {
    state,
    stream,
    inputChannel,
    control,
    setControl,
    sendCommand,
    disconnect,
    reconnect,
    getStats,
  };
}

async function startSession(
  deviceId: string,
  callbacks: SessionCallbacks,
  abort: AbortSignal,
): Promise<OpenSession | null> {
  let created: CreateSessionResponse;
  try {
    created = await apiRequest(
      `/api/devices/${encodeURIComponent(deviceId)}/sessions`,
      createSessionResponseSchema,
      { method: "POST" },
    );
  } catch (error) {
    if (!abort.aborted) {
      callbacks.dispatch({ type: "failed", reason: "request_failed", detail: errorMessage(error) });
    }
    return null;
  }
  if (abort.aborted) {
    return null;
  }
  callbacks.dispatch({ type: "created", sessionId: created.sessionId });
  return connect(deviceId, created, callbacks);
}

function connect(
  deviceId: string,
  created: CreateSessionResponse,
  callbacks: SessionCallbacks,
): OpenSession {
  let finished = false;
  const teardown = () => {
    if (!finished) {
      finished = true;
      signaling.close();
      peer.close();
      callbacks.setInputChannel(null);
    }
  };
  const endWith = (reason: "viewer_closed" | "error") => {
    if (!finished) {
      signaling.send({ type: MESSAGE_TYPES.sessionEnd, payload: { reason } });
      teardown();
    }
  };
  const peer = new ViewerPeer(created.iceServers, {
    onLocalCandidate: (candidate) =>
      signaling.send({ type: MESSAGE_TYPES.signalIce, payload: candidate }),
    onStream: callbacks.setStream,
    onInputChannel: callbacks.setInputChannel,
    onConnectionStateChange: (connectionState) => {
      if (connectionState === "connected") {
        callbacks.dispatch({ type: "media_connected" });
      } else if (connectionState === "failed") {
        callbacks.dispatch({ type: "failed", reason: "connection_failed" });
        endWith("error");
      }
    },
  });
  const signaling = new SignalingClient(
    signalUrl(deviceId, created.ticket, window.location),
    created.sessionId,
    {
      onMessage: (message) =>
        handleMessage(message, { peer, signaling, callbacks, teardown, endWith }),
      onLost: () => {
        callbacks.dispatch({ type: "failed", reason: "signaling_lost" });
        teardown();
      },
    },
  );
  return {
    leave: () => endWith("viewer_closed"),
    getStats: () => peer.getStats(),
    setControl: (enabled) =>
      signaling.send({ type: MESSAGE_TYPES.sessionControl, payload: { enabled } }),
    sendCommand: (command) =>
      signaling.send({ type: MESSAGE_TYPES.sessionCommand, payload: { command } }),
  };
}

type MessageContext = {
  peer: ViewerPeer;
  signaling: SignalingClient;
  callbacks: SessionCallbacks;
  teardown: () => void;
  endWith: (reason: "error") => void;
};

function handleMessage(message: Message, context: MessageContext): void {
  const { peer, signaling, callbacks } = context;
  switch (message.type) {
    case MESSAGE_TYPES.sessionAccepted:
      callbacks.dispatch({ type: "accepted", display: message.payload.display });
      return;
    case MESSAGE_TYPES.sessionRejected:
      callbacks.dispatch({ type: "failed", reason: message.payload.reason });
      context.teardown();
      return;
    case MESSAGE_TYPES.sessionEnd:
      callbacks.dispatch({ type: "ended", reason: message.payload.reason });
      context.teardown();
      return;
    case MESSAGE_TYPES.signalOffer:
      peer.answer(message.payload.sdp).then(
        (sdp) => signaling.send({ type: MESSAGE_TYPES.signalAnswer, payload: { sdp } }),
        () => {
          callbacks.dispatch({ type: "failed", reason: "connection_failed" });
          context.endWith("error");
        },
      );
      return;
    case MESSAGE_TYPES.signalIce:
      // One unusable candidate (e.g. an address this browser cannot reach) is not fatal:
      // ICE carries on with the others, and a real failure shows as connectionState "failed".
      peer.addRemoteCandidate(message.payload).catch(() => undefined);
      return;
    default:
      return;
  }
}
