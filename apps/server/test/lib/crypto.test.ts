import { describe, expect, it } from "vitest";
import {
  decodeUtf8Base64Url,
  encodeUtf8Base64Url,
  fromBase64Url,
  hmacSha256,
  randomSecret,
  sha256Hex,
  timingSafeEqual,
  toBase64Url,
} from "../../src/lib/crypto";

describe("crypto", () => {
  it("generates distinct url-safe secrets of 32 bytes", () => {
    const first = randomSecret();
    const second = randomSecret();

    expect(first).not.toBe(second);
    expect(first).toMatch(/^[A-Za-z0-9_-]{43}$/);
    expect(fromBase64Url(first)).toHaveLength(32);
  });

  it("hashes with SHA-256 as lowercase hex", async () => {
    expect(await sha256Hex("abc")).toBe(
      "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
    );
  });

  it("computes HMAC-SHA256 (RFC 4231 test case 2)", async () => {
    const mac = await hmacSha256("Jefe", "what do ya want for nothing?");

    expect(Array.from(fromBase64Url(mac), (b) => b.toString(16).padStart(2, "0")).join("")).toBe(
      "5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843",
    );
  });

  it("compares strings for equality regardless of length", () => {
    expect(timingSafeEqual("same", "same")).toBe(true);
    expect(timingSafeEqual("same", "sane")).toBe(false);
    expect(timingSafeEqual("same", "same-but-longer")).toBe(false);
    expect(timingSafeEqual("", "")).toBe(true);
  });

  it("round-trips base64url, including bytes that need + and /", () => {
    const bytes = new Uint8Array([0xfb, 0xff, 0xbf, 0x00, 0x01]);

    expect(toBase64Url(bytes)).toBe("-_-_AAE");
    expect(fromBase64Url(toBase64Url(bytes))).toEqual(bytes);
    expect(decodeUtf8Base64Url(encodeUtf8Base64Url("héllo ✓"))).toBe("héllo ✓");
  });
});
