-- Migration 0002: remote input (ADR-0009).
-- Set to 1 the first time the technician switches control on during the session; 0 means the
-- session stayed view-only. Each change is also an audit event (session.control_changed).

ALTER TABLE remote_sessions ADD COLUMN input_enabled INTEGER NOT NULL DEFAULT 0 CHECK (input_enabled IN (0, 1));
