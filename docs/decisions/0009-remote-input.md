# ADR-0009: Remote input

- **Status:** Accepted (amended 2026-12-10: full-screen keyboard capture, click-through indicator). Ctrl+Alt+Del and the secure desktop: ADR-0012.
- **Date:** 2026-12-11

## Context
M4 adds mouse and keyboard control to the M3 viewer (brief §12 M4): a reliable, ordered data channel named `input`, mouse positions as 0–1 fractions mapped onto the display, keys as `KeyboardEvent.code` turned into scan codes for `SendInput`, a view-only/control toggle in the viewer, and an input-enabled flag in the audit log.

Constraints:
- The data channel is peer-to-peer (ADR-0003), so the server never sees input. A modified viewer could send input without ever telling the server.
- The helper runs as SYSTEM in the user's session (ADR-0008). Input it injects reaches every window on the user's desktop, elevated ones included.
- Protocol changes need the TS schema, the C# record, a fixture and `docs/protocol.md` (brief §6.3).

## Decision
**Control is switched on through the server, enforced by the agent, and recorded by the server.**
- The viewer starts every session view-only. Its **Control** button sends `session.control { enabled }` over the signaling WebSocket. The DeviceHub relays it to the agent (viewer → agent only), sets `remote_sessions.input_enabled = 1` the first time it is enabled (migration 0002), and writes a `session.control_changed` audit event each time it changes.
- The service passes it to the helper over the pipe. The helper ignores every input message while control is off, so input without the audited switch has no effect.
- Turning control off, an `input.release` message, the data channel closing and the session ending all release any keys and mouse buttons the helper is holding down. A key is never left stuck on the endpoint.
- While control is on, the endpoint's indicator says "*Name* (*email*) is controlling this screen" instead of "is viewing".

**Input travels as protocol envelopes over the `input` data channel.**
- The agent creates the channel before its offer (it is the offerer, ADR-0003). SCTP defaults give a reliable, ordered channel.
- Each data channel message is one envelope, validated by the same parser as signaling. The channel belongs to one session, so `input.*` messages carry no `sessionId`. The server's relay rules refuse `input.*` on the WebSocket.

| Type | Payload | Meaning |
|---|---|---|
| `input.move` | `x`, `y`: numbers 0–1 | Pointer position as a fraction of the shared screen (0,0 = top left). |
| `input.button` | `button`: `left` \| `middle` \| `right` \| `back` \| `forward`; `pressed`: boolean | Press or release at the current position. The viewer sends the position first. |
| `input.wheel` | `dx`, `dy`: integers, −1200 to 1200 | Scroll in Windows wheel units (120 = one notch). Positive `dy` scrolls down and positive `dx` scrolls right, as in the browser's `WheelEvent`. |
| `input.key` | `code`: `KeyboardEvent.code`, 1–32 letters/digits; `pressed`: boolean | Press or release one physical key. |
| `input.release` | (empty) | Release everything held, e.g. when the viewer window loses focus. |

**Mapping on the endpoint (Agent.Windows, `SendInput` via CsWin32):**
- The mouse uses `MOUSEEVENTF_ABSOLUTE` coordinates (0–65535) on the primary monitor, the same monitor that is captured (brief §8.9), so the fractions need no knowledge of resolution, scaling or DPI.
- Keys use `KEYEVENTF_SCANCODE`, plus `KEYEVENTF_EXTENDEDKEY` where the key needs it, from a fixed `code` → scan code table. Scan codes name physical keys, so the endpoint's keyboard layout decides which character is typed, as with RDP. Codes that are not in the table are ignored and logged.
- The viewer sends at most one `input.move` per animation frame, and always sends the latest position before a button event.

## Alternatives considered
- **A viewer-only toggle (the agent accepts input whenever it arrives):** simpler, but the audit flag would rely on the viewer telling the truth, and a modified viewer could control a machine while the record says view-only.
- **Input through the server (WebSocket) instead of a data channel:** puts every mouse move through the Durable Object. That costs requests on the free tier (brief §7.6) and adds latency, and the brief specifies a data channel.
- **Compact binary input messages:** fewer bytes, but a second format to validate and keep in sync. Input is a few hundred bytes per animation frame at most, so the envelope's overhead is negligible.
- **Typing characters (`KeyboardEvent.key` → `KEYEVENTF_UNICODE`) instead of physical keys:** handles different layouts on each end, but cannot express shortcuts, held modifiers or keys without characters (arrows, F-keys). The brief specifies `code` → scan codes. Text paste can come later as a separate feature.
- **Enabling control by default:** fewer clicks, but a first click on the video would act on the endpoint by accident. View-only by default matches the brief's toggle.

## Consequences
- Migration 0002 adds `remote_sessions.input_enabled`. The audit log records each change of control with the technician as actor.
- Keys the viewer's own browser or operating system keeps for itself never reach the page in a normal window: the Windows key, Alt+Tab, Ctrl+Alt+Del, and some browser shortcuts (Ctrl+W, Ctrl+T, Ctrl+N). Full screen with the Keyboard Lock API covers all of them except Ctrl+Alt+Del (see the amendment). Sending Ctrl+Alt+Del (`SendSAS`) is a follow-up.
- Input cannot reach the secure desktop (UAC prompts, the lock and sign-in screens) until M5 switches to the input desktop. `SendInput` fails there, and the helper logs it, rate-limited.
- In dev mode the helper runs as the developer, so Windows (UIPI) blocks its input to elevated windows. The installed SYSTEM helper is not blocked.
- Input arriving in the moment between the viewer's toggle and the agent receiving `session.control` is dropped. Nothing else is lost.

## Amendment (2026-12-10)
**Shortcuts in full screen.** While the technician controls the device with the viewer in full screen, the viewer holds the browser's Keyboard Lock (`navigator.keyboard.lock()`, all keys). The browser then hands the page the keys it and Windows normally keep: the Windows key, Alt+Tab, Alt+F4, Ctrl+W, Ctrl+T, Ctrl+N and Esc. They travel as ordinary `input.key` messages, so nothing changes in the protocol or on the agent, whose scan code table already has them.
- Only Chromium-based browsers (Chrome, Edge) implement Keyboard Lock, and only grant it in full screen that the page asked for. In other browsers, or in a window, those keys stay with the browser as before.
- The lock is held only while both are true, so a technician who is just watching can still leave with Esc. Holding Esc leaves full screen even while locked, which ends the lock. Leaving full screen also sends `input.release`, because the key-up of a key held at that moment (usually Esc) never arrives.
- Entering full screen while in control moves keyboard focus to the screen, because the toolbar button that had it is hidden.
- Ctrl+Alt+Del never reaches a page: Windows reserves it.

**The indicator lets clicks through.** The indicator is excluded from capture, so the technician cannot see it, yet as an ordinary window it caught their injected clicks: an invisible strip at the top of the screen where clicks did nothing. It is now a layered, transparent window (`WS_EX_LAYERED | WS_EX_TRANSPARENT`, 90% opaque), which hit testing skips. Clicks from either side reach the window beneath. It is still top-most and shown for the whole session, and it has nothing to click.
