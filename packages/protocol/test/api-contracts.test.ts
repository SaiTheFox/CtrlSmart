import { describe, expect, it } from "vitest";
import {
  createEnrollmentTokenRequestSchema,
  ENROLLMENT_TOKEN_LIMITS,
  enrollRequestSchema,
} from "../src/index";

describe("createEnrollmentTokenRequestSchema", () => {
  const valid = { label: "Front desk PCs", maxUses: 3, expiresInHours: 24 };

  it("accepts a token within the limits and trims the label", () => {
    expect(createEnrollmentTokenRequestSchema.parse({ ...valid, label: "  Lab  " }).label).toBe(
      "Lab",
    );
  });

  it.each([
    ["an empty label", { label: "   " }],
    ["too many uses", { maxUses: ENROLLMENT_TOKEN_LIMITS.maxUses + 1 }],
    ["zero uses", { maxUses: 0 }],
    ["a lifetime over a week", { expiresInHours: ENROLLMENT_TOKEN_LIMITS.maxLifetimeHours + 1 }],
    ["a fractional lifetime", { expiresInHours: 1.5 }],
  ])("rejects %s", (_label, override) => {
    expect(createEnrollmentTokenRequestSchema.safeParse({ ...valid, ...override }).success).toBe(
      false,
    );
  });
});

describe("enrollRequestSchema", () => {
  it("requires the token alongside the agent identity", () => {
    const identity = {
      agentVersion: "0.1.0",
      hostname: "PC-1",
      osName: "Windows 11 Pro",
      osVersion: "10.0",
      osBuild: "26100",
    };

    expect(enrollRequestSchema.safeParse(identity).success).toBe(false);
    expect(enrollRequestSchema.safeParse({ ...identity, enrollmentToken: "abc" }).success).toBe(
      true,
    );
  });
});
