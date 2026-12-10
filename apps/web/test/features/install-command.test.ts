import { describe, expect, it } from "vitest";
import { agentServerUrl, installCommand } from "../../src/features/enrollment/install-command";

describe("agentServerUrl", () => {
  it("maps the app hostname to the agent hostname", () => {
    expect(agentServerUrl({ protocol: "https:", host: "app.ctrlsmart.com" })).toBe(
      "https://agent.ctrlsmart.com",
    );
  });

  it("keeps a local origin, where one Worker serves both", () => {
    expect(agentServerUrl({ protocol: "http:", host: "localhost:8787" })).toBe(
      "http://localhost:8787",
    );
  });
});

describe("installCommand", () => {
  it("runs the dev install script with the server URL and token", () => {
    expect(installCommand("https://agent.ctrlsmart.com", "abc")).toBe(
      "powershell -ExecutionPolicy Bypass -File .\\apps\\agent\\scripts\\install-dev.ps1 -ServerUrl https://agent.ctrlsmart.com -EnrollmentToken abc",
    );
  });
});
