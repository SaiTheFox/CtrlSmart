import type { IceServer } from "@ctrlsmart/protocol";

/**
 * ICE servers handed to both peers. STUN only until TURN arrives in M5
 * (ADR-0003); Cloudflare's STUN service is free and needs no credentials.
 */
export const ICE_SERVERS: readonly IceServer[] = [{ urls: ["stun:stun.cloudflare.com:3478"] }];
