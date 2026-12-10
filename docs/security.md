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
| Unauthorized technician access | Cloudflare Access (SSO/MFA) on `app.<domain>`. The Worker **also** verifies the Access JWT (`Cf-Access-Jwt-Assertion`: signature against team certs, `aud`, `exp`). Never trust the header blindly. `AUTH_MODE=dev` is refused unless the request host is `localhost`/`127.0.0.1`. | M2 |
| Rogue device enrollment | Enrollment tokens are short-lived, usage-capped, revocable, hashed at rest (SHA-256), and every use is audited. | M2 |
| Stolen device secret | Secret stored SYSTEM-only (plus DPAPI LocalMachine). Server stores only its hash. Device can be revoked (rejected on next connect). Rotation in M5. | M2 |
| Viewer WebSocket hijack | HMAC-signed tickets `{sessionId, deviceId, technician, exp}`, 60 s expiry, single use, bound to the device's DeviceHub. | M3 |
| Forged or malformed messages | Every message is schema-validated at every hop (DO and agent). Unknown types are ignored. | Validation library in place (M0); enforced at each hop from M2 |
| Local privilege abuse via IPC | Per-session named pipe with a random name and a SYSTEM-only ACL. | M3 |
| Silent surveillance | Mandatory on-screen indicator during sessions (excluded from capture). Every session recorded in `remote_sessions` and `audit_events`. | M3 (tables exist since M0) |
| Media interception | WebRTC DTLS-SRTP (mandatory). TLS for all signaling. No plain `ws://` outside local development. | M3 |
| Secrets leaking into logs | Loggers redact `Authorization`, `ticket`, `deviceSecret` and `token` (any case, any depth). Tests assert this. | **Server: in place (M0).** Agent: M2, with the first secret it handles |
| Internal details leaking in errors | Unexpected errors return `internal_error` with a generic message; details go only to the server log. | **In place (M0)** |
| Supply chain | Exact versions; `pnpm-lock.yaml` and NuGet `packages.lock.json` committed and enforced in CI; pnpm blocks dependency install scripts except an allow-list and holds back releases younger than one day; GitHub Actions pinned to commit SHAs; minimal dependencies, each new one justified (brief §11.9). | **In place (M0)** |

## Standing rules

- The agent **only** performs actions defined in the protocol. There is no generic "run this command" capability.
- Video frames, screenshots and any per-frame data **never** pass through a Worker or Durable Object.
- No secrets, tokens, device secrets or personal data in code, fixtures or logs. Local secrets live in `apps/server/.dev.vars` (gitignored).
- Unsigned remote-access binaries will be flagged by Defender/SmartScreen. Develop the agent in a test VM and add exclusions only there. Code signing comes in M5.
