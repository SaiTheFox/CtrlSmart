# ADR-0012: Viewer toolbar, session commands, paste as keystrokes, secure desktop

- **Status:** Accepted
- **Date:** 2026-12-11

## Context
Technicians expect the viewer's toolbar to offer what other RMMs do: Ctrl+Alt+Del, common key combinations, typing the clipboard, and power actions (disconnect, lock, sign out, restart, shut down). They also expect it to stay on screen in full screen.

Constraints and facts:
- Ctrl+Alt+Del is the secure attention sequence. `SendInput` cannot produce it. Only `SendSAS` can, from a service or a signed `uiAccess` app. The "Disable or enable software Secure Attention Sequence" policy (`HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System\SoftwareSASGeneration`) must allow services: 1 = services, 3 = services and Ease of Access apps. Unset means only Ease of Access apps.
- The Ctrl+Alt+Del screen, UAC prompts and the lock screen are on the secure desktop (`Winlogon`). Desktop Duplication and `SendInput` act only on the calling thread's desktop. Only SYSTEM can open `Winlogon`. Until now the helper stopped capturing and input was refused there (ADR-0009), and a session could not start while the machine was locked.
- `LockWorkStation` must run on the interactive desktop of the session it locks. Signing out (`WTSLogoffSession`) and restarting or shutting down (`InitiateShutdown`, needs `SeShutdownPrivilege`) work from LocalSystem.
- Sign out, restart and shut down lose the user's unsaved work. Every action on the machine must be authorised and audited (brief §10).
- Clipboard sync is out of scope (brief §12). Typing the technician's text is not sync: nothing is read from the endpoint, and nothing happens unless the technician asks.

## Decision

**Toolbar (dashboard).**
- Layout: the device on the left (back link, hostname, state, the last action's notice). In the middle: Take control, Ctrl+Alt+Del, a Shortcuts menu, Paste as keystrokes, and a Power menu. On the right: Actual size, Stats, and a Full screen / Windowed toggle.
- The whole viewer, toolbar included, is the full-screen element, so the toolbar stays there. Menus and dialogs render inside it; dialogs use `<dialog>`, which opens in the top layer.
- Everything that acts on the device is disabled until control is on, except Disconnect.
- Sign out, Restart and Shut down ask first; Cancel has focus.
- After each action, keyboard focus returns to the remote screen.

**Shortcuts** are `input.key` sequences on the data channel: press in order, release in reverse. The list is Ctrl+Esc, Ctrl+Shift+Esc, Alt+Delete, Alt+Tab, Alt+Shift+Tab, Print Screen, Alt+Print Screen, Ctrl+Alt+F12, F12 and Ctrl+F12. No protocol change.

**`session.command` (new message, WebSocket).**
- Payload `{ command: "ctrl_alt_del" | "lock" | "sign_out" | "restart" | "shut_down" }`.
- The DeviceHub stores whether control is on in the active session (set when `session.control` is relayed). The pure relay rules drop `session.command` unless control is on. Each relayed command is audited as `session.command_sent` with `{ command }`.
- The agent service tracks control too and ignores commands while it is off. It does not rely on the server alone.
- The service runs `ctrl_alt_del` (`SendSAS(FALSE)`), `sign_out` (`WTSLogoffSession` on the console session), and `restart` / `shut_down`.
  - Restart and shut down use `InitiateShutdown`: grace 0, apps forced closed, the reason "other (planned)", and a message naming CtrlSmart, after enabling `SeShutdownPrivilege`.
  - `lock` goes to the helper, which calls `LockWorkStation` in the user's session.
- Failures are logged on the agent. The viewer gets no reply; the notice says what was sent.
- **Development mode** (`--dev-data-dir`) logs `ctrl_alt_del`, `sign_out`, `restart` and `shut_down` instead of running them, because that agent runs as the developer on their own PC.

**`input.text` (new message, data channel).**
- Payload `{ text }`, 1–4000 UTF-16 code units. The viewer splits longer text without breaking a surrogate pair or a CR LF. Paste is capped at 16,000 characters.
- The helper types characters with `KEYEVENTF_UNICODE`, so keyboard layouts do not matter. Line breaks press Enter; tabs press Tab.
- Typing runs in the background, 32 characters per `SendInput` with 15 ms pauses (about 2,000 characters a second). At most 16,000 characters may wait.
- Turning control off, or Windows refusing input, stops typing and drops the rest.
- The dashboard reads the clipboard with `navigator.clipboard.readText()` when the technician clicks. If the browser refuses, it shows a box to paste into.

**Following the input desktop (M5).**
- A per-thread helper opens the input desktop and moves the thread there when it differs (`OpenInputDesktop` + `SetThreadDesktop`).
- The capture thread does this before each `DuplicateOutput`: a desktop switch is what invalidates the previous duplication, so capture follows the Ctrl+Alt+Del screen, UAC and the lock screen.
- The display is first opened on a short-lived thread on the input desktop, so a session can start while the machine is locked.
- Input is injected from one dedicated thread that moves to the input desktop before each call. Callers wait for it and get its exception, as before.
- Only the SYSTEM helper can enter `Winlogon`. In development the helper stays on the user's desktop, as before.

**Installer.**
- The MSI reads `SoftwareSASGeneration`. When it is unset, or already 3 (an earlier CtrlSmart install), it writes 3: the Windows default (Ease of Access apps) plus services.
- Any other value set by an administrator or Group Policy is left alone; Ctrl+Alt+Del then does nothing.
- Uninstalling removes the value whenever the install wrote it. That includes a 3 an administrator had already set; Windows then falls back to its default (Ease of Access apps only).

## Alternatives considered
- **Send Ctrl+Alt+Del as three `input.key` presses** — Windows ignores injected SAS keystrokes by design.
- **Run power actions from the helper** — the helper runs in the user's session and would need SYSTEM's privileges there anyway. The service already has them and outlives the session it ends.
- **Ask the endpoint user before a power action** — unattended machines are the common case for an RMM. The audit log, the visible "is controlling" notice and the technician's own confirmation are the safeguards. A per-device "attended" policy can come later.
- **`window.confirm` for confirmations** — it leaves full screen in some browsers. `<dialog>` stays inside the full-screen viewer.
- **Typing pasted text as `input.key` events** — that needs a layout mapping on the viewer and breaks for characters the technician's layout lacks.
- **Policy value 1 (services only)** — this would remove the Ease of Access default that Windows has when the policy is unset.
- **A uiAccess helper for SendSAS** — needs signing and a protected install path for the helper, and the service can already do it.

## Consequences
- Ctrl+Alt+Del, secure-desktop capture and input, sign out, restart and shut down can only be tested with the installed (SYSTEM) agent on a test machine. Development mode cannot exercise them.
- The MSI changes a machine-wide policy. The runbook and security notes say so, and an administrator's own setting always wins.
- A forced restart or shut down closes apps without saving. The confirmation dialog and the audit trail are the controls.
- The DeviceHub's stored session gains a `controlling` flag. Sessions stored before this change read as "not controlling" until the next `session.control`.
- The viewer gets no feedback when an agent-side command fails (for example, Ctrl+Alt+Del under a policy that forbids it). The agent log has it.
