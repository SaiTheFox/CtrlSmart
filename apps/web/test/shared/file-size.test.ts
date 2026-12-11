import { describe, expect, it } from "vitest";
import { formatFileSize } from "../../src/shared/format/file-size";

describe("formatFileSize", () => {
  it("uses the largest binary unit that fits", () => {
    expect(formatFileSize(61_132_800)).toBe("58.3 MiB");
    expect(formatFileSize(12_288)).toBe("12 KiB");
    expect(formatFileSize(512)).toBe("512 B");
  });
});
