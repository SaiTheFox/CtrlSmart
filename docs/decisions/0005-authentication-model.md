# ADR-0005: Authentication model

- **Status:** Accepted
- **Date:** 2026-12-09

## Context
A remote-access tool is a backdoor by design, so every caller must be authenticated, with the threats in brief §10 in mind: stolen enrollment tokens, stolen device secrets, hijacked viewer sockets and replayed signaling. We do not want to build login, MFA or password storage ourselves.

## Decision
Three separate credentials, one per kind of caller:

1. **Technicians:** **Cloudflare Access** (Zero Trust SSO/MFA) protects `app.<domain>`. The Worker **also** verifies the `Cf-Access-Jwt-Assertion` JWT itself (signature against the team's certs, `aud`, `exp`) rather than trusting the header. Local development uses `AUTH_MODE=dev`, which the Worker refuses unless the request host is `localhost`/`127.0.0.1`.
2. **Agents:**
   - **Enrollment tokens**: created by a technician, short-lived, usage-capped, revocable, stored only as a SHA-256 hash, and every use is audited. Passed to the installer once and never written to disk.
   - Enrollment exchanges a token for a **device id plus a 32-byte random device secret**. The server stores only the secret's hash. The agent stores the secret in a SYSTEM-only file, DPAPI (LocalMachine) encrypted. It connects with `Authorization: Bearer <deviceId>.<deviceSecret>` to `agent.<domain>`, which is not behind Access.
3. **Viewer WebSockets:** **HMAC-signed tickets** `{sessionId, deviceId, technician, exp}` with a 60-second expiry, single use (the DeviceHub refuses a second attach), bound to the device's DeviceHub. The HMAC key is the `SESSION_TICKET_SECRET` Worker secret.

## Alternatives considered
- Building our own login and MFA: large attack surface, no benefit at this size.
- Long-lived API keys for agents without enrollment: a leaked install command would enroll devices forever.
- Putting the Access cookie/JWT on the viewer WebSocket directly: browsers cannot set headers on WebSocket upgrades; a short single-use ticket is simpler and narrower.

## Consequences
- Access in production protects `app.ctrlsmart.com` (a Cloudflare zone already), set up in M2 along with the Access application's audience tag (`ACCESS_AUD`) and team domain (`ACCESS_TEAM_DOMAIN`).
- Revoking a device rejects its next connection; kicking a live socket and rotating secrets arrive in M5.
- Loggers must redact `Authorization`, `ticket`, `deviceSecret` and `token` everywhere; tests assert it.
