import { type IcePayload, type IceServer, INPUT_CHANNEL_LABEL } from "@ctrlsmart/protocol";

export type PeerHandlers = {
  /** A local ICE candidate to send to the agent; `candidate: null` marks the end. */
  onLocalCandidate: (candidate: IcePayload) => void;
  /** The agent's screen arrived. */
  onStream: (stream: MediaStream) => void;
  onConnectionStateChange: (state: RTCPeerConnectionState) => void;
  /** The agent's `input` data channel opened (null when it closes). */
  onInputChannel: (channel: RTCDataChannel | null) => void;
};

/**
 * The viewer's `RTCPeerConnection` (brief §9.2), nothing about signaling. The agent offers
 * (ADR-0003); this side answers, receives one video track and the agent's `input` data channel
 * (ADR-0009). Candidates that arrive before the offer has been applied wait until it has.
 */
export class ViewerPeer {
  private readonly connection: RTCPeerConnection;
  private readonly waitingCandidates: RTCIceCandidateInit[] = [];
  private hasRemoteDescription = false;

  constructor(iceServers: readonly IceServer[], handlers: PeerHandlers) {
    this.connection = new RTCPeerConnection({ iceServers: iceServers.map(toRtcIceServer) });
    this.connection.addEventListener("icecandidate", (event) => {
      handlers.onLocalCandidate(
        event.candidate === null
          ? { candidate: null, sdpMid: null, sdpMLineIndex: null }
          : {
              candidate: event.candidate.candidate,
              sdpMid: event.candidate.sdpMid,
              sdpMLineIndex: event.candidate.sdpMLineIndex,
            },
      );
    });
    this.connection.addEventListener("track", (event) => {
      handlers.onStream(event.streams[0] ?? new MediaStream([event.track]));
    });
    this.connection.addEventListener("connectionstatechange", () => {
      handlers.onConnectionStateChange(this.connection.connectionState);
    });
    this.connection.addEventListener("datachannel", ({ channel }) => {
      if (channel.label !== INPUT_CHANNEL_LABEL) {
        return;
      }
      channel.addEventListener("open", () => handlers.onInputChannel(channel));
      channel.addEventListener("close", () => handlers.onInputChannel(null));
      if (channel.readyState === "open") {
        handlers.onInputChannel(channel);
      }
    });
  }

  /** Applies the agent's offer and returns the answer to send back. */
  async answer(offerSdp: string): Promise<string> {
    await this.connection.setRemoteDescription({ type: "offer", sdp: offerSdp });
    this.hasRemoteDescription = true;
    for (const candidate of this.waitingCandidates.splice(0)) {
      await this.connection.addIceCandidate(candidate);
    }
    const answer = await this.connection.createAnswer();
    await this.connection.setLocalDescription(answer);
    return answer.sdp ?? "";
  }

  /** Adds a candidate from the agent. The end-of-candidates marker needs no action. */
  async addRemoteCandidate(payload: IcePayload): Promise<void> {
    if (payload.candidate === null) {
      return;
    }
    const candidate: RTCIceCandidateInit = {
      candidate: payload.candidate,
      sdpMid: payload.sdpMid,
      sdpMLineIndex: payload.sdpMLineIndex,
    };
    if (this.hasRemoteDescription) {
      await this.connection.addIceCandidate(candidate);
    } else {
      this.waitingCandidates.push(candidate);
    }
  }

  /** Raw WebRTC statistics for the stats overlay. */
  getStats(): Promise<RTCStatsReport> {
    return this.connection.getStats();
  }

  close(): void {
    this.connection.close();
  }
}

function toRtcIceServer(server: IceServer): RTCIceServer {
  return {
    urls: [...server.urls],
    ...(server.username === undefined ? {} : { username: server.username }),
    ...(server.credential === undefined ? {} : { credential: server.credential }),
  };
}
