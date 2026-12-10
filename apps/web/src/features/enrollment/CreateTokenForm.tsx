import {
  type CreateEnrollmentTokenRequest,
  createEnrollmentTokenRequestSchema,
  ENROLLMENT_TOKEN_LIMITS,
} from "@ctrlsmart/protocol";
import { type FormEvent, useId, useState } from "react";
import buttons from "../../shared/styles/buttons.module.css";
import styles from "./EnrollmentPage.module.css";

const DEFAULT_MAX_USES = 1;
const DEFAULT_LIFETIME_HOURS = 24;

type CreateTokenFormProps = {
  onCreate: (request: CreateEnrollmentTokenRequest) => void;
  isCreating: boolean;
};

/** Label, number of machines and lifetime for a new token, checked against the shared limits. */
export function CreateTokenForm({ onCreate, isCreating }: CreateTokenFormProps) {
  const id = useId();
  const [problem, setProblem] = useState<string | null>(null);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const parsed = createEnrollmentTokenRequestSchema.safeParse({
      label: form.get("label"),
      maxUses: Number(form.get("maxUses")),
      expiresInHours: Number(form.get("expiresInHours")),
    });
    if (!parsed.success) {
      setProblem(
        `Use a label of up to ${ENROLLMENT_TOKEN_LIMITS.maxLabelLength} characters, ` +
          `${ENROLLMENT_TOKEN_LIMITS.minUses}–${ENROLLMENT_TOKEN_LIMITS.maxUses} machines and ` +
          `${ENROLLMENT_TOKEN_LIMITS.minLifetimeHours}–${ENROLLMENT_TOKEN_LIMITS.maxLifetimeHours} hours.`,
      );
      return;
    }
    setProblem(null);
    onCreate(parsed.data);
  }

  return (
    <form className={styles.form} onSubmit={handleSubmit} aria-describedby={`${id}-problem`}>
      <label>
        Label
        <input
          name="label"
          required
          maxLength={ENROLLMENT_TOKEN_LIMITS.maxLabelLength}
          placeholder="Office PCs"
        />
      </label>
      <label>
        Machines
        <input
          name="maxUses"
          type="number"
          required
          min={ENROLLMENT_TOKEN_LIMITS.minUses}
          max={ENROLLMENT_TOKEN_LIMITS.maxUses}
          defaultValue={DEFAULT_MAX_USES}
        />
      </label>
      <label>
        Valid for (hours)
        <input
          name="expiresInHours"
          type="number"
          required
          min={ENROLLMENT_TOKEN_LIMITS.minLifetimeHours}
          max={ENROLLMENT_TOKEN_LIMITS.maxLifetimeHours}
          defaultValue={DEFAULT_LIFETIME_HOURS}
        />
      </label>
      <button type="submit" className={buttons.primary} disabled={isCreating}>
        {isCreating ? "Creating…" : "Create token"}
      </button>
      <p id={`${id}-problem`} role="alert" className={styles.formProblem}>
        {problem}
      </p>
    </form>
  );
}
