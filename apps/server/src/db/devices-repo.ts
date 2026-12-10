import type { AgentHelloPayload, DeviceStatus, DeviceSummary } from "@ctrlsmart/protocol";

type DeviceRow = {
  id: string;
  hostname: string;
  os_name: string;
  os_version: string;
  os_build: string;
  agent_version: string;
  status: DeviceStatus;
  last_seen_at: number | null;
  enrolled_at: number;
};

/** What device authentication needs. Kept apart so the hash never reaches API code. */
export type DeviceCredentialRecord = { secretHash: string; revokedAt: number | null };

export type NewDevice = AgentHelloPayload & {
  id: string;
  secretHash: string;
  enrolledAt: number;
  enrolledVia: string;
};

const SUMMARY_COLUMNS =
  "id, hostname, os_name, os_version, os_build, agent_version, status, last_seen_at, enrolled_at";

/** The `devices` table (brief §7.4). Revoked devices are hidden from listings. */
export function devicesRepo(db: D1Database) {
  return {
    async insert(device: NewDevice): Promise<void> {
      await db
        .prepare(
          `INSERT INTO devices (id, hostname, os_name, os_version, os_build, agent_version,
                                secret_hash, status, enrolled_at, enrolled_via)
           VALUES (?, ?, ?, ?, ?, ?, ?, 'offline', ?, ?)`,
        )
        .bind(
          device.id,
          device.hostname,
          device.osName,
          device.osVersion,
          device.osBuild,
          device.agentVersion,
          device.secretHash,
          device.enrolledAt,
          device.enrolledVia,
        )
        .run();
    },

    async list(): Promise<DeviceSummary[]> {
      const { results } = await db
        .prepare(
          `SELECT ${SUMMARY_COLUMNS} FROM devices WHERE revoked_at IS NULL ORDER BY hostname COLLATE NOCASE`,
        )
        .all<DeviceRow>();
      return results.map(toSummary);
    },

    async findById(id: string): Promise<DeviceSummary | null> {
      const row = await db
        .prepare(`SELECT ${SUMMARY_COLUMNS} FROM devices WHERE id = ? AND revoked_at IS NULL`)
        .bind(id)
        .first<DeviceRow>();
      return row === null ? null : toSummary(row);
    },

    async findCredentials(id: string): Promise<DeviceCredentialRecord | null> {
      const row = await db
        .prepare("SELECT secret_hash, revoked_at FROM devices WHERE id = ?")
        .bind(id)
        .first<{ secret_hash: string; revoked_at: number | null }>();
      return row === null ? null : { secretHash: row.secret_hash, revokedAt: row.revoked_at };
    },

    /** On `agent.hello`: online, and refresh the identity the agent reports. */
    async markOnline(id: string, identity: AgentHelloPayload, now: number): Promise<void> {
      await db
        .prepare(
          `UPDATE devices SET status = 'online', last_seen_at = ?, hostname = ?, os_name = ?,
                  os_version = ?, os_build = ?, agent_version = ?
           WHERE id = ?`,
        )
        .bind(
          now,
          identity.hostname,
          identity.osName,
          identity.osVersion,
          identity.osBuild,
          identity.agentVersion,
          id,
        )
        .run();
    },

    /** Writes only when the device was online, so repeated closes cost no row writes. */
    async markOffline(id: string, now: number): Promise<void> {
      await db
        .prepare(
          "UPDATE devices SET status = 'offline', last_seen_at = ? WHERE id = ? AND status = 'online'",
        )
        .bind(now, id)
        .run();
    },
  };
}

function toSummary(row: DeviceRow): DeviceSummary {
  return {
    id: row.id,
    hostname: row.hostname,
    osName: row.os_name,
    osVersion: row.os_version,
    osBuild: row.os_build,
    agentVersion: row.agent_version,
    status: row.status,
    lastSeenAt: row.last_seen_at,
    enrolledAt: row.enrolled_at,
  };
}
