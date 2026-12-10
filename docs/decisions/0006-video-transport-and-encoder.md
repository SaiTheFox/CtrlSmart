# ADR-0006: Video transport and encoder

- **Status:** Accepted (pending one check on a 4-core endpoint, see Consequences)
- **Date:** 2026-12-10

## Context
M1 (brief §12) has to prove that frames captured on the endpoint reach a browser over WebRTC from C# at the target quality (§8.6: ≥ 15 fps at 1080p while content changes, ≤ 200 ms glass-to-glass, agent CPU ≤ 15% on a 4-core machine), and pick between:
- **Option A:** a WebRTC **H.264 video track** decoded by the browser into a `<video>` element.
- **Option B:** JPEG/WebP dirty-rect tiles over a data channel, drawn on a `<canvas>`.

The spike (DXGI Desktop Duplication → BGRA→NV12 on the CPU → Media Foundation H.264 encoder → SIPSorcery `RTCPeerConnection` → a static page with a small WebSocket signaling server) lived in `apps/agent/spikes/PixelPipeline/`. It was deleted after M3, as brief §12 asks, and is in the history at commit 045d3c3. Option A was tried first and met the targets, so Option B was not built.

### Measurements (2026-12-10)
Machine: Intel i7-13700KF (16 cores / 24 threads), NVIDIA RTX 4080, Windows 11, viewer in Chromium on the same machine (host/host candidates, RTT ≈ 1 ms). Encoder: Microsoft H.264 software MFT, Baseline profile, low-latency mode, 1920×1080, frame-rate cap 30 fps, 8 Mbit/s target.

| Load | Encoded fps | Decoded fps (browser) | Bitrate | Agent CPU | CPU BGRA→NV12 | Encode | Browser jitter buffer | Browser decode |
|---|---|---|---|---|---|---|---|---|
| Desktop-like (static background, moving 800×500 window with text) | 30.0 | 30.0 | ~5.0 Mbit/s | 0.55 cores (2.3% of 24 threads) | 5.6 ms | 3.3 ms | 13–18 ms | 0.7 ms |
| Worst case (every pixel changes every frame) | 30.0 | 30.0 | ~8.0 Mbit/s (at cap) | 1.0 core (4.3%) | 6.0 ms | 4.6 ms | 13 ms | 0.7 ms |

No frames dropped and no keyframe requests (PLI/FIR) from the browser during the runs. The CPU figures include generating the synthetic test frames and the CPU colour conversion, both of which the real helper does not do on the CPU (see Decision).

**What could not be measured on the night of the spike, and why:** the display had gone to sleep (5-minute power setting), and a sleeping display produces no Desktop Duplication frames, so the frames came from a synthetic 1080p source instead of DXGI. For the same reason the browser never presented frames, so `requestVideoFrameCallback` glass-to-glass latency could not be read. The stage timings above add up to about **40–50 ms** (capture ≤ 1 frame + convert/encode ~9–11 ms + network ~1 ms + jitter buffer ~15 ms + decode ~1 ms + display ~1 frame), well inside the 200 ms target, but that is an estimate, not a measurement.

### Measurements with the M3 helper (2026-12-10)
Same machine. Real Desktop Duplication capture of the 3840×2160 primary display, converted to NV12 and scaled to 1920×1080 on the GPU, the same encoder, viewer in a Chromium pane on the same machine (host candidates). Load: a static desktop with an 800×500 window whose colour and text change every 16 ms. Each figure covers 10 s (helper log) or a 30 s window (CPU).

| Sent fps | Decoded fps | Bitrate | Round trip | Helper CPU (capture, GPU conversion, encode, RTP) | Request → WebRTC connected |
|---|---|---|---|---|---|
| 30.0 | 30 | ~3.4 Mbit/s | 0–2 ms | 0.28 cores (1.2% of 24 threads) | under 1 s |

A still screen costs nothing: 0 fps and 0 kbit/s until something changes. Glass-to-glass latency was not measured (the viewer pane was not on screen), and neither was a 4-core machine.

## Decision
**Option A: an H.264 video track.**

