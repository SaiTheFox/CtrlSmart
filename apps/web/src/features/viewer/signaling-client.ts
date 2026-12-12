import {
  type IcePayload,
  type MESSAGE_TYPES,
  type Message,
  PROTOCOL_VERSION,
  parseMessage,
  type SdpPayload,
  type SessionCommandPayload,
  type SessionControlPayload,
  type SessionEndReason,
} from "@ctrlsmart/protocol";

/** The messages a viewer may send (docs/protocol.md relay rules). */
export type ViewerMessage =
  | { type: typeof MESSAGE_TYPES.signalAnswer; payload: SdpPayload }
  | { type: typeof MESSAGE_TYPES.signalIce; payload: IcePayload }
  | { type: typeof MESSAGE_TYPES.sessionEnd; payload: { reason: SessionEndReason } }
  | { type: typeof MESSAGE_TYPES.sessionControl; payload: SessionControlPayload }
  | { type: typeof MESSAGE_TYPES.sessionCommand; payload: SessionCommandPayload };

export type SignalingHandlers = {
  /** A valid message for this session. Anything else is dropped here. */
  onMessage: (message: Message) => void;
  /** The socket closed without `close()` being called. */
  onLost: () => void;
};

/** `wss://<host>/api/devices/:id/signal?ticket=…` on the dashboard's own origin. */
export function signalUrl(deviceId: string, ticket: string, origin: Location | URL): string {
  const url = new URL(`/api/devices/${encodeURIComponent(deviceId)}/signal`, origin.href);
  url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
  url.searchParams.set("ticket", ticket);
  return url.toString();
}

/**
 * The viewer's signaling WebSocket (brief §9.2): protocol envelopes in and out, nothing
 * about WebRTC. Messages for other sessions or that fail validation never reach the handler.
 */
export class SignalingClient {
  private readonly socket: WebSocket;
  private readonly sessionId: string;
  private readonly pending: string[] = [];
  private closedByUs = false;

  constructor(url: string, sessionId: string, handlers: SignalingHandlers) {
    this.sessionId = sessionId;
    this.socket = new WebSocket(url);
    this.socket.addEventListener("open", () => {
      for (const frame of this.pending.splice(0)) {
        this.socket.send(frame);
      }
    });
    this.socket.addEventListener("message", (event) => {
      const message = this.parse(event.data);
      if (message !== undefined) {
        handlers.onMessage(message);
      }
    });
    this.socket.addEventListener("close", () => {
      if (!this.closedByUs) {
        handlers.onLost();
      }
    });
  }

  /** Sends one message, queuing it until the socket is open. */
  send(message: ViewerMessage): void {
    const frame = JSON.stringify({
      v: PROTOCOL_VERSION,
      type: message.type,
      id: crypto.randomUUID(),
      sessionId: this.sessionId,
      payload: message.payload,
    });
    if (this.socket.readyState === WebSocket.OPEN) {
      this.socket.send(frame);
    } else if (this.socket.readyState === WebSocket.CONNECTING) {
      this.pending.push(frame);
    }
  }

  /** Closes the socket; `onLost` is not called for this. */
  close(): void {
    this.closedByUs = true;
    this.socket.close();
  }

  private parse(data: unknown): Message | undefined {
    if (typeof data !== "string") {
      return undefined;
    }
    let json: unknown;
    try {
      json = JSON.parse(data);
    } catch {
      return undefined;
    }
    const result = parseMessage(json);
    if (result.kind !== "ok") {
      return undefined;
    }
    const { message } = result;
    return "sessionId" in message && message.sessionId !== this.sessionId ? undefined : message;
  }
}
