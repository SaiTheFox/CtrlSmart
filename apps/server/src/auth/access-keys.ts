import { z } from "zod";
import type { AccessKeyLookup } from "./access-jwt";

/** How long fetched team keys are reused before fetching again. */
const KEYS_CACHE_TTL_MS = 60 * 60 * 1000;

/** Minimum gap between refetches triggered by an unknown `kid`, so junk tokens cannot hammer the endpoint. */
const MIN_REFETCH_INTERVAL_MS = 30 * 1000;

const jwksSchema = z.object({
  keys: z.array(
    z.object({
      kid: z.string(),
      kty: z.literal("RSA"),
      n: z.string(),
      e: z.string(),
      alg: z.string().optional(),
    }),
  ),
});

type CachedKeys = { teamDomain: string; fetchedAt: number; keys: Map<string, CryptoKey> };

let cache: CachedKeys | undefined;

/**
 * Key lookup backed by the team's JWKS endpoint (`/cdn-cgi/access/certs`), cached
 * per isolate. Keys rotate, so an unknown `kid` triggers one rate-limited refetch.
 */
export function accessKeyLookup(
  teamDomain: string,
  now: () => number,
  fetcher: typeof fetch = fetch,
): AccessKeyLookup {
  return async (kid) => {
    const fresh =
      cache !== undefined &&
      cache.teamDomain === teamDomain &&
      now() - cache.fetchedAt < KEYS_CACHE_TTL_MS;
    if (fresh && cache?.keys.has(kid)) {
      return cache.keys.get(kid);
    }
    const mayRefetch =
      !fresh || cache === undefined || now() - cache.fetchedAt >= MIN_REFETCH_INTERVAL_MS;
    if (mayRefetch) {
      cache = { teamDomain, fetchedAt: now(), keys: await fetchKeys(teamDomain, fetcher) };
    }
    return cache?.keys.get(kid);
  };
}

async function fetchKeys(
  teamDomain: string,
  fetcher: typeof fetch,
): Promise<Map<string, CryptoKey>> {
  const response = await fetcher(`https://${teamDomain}/cdn-cgi/access/certs`);
  if (!response.ok) {
    throw new Error(`Access certs request failed with ${response.status}`);
  }
  const jwks = jwksSchema.parse(await response.json());
  const keys = new Map<string, CryptoKey>();
  for (const jwk of jwks.keys) {
    const key = await crypto.subtle.importKey(
      "jwk",
      { kty: jwk.kty, n: jwk.n, e: jwk.e, alg: "RS256", ext: true },
      { name: "RSASSA-PKCS1-v1_5", hash: "SHA-256" },
      false,
      ["verify"],
    );
    keys.set(jwk.kid, key);
  }
  return keys;
}
