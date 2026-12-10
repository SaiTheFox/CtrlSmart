import { exports } from "cloudflare:workers";
import type { CreateEnrollmentTokenResponse, EnrollResponse } from "@ctrlsmart/protocol";
import { AGENT_HELLO_PAYLOAD } from "./messages";

const BASE_URL = "http://localhost";

/** Calls the deployed Worker entry, exactly as a browser or agent would. */
export function call(path: string, init?: RequestInit): Promise<Response> {
  return exports.default.fetch(`${BASE_URL}${path}`, init);
}

export function postJson(path: string, body: unknown): Promise<Response> {
  return call(path, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

export async function createEnrollmentToken(
  request: { label?: string; maxUses?: number; expiresInHours?: number } = {},
): Promise<CreateEnrollmentTokenResponse> {
  const response = await postJson("/api/enrollment-tokens", {
    label: "Test token",
    maxUses: 5,
    expiresInHours: 24,
    ...request,
  });
  if (response.status !== 201) {
    throw new Error(`Creating an enrollment token failed with ${response.status}`);
  }
  return response.json();
}

/** Enrolls a new device with a fresh token and returns its credentials. */
export async function enrollDevice(
  hostname: string = AGENT_HELLO_PAYLOAD.hostname,
): Promise<EnrollResponse> {
  const { plaintext } = await createEnrollmentToken();
  const response = await postJson("/agent/v1/enroll", {
    ...AGENT_HELLO_PAYLOAD,
    hostname,
    enrollmentToken: plaintext,
  });
  if (response.status !== 201) {
    throw new Error(`Enrollment failed with ${response.status}`);
  }
  return response.json();
}

export function bearer(device: EnrollResponse): string {
  return `Bearer ${device.deviceId}.${device.deviceSecret}`;
}
