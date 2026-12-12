import { newId } from "../lib/ids";

/** Every audited action. Stored as `audit_events.action`. */
export const AUDIT_ACTIONS = {
  enrollmentTokenCreated: "enrollment_token.created",
  enrollmentTokenRevoked: "enrollment_token.revoked",
  agentInstallerDownloaded: "agent_installer.downloaded",
  deviceEnrolled: "device.enrolled",
  sessionRequested: "session.requested",
  sessionStarted: "session.started",
  sessionEnded: "session.ended",
  sessionControlChanged: "session.control_changed",
  sessionCommandSent: "session.command_sent",
} as const;

export type AuditAction = (typeof AUDIT_ACTIONS)[keyof typeof AUDIT_ACTIONS];

export type AuditEvent = {
  /** Technician email, `agent:<deviceId>`, or `system`. */
  actor: string;
  action: AuditAction;
  targetType: "enrollment_token" | "device" | "remote_session";
  targetId: string;
  at: number;
  details?: Record<string, unknown>;
};

/** Actor string for events caused by an agent. */
export function agentActor(deviceId: string): string {
  return `agent:${deviceId}`;
}

export const SYSTEM_ACTOR = "system";

/** The append-only `audit_events` table. */
export function auditRepo(db: D1Database) {
  return {
    /** The statement, so callers can batch it with the change it records. */
    statement(event: AuditEvent): D1PreparedStatement {
      return db
        .prepare(
          `INSERT INTO audit_events (id, at, actor, action, target_type, target_id, details_json)
           VALUES (?, ?, ?, ?, ?, ?, ?)`,
        )
        .bind(
          newId(),
          event.at,
          event.actor,
          event.action,
          event.targetType,
          event.targetId,
          event.details === undefined ? null : JSON.stringify(event.details),
        );
    },

    async record(event: AuditEvent): Promise<void> {
      await this.statement(event).run();
    },

    async listForTarget(targetType: AuditEvent["targetType"], targetId: string) {
      const { results } = await db
        .prepare(
          `SELECT action, actor, at, details_json FROM audit_events
           WHERE target_type = ? AND target_id = ? ORDER BY at, rowid`,
        )
        .bind(targetType, targetId)
        .all<{ action: string; actor: string; at: number; details_json: string | null }>();
      return results;
    },
  };
}
