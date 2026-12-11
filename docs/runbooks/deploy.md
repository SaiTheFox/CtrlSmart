# Runbook: deploy to Cloudflare

Puts the Worker, the dashboard, the D1 database, the DeviceHub Durable Object and the installers R2 bucket on `app.ctrlsmart.com` and `agent.ctrlsmart.com` (brief §7, ADR-0002, ADR-0005, ADR-0010). Run the commands from the repository root in PowerShell. Everything fits the Workers free plan; R2 has to be enabled on the account.

The first deploy is manual. CI does not deploy.

## 1. Sign in

```powershell
pnpm install
```

```powershell
pnpm --filter @ctrlsmart/server exec wrangler login
```

## 2. Create the database (once)

```powershell
pnpm --filter @ctrlsmart/server exec wrangler d1 create ctrlsmart
```

Copy the `database_id` it prints into `apps/server/wrangler.jsonc`, under `d1_databases`, next to `"database_name": "ctrlsmart"`, and commit it. The id is not a secret. Then apply the migrations to the remote database:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler d1 migrations apply DB --remote
```

Run that last command again whenever a new migration is added, before deploying the code that needs it.

## 3. Protect the dashboard with Cloudflare Access (once)

In the Cloudflare dashboard, open **Zero Trust → Access → Applications → Add an application → Self-hosted**:

- **Domain:** `app.ctrlsmart.com`. Protect only this hostname. `agent.ctrlsmart.com` must stay outside Access, because devices authenticate with their own credentials (ADR-0005).
- **Policy:** Allow, including only your own email address (or your team's).
- After saving, copy the **Application Audience (AUD) tag**. The **team domain** (`<team>.cloudflareaccess.com`) is under **Zero Trust → Settings**.

Put both into `apps/server/wrangler.jsonc` under `vars` (`ACCESS_AUD`, and `ACCESS_TEAM_DOMAIN` without `https://`) and commit. Until both are set, every dashboard API request fails with `auth_misconfigured` rather than running with weaker checks.

## 4. Create the installers bucket (once)

The Worker serves the agent MSI from R2 (ADR-0010), and a deploy fails if the bucket it is bound to does not exist. Enable R2 on the account (Cloudflare dashboard → **R2**), then:

```powershell
pnpm --filter @ctrlsmart/server exec wrangler r2 bucket create ctrlsmart-installers
```

Building and uploading MSIs: [agent-installer.md](agent-installer.md).

## 5. Deploy

```powershell
pnpm --filter @ctrlsmart/web build
```

```powershell
pnpm --filter @ctrlsmart/server exec wrangler deploy
```

The two `custom_domain` routes create the DNS records for `app.` and `agent.` on the first deploy. The deploy fails if either name already has a DNS record; delete that record first.

## 6. Set the viewer-ticket secret (once)

Generate 32 random bytes and store them as the secret; wrangler prompts for the value. This form works in both Windows PowerShell 5.1 and PowerShell 7:

```powershell
$b = New-Object byte[] 32; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)
```

```powershell
pnpm --filter @ctrlsmart/server exec wrangler secret put SESSION_TICKET_SECRET
```

Changing the secret later only invalidates tickets that are less than 60 s old.

## 7. Check

| What | Expected |
|---|---|
| `https://app.ctrlsmart.com/` | The Access sign-in, then the Devices page |
| `https://app.ctrlsmart.com/api/health` | `{"ok":true,…}` |
| `https://agent.ctrlsmart.com/api/health` | 404: each hostname serves only its own prefix |
| Logs | `pnpm --filter @ctrlsmart/server exec wrangler tail` |

Then upload an agent MSI and install agents from the Enrollment page ([agent-installer.md](agent-installer.md)), or install from a clone of the repository ([agent-dev-install.md](agent-dev-install.md), with `-ServerUrl https://agent.ctrlsmart.com`).

## Updating

Apply any new migrations (step 2), then repeat step 5. Agents reconnect by themselves after a deploy: the Durable Object restarts, the agent's socket closes, and the agent retries with backoff.