- **Encoder:** the Media Foundation H.264 encoder MFT that ships with Windows, Baseline profile (browsers decode it in WebRTC as `profile-level-id=42e01f`, `packetization-mode=1`), low-latency mode, no B-frames. Keyframes are forced on the viewer's PLI/FIR through `ICodecAPI`.
- **Colour conversion and scaling run on the GPU** with the D3D11 video processor (BGRA → NV12, and downscaling to fit 1920×1080 on larger displays). The CPU conversion measured above (~6 ms and most of the CPU per frame at 1080p) would be 4× that on a 4K display. A CPU converter is kept only as a fallback for adapters without a video processor.
- **Transport:** SIPSorcery `RTCPeerConnection` with one send-only H.264 track. The agent is the offerer (ADR-0003); ICE uses `stun.cloudflare.com` (M3).
- **Frame pacing:** frames are only produced when Desktop Duplication reports a new image, capped at 30 fps, so a static screen costs nothing.
- **Display stays on, and is woken, during a session:** a sleeping display produces no Desktop Duplication frames. The helper asks Windows to keep the display on (`SetThreadExecutionState`) while a session runs. That does not turn on a display that is already asleep, so if no image arrives within 1 s of starting, the helper sends one zero-distance mouse move (`SendInput`), which wakes it without moving the pointer (added in M3, when the first real session met a sleeping display).

### New dependencies (brief §11.9)
| Package | Why | Licence | Notes |
|---|---|---|---|
| `SIPSorcery` 10.0.21 | WebRTC stack in C# (ICE, DTLS-SRTP, RTP/RTCP, H.264 packetisation). Already chosen in brief §4. Pulls in BouncyCastle (MIT), Concentus (BSD), DnsClient (Apache-2.0), CommunityToolkit.HighPerformance (MIT), SIPSorcery.WebSocketSharp (MIT). | **BSD-3-Clause plus an additional use restriction** (see below) | Actively maintained (monthly releases in 2026). |
| `Vortice.Direct3D11`, `Vortice.DXGI` 3.8.3 | Desktop Duplication capture and the D3D11 video processor. Already chosen in brief §4. | MIT | Pulls in SharpGen.Runtime (MIT). |
| `Vortice.MediaFoundation` 3.8.3 | Managed bindings for the Media Foundation H.264 encoder (`IMFTransform`, samples, media types). Same family and version as the DirectX bindings. | MIT | `ICodecAPI` (forcing keyframes) is not bound by Vortice and comes from CsWin32 instead. |

No GPL code ships. FFmpeg (and SIPSorcery's FFmpeg package, which is LGPL) is not used: the OS encoder needs no native binaries.

**SIPSorcery licence restriction.** Since v10.0.13, SIPSorcery's licence adds a section prohibiting use, modification or distribution of the software inside Israel and the Occupied Territories, and use that furthers the policies it names. It is otherwise BSD-3-Clause. This is not an OSI-approved licence. It does not affect the technical decision, but it is a business/legal decision for the project owner, and it interacts with the open licence question in brief §16. **Flagged for the owner's decision; nothing else in this ADR depends on it.** If it is unacceptable, the replacement is a different WebRTC stack behind the same `IMediaTransport` seam (§8.6), not a change to the media path.

## Alternatives considered
- **Option B (image tiles over a data channel):** not needed, since Option A met the targets. It would also lose the browser's jitter buffer, congestion control and hardware decode, and depend on SIPSorcery's SCTP throughput.
- **FFmpeg / SIPSorcery.FFmpeg:** native binaries to ship and LGPL obligations, for no gain over the OS encoder at this stage.
- **OpenH264:** acceptable licence-wise only when Cisco's binary is downloaded at runtime; another native dependency and download path.
- **Hardware MFTs (NVENC/QuickSync/AMF through Media Foundation):** lower CPU, but they are asynchronous MFTs with vendor-specific behaviour. Not needed to meet the targets; revisit if CPU on low-end endpoints is a problem.
- **VP8 (SIPSorcery's libvpx wrapper):** a native dependency and far higher CPU than H.264 for the same quality.

## Consequences
- **One check remains on real hardware**: open the M3 viewer of a 4-core endpoint, with the stats overlay on and the screen in motion, and record fps, CPU and glass-to-glass latency (for example, film a stopwatch on the endpoint next to the viewer). If DXGI capture or latency misses the targets, this ADR is revisited before more is built on it.
- The mouse pointer is not part of Desktop Duplication frames; the first version shows the screen without the remote pointer (documented in the agent README).
- The helper depends on Media Foundation, which Windows "N" editions lack unless the Media Feature Pack is installed. The helper reports `helper_failed` there.
- The viewer is a `<video>` element; the dashboard's stats overlay reads `getStats()` for fps, bitrate, RTT and candidate type.
