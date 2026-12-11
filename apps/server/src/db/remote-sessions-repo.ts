/** The `remote_sessions` table: one row per requested screen session (brief §7.4). */
export function remoteSessionsRepo(db: D1Database) {
  return {
    async insert(session: {
      id: string;
      deviceId: string;
      technicianEmail: string;
      requestedAt: number;
    }) {
      await db
        .prepare(
          "INSERT INTO remote_sessions (id, device_id, technician_email, requested_at) VALUES (?, ?, ?, ?)",
        )
        .bind(session.id, session.deviceId, session.technicianEmail, session.requestedAt)
        .run();
    },

    /**
     * Records the start. The protocol has no "media connected" message, so a
     * session counts as started when the agent accepts it (docs/protocol.md).
     */
    async markStarted(id: string, now: number): Promise<void> {
      await db
        .prepare("UPDATE remote_sessions SET started_at = ? WHERE id = ? AND started_at IS NULL")
        .bind(now, id)
        .run();
    },

    /** Records that the technician switched remote control on at least once (ADR-0009). */
    async markInputEnabled(id: string): Promise<void> {
      await db.prepare("UPDATE remote_sessions SET input_enabled = 1 WHERE id = ?").bind(id).run();
    },

    /** Idempotent: only the first end is recorded. */
    async markEnded(id: string, now: number, endReason: string): Promise<void> {
      await db
        .prepare(
          "UPDATE remote_sessions SET ended_at = ?, end_reason = ? WHERE id = ? AND ended_at IS NULL",
        )
        .bind(now, endReason, id)
        .run();
    },

    async findById(id: string) {
      return db
        .prepare(
          `SELECT id, device_id, technician_email, requested_at, started_at, ended_at, end_reason,
                  input_enabled
           FROM remote_sessions WHERE id = ?`,
        )
        .bind(id)
        .first<{
          id: string;
          device_id: string;
          technician_email: string;
          requested_at: number;
          started_at: number | null;
          ended_at: number | null;
          end_reason: string | null;
          input_enabled: 0 | 1;
        }>();
    },
  };
}
