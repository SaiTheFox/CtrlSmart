import { readdirSync, readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { MESSAGE_TYPES, parseMessage } from "../src/index";

const FIXTURES_DIR = new URL("../fixtures/", import.meta.url);
const FIXTURE_SUFFIX = ".json";

const fixtureFiles = readdirSync(FIXTURES_DIR).filter((name) => name.endsWith(FIXTURE_SUFFIX));

function readFixture(fileName: string): unknown {
  return JSON.parse(readFileSync(new URL(fileName, FIXTURES_DIR), "utf8"));
}

describe("protocol fixtures", () => {
  it.each(fixtureFiles)("%s parses as a known message of the type in its name", (fileName) => {
    const result = parseMessage(readFixture(fileName));

    expect(result.kind).toBe("ok");
    if (result.kind === "ok") {
      expect(result.message.type).toBe(fileName.slice(0, -FIXTURE_SUFFIX.length));
    }
  });

  it.each(Object.values(MESSAGE_TYPES))("message type %s has a fixture", (type) => {
    expect(fixtureFiles).toContain(`${type}${FIXTURE_SUFFIX}`);
  });
});
