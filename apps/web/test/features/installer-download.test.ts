import { describe, expect, it } from "vitest";
import { installerDownloadProblem } from "../../src/features/enrollment/installer-download";

describe("installerDownloadProblem", () => {
  it("ignores the frame's initial blank page", () => {
    expect(installerDownloadProblem("")).toBeNull();
    expect(installerDownloadProblem("  \n")).toBeNull();
  });

  it("shows the server's message for an API error", () => {
    const body = JSON.stringify({
      error: { code: "enrollment_token_invalid", message: "The token is revoked." },
    });

    expect(installerDownloadProblem(body)).toBe("The token is revoked.");
  });

  it("says the session expired when the frame ended up on another origin", () => {
    expect(installerDownloadProblem(null)).toMatch(/session has expired/);
  });

  it("falls back to a generic message for anything else", () => {
    expect(installerDownloadProblem("<h1>Bad gateway</h1>")).toBe(
      "The installer could not be downloaded.",
    );
    expect(installerDownloadProblem('{"unexpected":true}')).toBe(
      "The installer could not be downloaded.",
    );
  });
});
