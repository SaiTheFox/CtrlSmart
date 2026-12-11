import { describe, expect, it } from "vitest";
import { latestInstaller } from "../../src/core/installers/latest-installer";

const UPLOADED_AT = 1_765_000_000_000;

function file(name: string, uploadedAt: number = UPLOADED_AT) {
  return { name, sizeBytes: 61_000_000, uploadedAt };
}

describe("latestInstaller", () => {
  it("is null when nothing is uploaded", () => {
    expect(latestInstaller([])).toBeNull();
  });

  it("picks the highest version, comparing each part as a number", () => {
    const installer = latestInstaller([
      file("CtrlSmart.Agent-0.9.0-x64.msi", UPLOADED_AT + 2),
      file("CtrlSmart.Agent-0.10.0-x64.msi"),
      file("CtrlSmart.Agent-0.2.5-x64.msi", UPLOADED_AT + 1),
    ]);

    expect(installer).toEqual({
      fileName: "CtrlSmart.Agent-0.10.0-x64.msi",
      version: "0.10.0",
      sizeBytes: 61_000_000,
      uploadedAt: UPLOADED_AT,
    });
  });

  it("ignores files that are not named like an agent MSI", () => {
    expect(
      latestInstaller([
        file("CtrlSmart.Agent-9.9.9-x64.msi.tmp"),
        file("notes.txt"),
        file("CtrlSmart.Agent-latest-x64.msi"),
        file("CtrlSmart.Agent-0.1.0-x64.msi"),
      ])?.fileName,
    ).toBe("CtrlSmart.Agent-0.1.0-x64.msi");
  });
});
