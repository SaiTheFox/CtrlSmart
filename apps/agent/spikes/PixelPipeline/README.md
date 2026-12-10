# PixelPipeline spike (M1, throwaway)

Proves DXGI Desktop Duplication → H.264 (Media Foundation) → SIPSorcery WebRTC → browser.
Results and the decision: [ADR-0006](../../../../docs/decisions/0006-video-transport-and-encoder.md).

**Not production code.** It is not in the solution, nothing in `src/` references it, and it is
deleted at the end of M3 (brief §12). The real implementation lives in `CtrlSmart.Agent.Desktop`.

## Run it

Run as the signed-in user (not as a service), with the display on:

```powershell
cd apps/agent/spikes/PixelPipeline
dotnet run -- 30 8000000   # fps cap, bitrate in bit/s
```

Open http://localhost:8099/ in Chrome or Edge. The page shows decoded fps, bitrate, RTT,
candidate types and, when the page is visible, capture-to-display latency (same machine, so
both sides share a clock). The agent's own fps, CPU and per-frame timings appear as `agent`.

Without a live display, set `SPIKE_SYNTHETIC=ui` (a moving window on a static desktop) or
`SPIKE_SYNTHETIC=full` (every pixel changes) to feed generated 1080p frames instead of DXGI.
