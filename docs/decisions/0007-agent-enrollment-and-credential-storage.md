# ADR-0007: Agent enrollment, credential storage and Windows interop packages

- **Status:** Accepted
- **Date:** 2026-12-10

## Context
M2 needs the agent to enroll once at install time, keep its device secret safe at rest (brief §8.7: SYSTEM-only access list plus DPAPI LocalMachine), and later launch the desktop helper into the user's session (§8.5). Three points were left open by the brief:

1. **How the token reaches the service.** The install script runs elevated as an administrator, not as LocalSystem, and a Windows service cannot be given one-off arguments through `Start-Service`.
2. **How to call DPAPI and set file access lists.** .NET 10 has no built-in DPAPI wrapper, and CLAUDE.md requires an ADR for each new package.
3. **How to run the agent on a developer machine** without installing a service or loosening the production file permissions.

## Decision
- **An `enroll` verb on the service executable:** `CtrlSmart.Agent.Service.exe enroll --server-url <url> --token <token> [--force]`. The install script runs it once, elevated. It writes `agent.json`, calls `POST /agent/v1/enroll` and stores the credentials. The token stays in memory only. Exit codes are documented in `EnrollCommandRunner.ExitCodes`. Re-running the script keeps existing credentials unless `-Force` is given, so upgrades do not create duplicate devices.
- **Credentials:**
  - `credentials.bin` holds `{deviceId, deviceSecret}` as JSON, DPAPI-encrypted with **LocalMachine** scope and fixed, non-secret entropy.
  - The file is created with an explicit, protected access list (SYSTEM only), so it is never readable by anyone else, not even briefly. It is written to a temporary file and then moved into place.
  - LocalMachine scope is required because the enrolling administrator and the LocalSystem service are different accounts. The access list is the real protection; DPAPI makes a copied file useless on another machine.
- **Data directory:**
  - `C:\ProgramData\CtrlSmart` gets a protected access list (SYSTEM and Administrators) and is owned by Administrators.
  - Both are re-applied by `enroll` before anything writes there, because a standard user can create folders under ProgramData first.
- **Packages:**

  | Package | Version | Licence | Why |
  |---|---|---|---|
  | `System.Security.Cryptography.ProtectedData` | 10.0.16 | MIT | First-party DPAPI wrapper on the .NET 10 servicing line. Using it avoids hand-managing `CryptProtectData` output buffers. |
  | `Microsoft.Windows.CsWin32` | 0.3.371 | MIT | Already chosen in the brief (§4) for Win32 interop. It is a build-time source generator, so nothing ships, and it arrives with the M3 helper launcher. |

  File access lists use `System.IO.FileSystemAclExtensions`, which is part of the shared framework, so they need no package.
- **Dev mode:** `--dev-data-dir <dir>` keeps config, credentials and logs in a developer folder that only the current user can access, and runs in the console. The executable refuses the flag when the Service Control Manager starts it, so a misconfigured service can never use the weaker permissions.

## Alternatives considered
- **The service enrolls on first start, reading the token from a file the script writes:** puts the token on disk, which the brief forbids.
- **DPAPI CurrentUser scope:** stronger in principle (only SYSTEM could decrypt), but the administrator who enrolls cannot then write a blob the service can read without running the enroll step as SYSTEM, for example through a scheduled task. That is too much machinery for a dev installer, and the access list already restricts the file to SYSTEM.
- **CsWin32 `CryptProtectData` instead of ProtectedData:** one package fewer, but it needs unsafe code and manual `LocalFree` for no gain.
- **`System.CommandLine` for argument parsing:** three options don't justify a dependency.

## Consequences
- The token appears on the command line of the elevated `enroll` process (and of the install script itself, as the brief specifies). Process-creation auditing can record it. Mitigation: tokens are short-lived, use-limited and revocable. Consider stdin input when the MSI arrives (M5).
- `credentials.bin` cannot be inspected by administrators without taking ownership. That is intended.
- `ToString()` of `DeviceCredentials` and `EnrollCommand` redacts the secret and the token, so neither can reach a log through formatting.
