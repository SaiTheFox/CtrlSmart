# ADR-0011: Installer downloads with enrollment built in, code signing, WiX v7

- **Status:** Accepted
- **Date:** 2026-12-10

## Context
With ADR-0010, installing the agent needs two things a technician has to carry to the machine: the MSI, and an elevated `msiexec` command with the server URL and a token. Most RMMs instead hand out an installer that already knows its server and tenant, so running it is all it takes. We want the same.

Constraints and facts:
- The MSI should be signed (ADR-0010's plan), and a signature covers the whole file. The server cannot write a token into a signed MSI per download without signing on every download, which would put the signing key in the Worker.
- Windows Installer sets `OriginalDatabase` to the full path of the package being installed, and an installer's file name survives a browser download (apart from a " (1)" suffix when the name is taken).
- The brief (§8.7) says the token is passed once at install time and never written to disk. A file that carries a token is written to disk by definition.
- Enrollment tokens are 32 random bytes in base64url (43 characters), short-lived (at most a week) and capped in uses. They are stored only as a hash.
- WiX v7 builds only after the EULA is accepted (ADR-0010). The repository owner has chosen v7 and expects no revenue for a long time, so the fee does not apply.

## Decision

**Token in the file name.**
- `POST /api/agent-installer/download` (technician, form post, body `token=<plaintext>`) checks that the token can still enroll and streams the newest MSI as `CtrlSmart.Agent-<version>-x64_<token>.msi`. The MSI's bytes, and so its signature, are unchanged.
- It is a form post rather than a link, so the token stays out of URLs, browser history and server logs. Form posts carry the Access cookie, so the route refuses requests whose `Sec-Fetch-Site` is not `same-origin` and whose `Origin` is not the app's own (`cross_origin_request`, 403).
- The response is `Cache-Control: no-store`. The audit log records `agent_installer.downloaded` with the token's id and the version, never the token.
- The dashboard shows **Download installer** next to a new token. The form posts into a hidden frame: a download leaves the page alone, and an error page in the frame is shown as a message.

**Server URL built in.** `build-msi.ps1 -ServerUrl <agent URL>` (now required) makes it `SERVERURL`'s default. The command line can still override it.

**MSI.**
- `TOKENINFILENAME` is set when `OriginalDatabase` contains `-x64_`. Windows Installer conditions can only test substrings; the agent parses the name properly.
- The enroll action runs when `ENROLLMENTTOKEN` or `TOKENINFILENAME` is set, and passes `--installer-path "[OriginalDatabase]"` as well as `--token "[ENROLLMENTTOKEN]"`.
- Launch conditions: a first install needs a token (property or file name) or an existing enrollment. An upgrade (`WIX_UPGRADE_DETECTED`) needs neither. A token needs a server URL, built in or given.

**Agent.** `enroll` takes `--installer-path <msi>`. It uses `--token` when that is not empty, and otherwise reads the token from the file name: `CtrlSmart.Agent-<x.y.z>-x64_<token>.msi`, optionally followed by ` (n)` or `(n)`, case-insensitive. With no token anywhere it exits 5 and logs what to do. The path counts as secret: it is redacted when the command is logged.

**Code signing (built).** `build-msi.ps1` signs both executables after publishing and the MSI after packaging, then checks each signature. SHA-256 Authenticode with an RFC 3161 timestamp.
- `-CertificateThumbprint`: a certificate in the user's store, including one on a hardware token (OV). Timestamps from DigiCert by default.
- `-TrustedSigningMetadata` and `-TrustedSigningDlib`: Azure Trusted Signing through signtool's dlib. Timestamps from Microsoft by default.
- `-TimestampUrl` overrides the default.
- Without either, it warns and builds unsigned. Signing needs `signtool.exe` from the Windows SDK. No certificate, key or password is in the repository.

**WiX v7.** `WixToolset.Sdk/7.0.1`. Accepting its OSMF EULA is the repository owner's decision, made by them, not by a script on their behalf; the owner accepted it on 2026-12-10. A build accepts it with `build-msi.ps1 -AcceptWixEula` (`-p:AcceptEula=wix7`), or once per user and machine with `wix eula accept wix7`. CI passes the switch from then on. The authoring did not change.

## Alternatives considered
- **Writing the token into the MSI per download** (a property, a transform, a stamped config file). It breaks the signature, or needs the signing key in the Worker.
- **An MST transform or a separate config file downloaded next to the MSI.** That is two files to keep together, and running the MSI alone would still fail.
- **A bootstrapper EXE (WiX Burn) with the token appended after the signature.** Data appended to a signed file's certificate table still verifies, but Microsoft treats that as a weakness to close (MS13-098, `EnableCertPaddingCheck`). It also adds a second build product and WiX's Burn engine to every endpoint.
- **A short code that the installer exchanges for a token.** It still needs something that is unique per download inside or next to the installer, so it moves the problem without removing it.
- **Keeping only the command line.** It is safe, and it stays available for deployment tools, but it is the friction this ADR removes.

## Consequences
- **The token lives on disk until it expires or is used up.** It sits in the downloaded file's name, in the browser's download history, and once installed in places local users can read: the Installer source list in the registry (`PackageName`), and the `MsiInstaller` entries in the Application event log. Verbose MSI logs (`/l*v`) also show it. This is the deviation from brief §8.7. It is acceptable because tokens expire within a week, cap their uses, and are revoked with one click, and because a token only lets a machine join; it gives no access to other devices. What follows:
  - For one machine, create a token with one use and a short lifetime. Once used, the file name is harmless.
  - For many machines (the RMM pattern of one installer per site), the file is a key to join the tenant until its uses run out or it expires. Treat it like one, and revoke the token when the rollout ends.
  - Deployment tools and anything that keeps logs should use the plain MSI with `ENROLLMENTTOKEN`, which stays hidden from MSI logs.
- Brief §8.7 now points here for this exception.
- An MSI built without `-ServerUrl` cannot exist through the script. One built by hand without it needs `SERVERURL` on the command line, and the launch condition says so.
- Signing works without code changes once a certificate exists. Getting one (Azure Trusted Signing, or an OV certificate on a token) is up to the owner. SmartScreen reputation still builds up over the first releases.
- Building the MSI needs the WiX EULA accepted on every build machine and in CI.
- Downloads with a token are audited, so the audit log shows who handed out which installer.
