-- Migration 0001: initial schema (brief §7.4).
-- All timestamps: INTEGER unix epoch milliseconds. All ids: TEXT UUID v4.

CREATE TABLE enrollment_tokens (
  id            TEXT PRIMARY KEY,
  token_hash    TEXT NOT NULL UNIQUE,          -- sha256 hex of plaintext
  label         TEXT NOT NULL,
  max_uses      INTEGER NOT NULL DEFAULT 1,
  uses          INTEGER NOT NULL DEFAULT 0,
  expires_at    INTEGER NOT NULL,
  created_by    TEXT NOT NULL,                 -- technician email
  created_at    INTEGER NOT NULL,
  revoked_at    INTEGER
);

CREATE TABLE devices (
  id             TEXT PRIMARY KEY,
  hostname       TEXT NOT NULL,
  os_name        TEXT NOT NULL,
  os_version     TEXT NOT NULL,
  os_build       TEXT NOT NULL,
  agent_version  TEXT NOT NULL,
  secret_hash    TEXT NOT NULL,                -- sha256 hex of device secret
  status         TEXT NOT NULL DEFAULT 'offline' CHECK (status IN ('online','offline')),
  last_seen_at   INTEGER,
  enrolled_at    INTEGER NOT NULL,
  enrolled_via   TEXT REFERENCES enrollment_tokens(id),
  revoked_at     INTEGER
);
CREATE INDEX idx_devices_status ON devices(status);

CREATE TABLE remote_sessions (
  id               TEXT PRIMARY KEY,
  device_id        TEXT NOT NULL REFERENCES devices(id),
  technician_email TEXT NOT NULL,
  requested_at     INTEGER NOT NULL,
  started_at       INTEGER,                    -- when media connected
  ended_at         INTEGER,
  end_reason       TEXT
);
CREATE INDEX idx_remote_sessions_device ON remote_sessions(device_id, requested_at);

CREATE TABLE audit_events (
  id            TEXT PRIMARY KEY,
  at            INTEGER NOT NULL,
  actor         TEXT NOT NULL,                 -- technician email, 'agent:<deviceId>', or 'system'
  action        TEXT NOT NULL,                 -- e.g. 'enrollment_token.created', 'session.started'
  target_type   TEXT NOT NULL,
  target_id     TEXT NOT NULL,
  details_json  TEXT
);
CREATE INDEX idx_audit_events_target ON audit_events(target_type, target_id, at);
