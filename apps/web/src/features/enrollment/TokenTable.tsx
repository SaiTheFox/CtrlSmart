import type { EnrollmentTokenSummary } from "@ctrlsmart/protocol";
import buttons from "../../shared/styles/buttons.module.css";
import page from "../../shared/styles/page.module.css";

const STATUS_LABELS: Record<EnrollmentTokenSummary["status"], string> = {
  active: "Active",
  expired: "Expired",
  revoked: "Revoked",
  used_up: "Used up",
};

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

type TokenTableProps = {
  tokens: readonly EnrollmentTokenSummary[];
  onRevoke: (token: EnrollmentTokenSummary) => void;
  revokingId: string | undefined;
};

export function TokenTable({ tokens, onRevoke, revokingId }: TokenTableProps) {
  return (
    <table className={page.table}>
      <thead>
        <tr>
          <th scope="col">Label</th>
          <th scope="col">Used</th>
          <th scope="col">Expires</th>
          <th scope="col">Status</th>
          <th scope="col">
            <span className={page.visuallyHidden}>Actions</span>
          </th>
        </tr>
      </thead>
      <tbody>
        {tokens.map((token) => (
          <tr key={token.id}>
            <td>{token.label}</td>
            <td>
              {token.uses} / {token.maxUses}
            </td>
            <td>{dateFormat.format(token.expiresAt)}</td>
            <td>{STATUS_LABELS[token.status]}</td>
            <td>
              {token.status === "active" && (
                <button
                  type="button"
                  className={buttons.danger}
                  onClick={() => onRevoke(token)}
                  disabled={revokingId === token.id}
                >
                  Revoke
                </button>
              )}
            </td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
