/**
 * Small wrappers over Web Crypto (available in Workers and Node). Secrets are
 * compared in constant time and only their SHA-256 hashes are ever stored.
 */

const encoder = new TextEncoder();

/** Bytes of entropy in generated secrets (device secrets, enrollment tokens). */
export const SECRET_BYTES = 32;

/** A random secret, base64url-encoded without padding. */
export function randomSecret(byteLength: number = SECRET_BYTES): string {
  return toBase64Url(crypto.getRandomValues(new Uint8Array(byteLength)));
}

/** Lowercase hex SHA-256 of a UTF-8 string. */
export async function sha256Hex(value: string): Promise<string> {
  const digest = await crypto.subtle.digest("SHA-256", encoder.encode(value));
  return Array.from(new Uint8Array(digest), (byte) => byte.toString(16).padStart(2, "0")).join("");
}

/** HMAC-SHA256 of `message` under `key`, base64url-encoded. */
export async function hmacSha256(key: string, message: string): Promise<string> {
  const cryptoKey = await crypto.subtle.importKey(
    "raw",
    encoder.encode(key),
    { name: "HMAC", hash: "SHA-256" },
    false,
    ["sign"],
  );
  return toBase64Url(
    new Uint8Array(await crypto.subtle.sign("HMAC", cryptoKey, encoder.encode(message))),
  );
}

/**
 * Compares two strings without returning early on the first difference, so the
 * time taken does not reveal how much of a secret an attacker guessed right.
 */
export function timingSafeEqual(a: string, b: string): boolean {
  const left = encoder.encode(a);
  const right = encoder.encode(b);
  let difference = left.length ^ right.length;
  const length = Math.max(left.length, right.length);
  for (let index = 0; index < length; index++) {
    difference |= (left[index] ?? 0) ^ (right[index] ?? 0);
  }
  return difference === 0;
}

export function toBase64Url(bytes: Uint8Array): string {
  let binary = "";
  for (const byte of bytes) {
    binary += String.fromCharCode(byte);
  }
  return btoa(binary).replaceAll("+", "-").replaceAll("/", "_").replace(/=+$/, "");
}

/** Decodes base64url (with or without padding). Throws on invalid input. */
export function fromBase64Url(value: string): Uint8Array {
  const base64 = value.replaceAll("-", "+").replaceAll("_", "/");
  const binary = atob(base64 + "=".repeat((4 - (base64.length % 4)) % 4));
  return Uint8Array.from(binary, (char) => char.charCodeAt(0));
}

export function encodeUtf8Base64Url(value: string): string {
  return toBase64Url(encoder.encode(value));
}

export function decodeUtf8Base64Url(value: string): string {
  return new TextDecoder().decode(fromBase64Url(value));
}
