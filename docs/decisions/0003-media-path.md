# ADR-0003: Media path

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
Remote screen viewing needs low latency (≤ 200 ms glass-to-glass on a LAN, brief §8.6) and must not route video through the server, both for cost (Workers and Durable Objects bill per request and CPU) and for privacy.

## Decision
- Media flows over **WebRTC, peer-to-peer**, encrypted with DTLS-SRTP (mandatory in WebRTC).
- The server only relays signaling (`signal.offer`, `signal.answer`, `signal.ice`) through the device's DeviceHub.
- The **agent is the offerer**, because it owns the media. The browser answers.
- NAT traversal uses **STUN** (`stun.cloudflare.com`) from M3. **TURN** relay (Cloudflare Realtime, short-lived credentials issued per session) arrives in M5.
- The video transport and encoder (H.264 video track vs. image tiles over a data channel) are decided by the M1 spike and recorded in ADR-0006.

## Alternatives considered
- Relaying frames through a Worker/Durable Object WebSocket: breaks the free tier immediately and adds latency.
- A self-hosted SFU/media server: unnecessary for one viewer per device, and it is a server to run.

## Consequences
- Until TURN lands in M5, sessions fail behind symmetric NAT or strict firewalls. This is a documented limitation.
- The C# agent needs a WebRTC stack (SIPSorcery), which is the riskiest piece; hence the M1 spike before anything is built on it.
- "No frame data through Cloudflare" is verified in M3 by watching DeviceHub request counts stay flat during a session.
