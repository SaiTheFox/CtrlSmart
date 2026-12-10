import { describe, expect, it } from "vitest";
import { findViolations } from "../check-core-imports/find-violations.ts";

const CORE_FILE = "apps/server/src/core/sessions/tickets.ts";
const LIB_FILE = "apps/server/src/lib/crypto.ts";

function specifiersFlagged(path: string, source: string): string[] {
  return findViolations([{ path, source }]).map((violation) => violation.specifier);
}

describe("findViolations in core/", () => {
  it("allows core, lib and the allowed packages", () => {
    const source = `
      import { relay } from "../signaling/relay";
      import { sha256 } from "../../lib/crypto";
      import { MESSAGE_TYPES } from "@ctrlsmart/protocol";
      import { z } from "zod";
      import type { Thing } from "./thing";
    `;

    expect(specifiersFlagged(CORE_FILE, source)).toEqual([]);
  });

  it("refuses Cloudflare modules, Env, db, routes, durable objects and other packages", () => {
    const source = `
      import { DurableObject } from "cloudflare:workers";
      import type { Env } from "../../env";
      import { devicesRepo } from "../../db/devices-repo";
      export { health } from "../../routes/health";
      import { Hono } from "hono";
      import "node:crypto";
      const hub = await import("../../durable-objects/device-hub");
      import {
        thing,
      } from "../../auth/device-auth";
    `;

    expect(specifiersFlagged(CORE_FILE, source).sort()).toEqual(
      [
        "../../auth/device-auth",
        "../../db/devices-repo",
        "../../durable-objects/device-hub",
        "../../env",
        "../../routes/health",
        "cloudflare:workers",
        "hono",
        "node:crypto",
      ].sort(),
    );
  });

  it("refuses a sibling folder whose name merely starts with core", () => {
    expect(specifiersFlagged(CORE_FILE, `import { x } from "../../core-extras/x";`)).toEqual([
      "../../core-extras/x",
    ]);
  });
});

describe("findViolations in lib/", () => {
  it("allows lib and portable packages", () => {
    const source = `import { AppError } from "./errors"; import type { X } from "hono/utils/http-status";`;

    expect(specifiersFlagged(LIB_FILE, source)).toEqual([]);
  });

  it("refuses Cloudflare modules and imports from other layers", () => {
    const source = `import { env } from "cloudflare:workers"; import { relay } from "../core/signaling/relay";`;

    expect(specifiersFlagged(LIB_FILE, source).sort()).toEqual(
      ["../core/signaling/relay", "cloudflare:workers"].sort(),
    );
  });
});

describe("findViolations elsewhere", () => {
  it("ignores files outside core/ and lib/", () => {
    const source = `import { DurableObject } from "cloudflare:workers";`;

    expect(specifiersFlagged("apps/server/src/durable-objects/device-hub.ts", source)).toEqual([]);
  });
});
