import type { CreateEnrollmentTokenResponse, EnrollmentTokenSummary } from "@ctrlsmart/protocol";
import { useState } from "react";
import { errorMessage } from "../../shared/api/api-error";
import page from "../../shared/styles/page.module.css";
import { AgentInstallerPanel } from "./AgentInstallerPanel";
import { CreateTokenForm } from "./CreateTokenForm";
import { NewTokenPanel } from "./NewTokenPanel";
import { TokenTable } from "./TokenTable";
import { useAgentInstaller } from "./use-agent-installer";
import {
  useCreateEnrollmentToken,
  useEnrollmentTokens,
  useRevokeEnrollmentToken,
} from "./use-enrollment-tokens";

/** Create, list and revoke enrollment tokens (brief §9.1). */
export function EnrollmentPage() {
  const tokens = useEnrollmentTokens();
  const create = useCreateEnrollmentToken();
  const revoke = useRevokeEnrollmentToken();
  const installer = useAgentInstaller();
  const [created, setCreated] = useState<CreateEnrollmentTokenResponse | null>(null);

  function handleRevoke(token: EnrollmentTokenSummary) {
    if (window.confirm(`Revoke “${token.label}”? Machines can no longer enroll with it.`)) {
      revoke.mutate(token.id);
    }
  }

  return (
    <section aria-labelledby="enrollment-heading">
      <h1 id="enrollment-heading" className={page.heading}>
        Enrollment
      </h1>
      <AgentInstallerPanel installer={installer.data} failed={installer.isError} />
      {created === null ? (
        <CreateTokenForm
          isCreating={create.isPending}
          onCreate={(request) => create.mutate(request, { onSuccess: setCreated })}
        />
      ) : (
        <NewTokenPanel
          label={created.token.label}
          plaintext={created.plaintext}
          installer={installer.data}
          onDismiss={() => setCreated(null)}
        />
      )}
      {(create.isError || revoke.isError) && (
        <p role="alert" className={page.error}>
          {errorMessage(create.error ?? revoke.error)}
        </p>
      )}
      <h2 className={page.subheading}>Tokens</h2>
      {tokens.isPending ? (
        <p className={page.muted}>Loading tokens…</p>
      ) : tokens.isError ? (
        <p role="alert" className={page.error}>
          {errorMessage(tokens.error)}
        </p>
      ) : tokens.data.length === 0 ? (
        <p className={page.muted}>No tokens yet.</p>
      ) : (
        <TokenTable
          tokens={tokens.data}
          onRevoke={handleRevoke}
          revokingId={revoke.isPending ? revoke.variables : undefined}
        />
      )}
    </section>
  );
}
