import { z } from "zod";
import { decodeUtf8Base64Url, fromBase64Url } from "../lib/crypto";

/**
 * Verifies the Cloudflare Access JWT (`Cf-Access-Jwt-Assertion`) ourselves rather
 * than trusting that Access ran (brief §10): RS256 signature against the team's
 * published keys, issuer, audience and expiry.
 */

const headerSchema = z.object({ alg: z.literal("RS256"), kid: z.string().min(1) });

const claimsSchema = z.object({
  iss: z.string(),
  aud: z.union([z.string(), z.array(z.string())]),
  exp: z.number(),
  nbf: z.number().optional(),
  email: z.string().min(1),
});

export type AccessIdentity = { email: string };

export type AccessJwtFailure =
  | "malformed"
  | "unknown_key"
  | "bad_signature"
  | "wrong_issuer"
  | "wrong_audience"
  | "expired";

/** Looks up a signing key by `kid`. Returns undefined for a key the team does not publish. */
export type AccessKeyLookup = (kid: string) => Promise<CryptoKey | undefined>;

/** Seconds of clock skew tolerated on `exp`/`nbf`. */
const CLOCK_SKEW_SEC = 60;

export async function verifyAccessJwt(
  token: string,
  options: { teamDomain: string; audience: string; now: number; keys: AccessKeyLookup },
): Promise<{ ok: true; identity: AccessIdentity } | { ok: false; reason: AccessJwtFailure }> {
  const parts = token.split(".");
  const [encodedHeader, encodedClaims, encodedSignature] = parts;
  if (
    parts.length !== 3 ||
    encodedHeader === undefined ||
    encodedClaims === undefined ||
    encodedSignature === undefined
  ) {
    return { ok: false, reason: "malformed" };
  }
  const header = parseJson(encodedHeader, headerSchema);
  const claims = parseJson(encodedClaims, claimsSchema);
  if (header === undefined || claims === undefined) {
    return { ok: false, reason: "malformed" };
  }
  const key = await options.keys(header.kid);
  if (key === undefined) {
    return { ok: false, reason: "unknown_key" };
  }
  const signed = new TextEncoder().encode(`${encodedHeader}.${encodedClaims}`);
  const valid = await crypto.subtle.verify(
    "RSASSA-PKCS1-v1_5",
    key,
    fromBase64Url(encodedSignature),
    signed,
  );
  if (!valid) {
    return { ok: false, reason: "bad_signature" };
  }
  return checkClaims(claims, options);
}

function checkClaims(
  claims: z.infer<typeof claimsSchema>,
  options: { teamDomain: string; audience: string; now: number },
): { ok: true; identity: AccessIdentity } | { ok: false; reason: AccessJwtFailure } {
  if (claims.iss !== `https://${options.teamDomain}`) {
    return { ok: false, reason: "wrong_issuer" };
  }
  const audiences = Array.isArray(claims.aud) ? claims.aud : [claims.aud];
  if (!audiences.includes(options.audience)) {
    return { ok: false, reason: "wrong_audience" };
  }
  const nowSec = options.now / 1000;
  if (claims.exp + CLOCK_SKEW_SEC < nowSec || (claims.nbf ?? 0) - CLOCK_SKEW_SEC > nowSec) {
    return { ok: false, reason: "expired" };
  }
  return { ok: true, identity: { email: claims.email } };
}

function parseJson<T>(encoded: string, schema: z.ZodType<T>): T | undefined {
  try {
    const parsed = schema.safeParse(JSON.parse(decodeUtf8Base64Url(encoded)));
    return parsed.success ? parsed.data : undefined;
  } catch {
    // Not base64url or not JSON: a malformed token, reported as such by the caller.
    return undefined;
  }
}
