import { describe, expect, it } from "vitest";
import { createLogger, REDACTED, redactSecrets } from "../../src/lib/logger";

describe("redactSecrets", () => {
  it("redacts every secret field name, case-insensitively, at any depth", () => {
    const fields = {
      Authorization: "Bearer abc.def",
      request: { headers: { authorization: "Bearer x" }, query: { ticket: "t" } },
      enrollment: [{ token: "plain" }],
      deviceSecret: "s3cret",
      deviceId: "kept",
    };

    expect(redactSecrets(fields)).toEqual({
      Authorization: REDACTED,
      request: { headers: { authorization: REDACTED }, query: { ticket: REDACTED } },
      enrollment: [{ token: REDACTED }],
      deviceSecret: REDACTED,
      deviceId: "kept",
    });
  });

  it("does not modify the input", () => {
    const fields = { token: "plain" };

    redactSecrets(fields);

    expect(fields.token).toBe("plain");
  });
});

describe("createLogger", () => {
  it("writes one JSON line with level, message, component and redacted fields", () => {
    const lines: string[] = [];
    const log = createLogger("test", (line) => lines.push(line));

    log.warn("Something happened", { deviceId: "d1", deviceSecret: "s3cret" });

    expect(lines).toHaveLength(1);
    expect(JSON.parse(lines[0] ?? "")).toEqual({
      level: "warn",
      message: "Something happened",
      component: "test",
      deviceId: "d1",
      deviceSecret: REDACTED,
    });
  });

  it("never lets a field overwrite the fixed keys", () => {
    const lines: string[] = [];
    const log = createLogger("test", (line) => lines.push(line));

    log.info("Real message", { level: "error", message: "fake", component: "other" });

    expect(JSON.parse(lines[0] ?? "")).toMatchObject({
      level: "info",
      message: "Real message",
      component: "test",
    });
  });
});
