import { describe, expect, it } from "vitest";
import { verifyAccessJwt } from "../../src/auth/access-jwt";
import { encodeUtf8Base64Url, toBase64Url } from "../../src/lib/crypto";

const TEAM_DOMAIN = "example.cloudflareaccess.com";
const AUDIENCE = "test-audience-tag";
const NOW_MS = 1_800_000_000_000;
const NOW_SEC = NOW_MS / 1000;
const KID = "test-key";

const keyPair = (await crypto.subtle.generateKey(
  {
    name: "RSASSA-PKCS1-v1_5",
    modulusLength: 2048,
    publicExponent: new Uint8Array([1, 0, 1]),
    hash: "SHA-256",
  },
  false,
  ["sign", "verify"],
)) as CryptoKeyPair;

const validClaims = {
  iss: `https://${TEAM_DOMAIN}`,
  aud: [AUDIENCE],
  exp: NOW_SEC + 600,
  nbf: NOW_SEC - 10,
  email: "tech@example.com",
};

async function sign(claims: object, header: object = { alg: "RS256", kid: KID }): Promise<string> {
  const unsigned = `${encodeUtf8Base64Url(JSON.stringify(header))}.${encodeUtf8Base64Url(JSON.stringify(claims))}`;
  const signature = await crypto.subtle.sign(
    "RSASSA-PKCS1-v1_5",
    keyPair.privateKey,
    new TextEncoder().encode(unsigned),
  );
  return `${unsigned}.${toBase64Url(new Uint8Array(signature))}`;
}

function verify(token: string, now: number = NOW_MS) {
  return verifyAccessJwt(token, {
    teamDomain: TEAM_DOMAIN,
    audience: AUDIENCE,
    now,
    keys: async (kid) => (kid === KID ? keyPair.publicKey : undefined),
  });
}

describe("verifyAccessJwt", () => {
  it("accepts a correctly signed token and returns the email", async () => {
    expect(await verify(await sign(validClaims))).toEqual({
      ok: true,
      identity: { email: "tech@example.com" },
    });
  });

  it("accepts a single-string audience", async () => {
    expect(await verify(await sign({ ...validClaims, aud: AUDIENCE }))).toMatchObject({ ok: true });
  });

  it.each([
    ["wrong_issuer", { ...validClaims, iss: "https://evil.cloudflareaccess.com" }],
    ["wrong_audience", { ...validClaims, aud: ["other-app"] }],
    ["expired", { ...validClaims, exp: NOW_SEC - 120 }],
    ["expired", { ...validClaims, nbf: NOW_SEC + 120 }],
  ])("rejects with %s", async (reason, claims) => {
    expect(await verify(await sign(claims))).toEqual({ ok: false, reason });
  });

  it("rejects an unknown signing key", async () => {
    expect(await verify(await sign(validClaims, { alg: "RS256", kid: "rotated-away" }))).toEqual({
      ok: false,
      reason: "unknown_key",
    });
  });

  it("rejects a token whose claims were changed after signing", async () => {
    const [header, , signature] = (await sign(validClaims)).split(".");
    const tampered = encodeUtf8Base64Url(
      JSON.stringify({ ...validClaims, email: "admin@example.com" }),
    );

    expect(await verify(`${header}.${tampered}.${signature}`)).toEqual({
      ok: false,
      reason: "bad_signature",
    });
  });

  it("rejects alg=none and garbage", async () => {
    const none = await sign(validClaims, { alg: "none", kid: KID });

    expect(await verify(none)).toEqual({ ok: false, reason: "malformed" });
    expect(await verify("not-a-jwt")).toEqual({ ok: false, reason: "malformed" });
  });
});
