/**
 * Structured JSON logger. Workers Logs indexes JSON written to the console, so
 * each entry is one JSON object per line.
 */

export type LogLevel = "debug" | "info" | "warn" | "error";
export type LogFields = Record<string, unknown>;

export type Logger = {
  [Level in LogLevel]: (message: string, fields?: LogFields) => void;
};

export const REDACTED = "[redacted]";

/** Field names whose values must never reach a log line (compared case-insensitively). */
const SECRET_FIELD_NAMES: ReadonlySet<string> = new Set([
  "authorization",
  "ticket",
  "devicesecret",
  "token",
]);

/** Guards against cycles and very deep objects; nothing we log legitimately nests this far. */
const MAX_REDACTION_DEPTH = 8;

/** Returns a copy of `fields` with every secret field, at any depth, replaced by `REDACTED`. */
export function redactSecrets(fields: LogFields, depth = 0): LogFields {
  const copy: LogFields = {};
  for (const [key, value] of Object.entries(fields)) {
    copy[key] = SECRET_FIELD_NAMES.has(key.toLowerCase())
      ? REDACTED
      : redactValue(value, depth + 1);
  }
  return copy;
}

function redactValue(value: unknown, depth: number): unknown {
  if (depth > MAX_REDACTION_DEPTH) {
    return REDACTED;
  }
  if (Array.isArray(value)) {
    return value.map((item) => redactValue(item, depth + 1));
  }
  if (typeof value === "object" && value !== null) {
    return redactSecrets(value as LogFields, depth);
  }
  return value;
}

type LogSink = (line: string) => void;

/**
 * Creates a logger tagged with `component`. `sink` defaults to `console.log`
 * and is a parameter so tests can capture output.
 */
export function createLogger(component: string, sink: LogSink = console.log): Logger {
  const write = (level: LogLevel, message: string, fields: LogFields = {}): void => {
    // Fixed keys come last so a caller's field can never overwrite them.
    sink(JSON.stringify({ ...redactSecrets(fields), level, message, component }));
  };
  return {
    debug: (message, fields) => write("debug", message, fields),
    info: (message, fields) => write("info", message, fields),
    warn: (message, fields) => write("warn", message, fields),
    error: (message, fields) => write("error", message, fields),
  };
}
