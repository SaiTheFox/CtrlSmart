# ADR-0010: Agent MSI installer and download

- **Status:** Accepted. ADR-0011 adds installers named with a token, builds the signing plan below, and moves to WiX v7.
- **Date:** 2026-12-10

## Context
Until now the only way to install the agent was `install-dev.ps1`, which needs a clone of the repository and the .NET SDK on every endpoint (brief §8.8). M5 calls for an MSI built with WiX and a code-signing plan (brief §12), and technicians need somewhere to download the MSI from.

Constraints and facts:
- The service and the helper ship as self-contained single-file executables (brief §8.8): about 73 and 83 MiB, 58 MiB together once compressed in an MSI.
- Workers static assets accept files up to 25 MiB, so the dashboard's own assets cannot carry the MSI.
- The enrollment token is passed once at install time and never written to disk (brief §8.7). Installs run as SYSTEM through Windows Installer.
- WiX's licence changed. From v6 its releases come under the Open Source Maintenance Fee EULA. v7 (April 2026) will not build until someone accepts that EULA (error WIX7015), and the fee applies once a project earns US$10,000 a year. WiX v5 is MS-RL with no such terms, but its security fixes ended on 2026-02-05.

## Decision

**Tool.** WiX v5.0.2 (`WixToolset.Sdk/5.0.2`, pinned), used at build time only. The MSI contains no WiX code: no WiX custom-action DLLs and no `Binary` table. Its two custom actions run the agent itself and Windows' `sc.exe`. So the tool's support status affects the build machine, not endpoints. Moving to v7 means changing the SDK version, after the repository owner accepts the OSMF EULA (`wix eula accept wix7`). The authoring (`installer/Package.wxs`, the v4 schema) stays the same.

**Package** (`apps/agent/installer/`, built by `scripts/build-msi.ps1`, kept out of the solution so the everyday build does not publish):
- Per-machine, x64, into `C:\Program Files\CtrlSmart\Agent\`: both executables and their symbols.
- The `CtrlSmartAgent` service: LocalSystem, automatic start, started at install, stopped and removed at uninstall.
- Restart on failure (5 s, 30 s, then 60 s; the count resets daily), set by a deferred `sc.exe failure` action. Windows Installer's `MsiServiceConfigFailureActions` table is documented not to work reliably, and WiX's replacement (`util:ServiceConfig`) would put a WiX custom-action DLL into the MSI.
- The version is the service executable's file version, which is the agent's `<Version>`.
- `MajorUpgrade` with same-version upgrades allowed: a rebuilt MSI replaces the installed one rather than installing a second copy.
- UpgradeCode `8A5FDCFF-0E77-4BBB-B0A0-3FF5DBEE10B3`, never to change.

**Enrollment.**
- Properties `SERVERURL` and `ENROLLMENTTOKEN`, both `Secure`; the token is also `Hidden`.
- A deferred custom action without impersonation (so it runs as SYSTEM) runs `CtrlSmart.Agent.Service.exe enroll --keep-existing --server-url … --token …` after the files are installed and before the service starts. `HideTarget` keeps the command line out of the MSI log.
- A refused token fails the install, which rolls back; the agent's enroll log says why.
- `--keep-existing` is new: on a machine that is already enrolled, it keeps that enrollment and exits 0. Reinstalling or upgrading with a token therefore works instead of failing.
- Launch conditions: a first install needs a token or an existing `C:\ProgramData\CtrlSmart\agent.json`, because the service cannot start without one. A token needs `SERVERURL`.

**Uninstall** removes the service and the binaries. It leaves `C:\ProgramData\CtrlSmart` (config, credentials, logs), which the agent created, not the MSI. A later install without a token reconnects as the same device.

**Distribution.**
- An R2 bucket, `ctrlsmart-installers`, bound to the Worker as `INSTALLERS`. MSIs are uploaded by hand (`wrangler r2 object put`) as `agent/CtrlSmart.Agent-<version>-x64.msi`.
- On the app hostname, behind Access and the technician check:
  - `GET /api/agent-installer` returns the highest version uploaded.
  - `GET /api/agent-installer/:fileName` streams it as an attachment. Names outside the pattern are refused, so only that folder can be read.
- The Enrollment page shows the download, and with each new token the `msiexec` command that uses it.

**Publishing.** `publish-agent.ps1` publishes both executables for `install-dev.ps1` and `build-msi.ps1`, with the single-file analyzer off. The analyzer needs the ILLink pack, whose version follows the installed SDK. Before this, every publish added that pack to the lock files, and an ordinary build removed it again.

**Code signing (plan; built in ADR-0011).**
- Sign both executables after publishing and before packaging, then sign the MSI. Use Authenticode SHA-256 with an RFC 3161 timestamp, so signatures outlive the certificate.
- The certificate comes from a cloud signing service whose keys stay in an HSM (Azure Trusted Signing), or an OV certificate on a hardware token. Neither is in the repository: a release machine or a CI job on release tags holds the credentials.
- SmartScreen reputation builds up over time even for signed files, so expect warnings for the first releases.
- Until this lands the MSI is unsigned. Defender and SmartScreen may flag it; use test machines.

## Alternatives considered
- **WiX v7 now.** Maintained, but its EULA has to be accepted by the repository owner, and from US$10,000 of annual revenue it costs a fee. Switching is a one-line change once the owner decides.
- **WiX v6.** It carries the same OSMF terms without the explicit acceptance step, and offers no advantage over v7.
- **`ServiceConfigFailureActions` or `util:ServiceConfig`.** The first is documented as unreliable, and the second ships a WiX custom-action DLL that would run as SYSTEM on endpoints.
- **Serving the MSI as a static asset.** It is 58 MiB against a 25 MiB limit. Getting under the limit would mean giving up single-file executables (brief §8.8) or trimming code that relies on reflection (SIPSorcery, Serilog), and it would still be close to the limit.
- **GitHub Releases.** The repository is private, so every download needs a GitHub sign-in, and releases would be a second place to manage.
- **A public download URL.** Nothing needs one, and keeping the MSI behind Access hides which version is deployed.
- **MSIX.** It installs only when signed by a certificate the machine trusts, which we do not have yet.

## Consequences
- R2 must be enabled on the Cloudflare account, and the bucket created, before the first deploy with this binding; that deploy fails without the bucket (`docs/runbooks/agent-installer.md`). Each MSI is about 58 MiB.
- Releasing an agent means bumping `<Version>`, running `build-msi.ps1` and uploading the file. The dashboard offers the new version straight away; installed agents do not update themselves (auto-update is a separate M5 ADR).
- The token is on the `msiexec` command line, as it was on the script's: local administrators can see it in the process list while the install runs. If it is typed in PowerShell, it also lands in PowerShell's history file. MSI logs never contain it. Tokens are short-lived and usage-capped, which limits the exposure.
- WiX v5 gets no more security fixes. That is acceptable for a build-time tool that adds no code to the MSI, but it is the reason to move to v7.
- The installer has not been through a real install in CI. Each release should be installed, upgraded and uninstalled once on a test machine before the file is uploaded (runbook).
