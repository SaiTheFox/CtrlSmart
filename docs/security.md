# Security

CtrlSmart is a remote-access tool, which makes it a backdoor by definition. Every design choice assumes an attacker is trying to use it. This document is the threat model and the list of controls; update it in the same PR as any security-relevant change (and write an ADR for a security-model change).

## Assumed attackers

- Someone holding a **stolen enrollment token**.
- Someone holding a **stolen device secret**.
- A **malicious local user** on an endpoint (standard user or local admin without SYSTEM).
- A **compromised technician browser session**.
- Someone **replaying or forging signaling messages**.

## Threats and controls

| Threat | Control | Status |
|---|---|---|
| Unauthorized technician access | Cloudflare Access (SSO/MFA) on `app.<domain>`. The Worker **also** verifies the Access JWT (`Cf-Access-Jwt-Assertion`: signature against team certs, `aud`, `exp`). Never trust the header blindly. `AUTH_MODE=dev` is refused unless the request host is `localhost`/`127.0.0.1`. | **In place (M2).** The Access application itself is created at deploy (`docs/runbooks/deploy.md`). |
| Rogue device enrollment | Enrollment tokens are short-lived, usage-capped, revocable, hashed at rest (SHA-256), and every use is audited. | **In place (M2)** |
| Enrollment token leaking during install | The MSI marks `ENROLLMENTTOKEN` hidden and runs enrollment with `HideTarget`, so MSI logs, verbose ones included, never contain it. It is still on the `msiexec` (or `install-dev.ps1`) command line: local administrators can see it while the install runs, and PowerShell's history file keeps it if it was typed there. Its short life and usage cap limit the damage (ADR-0010). | **In place (M5)** |
| Token in a downloaded installer's file name | By design, the file is the key (ADR-0011): its name stays in the Downloads folder and browser history, and after install in the Installer registry source list and the Application event log, both readable by local users, and in verbose MSI logs. Exposure ends when the token expires (at most a week), is used up or is revoked. The dashboard posts the token in a form body (never a URL), the route accepts only same-origin posts, the response is `no-store`, and each download is audited by token id. Use one-use tokens for single machines; deployment tools use the plain MSI with `ENROLLMENTTOKEN`. | **In place (M5)** |
| Tampered or impersonated agent installer | MSIs are downloaded only by technicians, behind Access, from an R2 bucket only the account can write to. The MSI embeds no third-party installer code: its custom actions run the agent and `sc.exe`. A token in the file name leaves the signed bytes untouched. `build-msi.ps1` signs both executables and the MSI (SHA-256, RFC 3161 timestamp) with a certificate from the store or Azure Trusted Signing, and checks the signatures (ADR-0011). | **Download: in place (M5).** Signing: built, waiting for a certificate. |
| Stolen device secret | Secret stored SYSTEM-only (plus DPAPI LocalMachine). Server stores only its hash. Device can be revoked (rejected on next connect). Rotation in M5. | **In place (M2)**, except that revoking has no dashboard button or API yet: set `devices.revoked_at` in D1. Rotation M5. |
| Viewer WebSocket hijack | HMAC-signed tickets `{sessionId, deviceId, technician, exp}`, 60 s expiry, single use, bound to the device's DeviceHub. | **In place (M3)** |
| Forged or malformed messages | Every message is schema-validated at every hop (DO, service and helper). Unknown types are ignored. The DeviceHub relays only between the agent and the viewer of the one active session, in the catalog's direction, with a matching `sessionId`. | **In place (M3)** |
| Local privilege abuse via IPC | Per-session named pipe with a random name, a SYSTEM-only ACL and `FirstPipeInstance` (no squatting). The service accepts only the PID it launched (`GetNamedPipeClientProcessId`); the helper connects with `CurrentUserOnly`, so a user process cannot pose as either end. 1 MiB frame cap; the helper may send only `signal.offer`, `signal.ice` and `session.end` (ADR-0008). | **In place (M3)** |
| Remote input without a record, or beyond what the technician meant | Every session starts view-only. Control is switched on with `session.control` through the server, which records it (`remote_sessions.input_enabled`, a `session.control_changed` audit event per change). The helper applies input only while the server-relayed switch is on, so a modified viewer cannot control a device without the record. Input is validated (positions on screen, named buttons, bounded wheel, known keys) and limited to what `SendInput` can do: no Ctrl+Alt+Del, nothing on the secure desktop. Keys and buttons held when control goes off, the viewer loses focus or the session ends are released (ADR-0009). | **In place (M4)** |
| Helper launched into the wrong place, or left running | Started only in the active console session and only with a user signed in. Started suspended inside a kill-on-close job object, so it dies with the service. Killed if it has not exited 10 s after the pipe closes. Nothing secret on its command line. | **In place (M3)** |
| Silent surveillance | Mandatory on-screen indicator for the whole session: "*name* (*email*) is viewing this screen", or "is controlling this screen" while control is on, topmost, excluded from capture, and click-through so it never blocks input (ADR-0009). Every session recorded in `remote_sessions` (requested, started, ended, reason, whether input was enabled) and `audit_events`. | **In place (M3, M4)** |
| Input from the helper that the technician did not send | Apart from the viewer's input, the helper's one input is a single zero-distance mouse move (`SendInput`) when no screen image arrives within 1 s of starting, to wake a sleeping display (ADR-0006). It does not move the pointer or click, and if it fails the session continues. | **In place (M3)** |
| Media interception | WebRTC DTLS-SRTP (mandatory). TLS for all signaling. No plain `ws://` outside local development. | **In place (M3)** |
| Secrets leaking into logs | Loggers redact `Authorization`, `ticket`, `deviceSecret` and `token` (any case, any depth). Tests assert this. | **Server: in place (M0).** **Agent: in place (M2)**: records that hold a secret print it as `[redacted]`, and no log line carries a token or secret. |
| Internal details leaking in errors | Unexpected errors return `internal_error` with a generic message; details go only to the server log. | **In place (M0)** |
| Supply chain | Exact versions; `pnpm-lock.yaml` and NuGet `packages.lock.json` committed and enforced in CI; pnpm blocks dependency install scripts except an allow-list and holds back releases younger than one day; GitHub Actions pinned to commit SHAs; minimal dependencies, each new one justified (brief §11.9). The WiX SDK that builds the MSI is pinned too (7.0.1, ADR-0011); it runs only at build time. | **In place (M0)** |

## Standing rules

- The agent **only** performs actions defined in the protocol. There is no generic "run this command" capability.
- Video frames, screenshots and any per-frame data **never** pass through a Worker or Durable Object.
- No secrets, tokens, device secrets or personal data in code, fixtures or logs. Local secrets live in `apps/server/.dev.vars` (gitignored).
- Unsigned remote-access binaries will be flagged by Defender/SmartScreen. Develop the agent in a test VM and add exclusions only there. Code signing is planned in ADR-0010.
