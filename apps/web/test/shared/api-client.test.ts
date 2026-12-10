import { afterEach, describe, expect, it, vi } from "vitest";
import { z } from "zod";
import { apiRequest, apiRequestNoContent } from "../../src/shared/api/api-client";
import { ApiError } from "../../src/shared/api/api-error";

const okSchema = z.object({ ok: z.boolean() });

function stubFetch(response: Response | Error) {
  const fetchMock = vi.fn(async () => {
    if (response instanceof Error) {
      throw response;
    }
    return response;
  });
  vi.stubGlobal("fetch", fetchMock);
  return fetchMock;
}

describe("apiRequest", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("returns the validated body", async () => {
    stubFetch(Response.json({ ok: true }));

    await expect(apiRequest("/api/x", okSchema)).resolves.toEqual({ ok: true });
  });

  it("sends JSON bodies with the content type", async () => {
    const fetchMock = stubFetch(Response.json({ ok: true }));

    await apiRequest("/api/x", okSchema, { method: "POST", body: { a: 1 } });

    expect(fetchMock).toHaveBeenCalledWith(
      "/api/x",
      expect.objectContaining({
        method: "POST",
        body: '{"a":1}',
        headers: { "Content-Type": "application/json" },
      }),
    );
  });

  it("turns the server's error body into an ApiError with its code", async () => {
    stubFetch(
      Response.json(
        { error: { code: "device_offline", message: "The device is offline." } },
        { status: 409 },
      ),
    );

    await expect(apiRequest("/api/x", okSchema)).rejects.toMatchObject({
      status: 409,
      code: "device_offline",
      message: "The device is offline.",
    });
  });

  it("rejects a response that does not match the contract", async () => {
    stubFetch(Response.json({ ok: "yes" }));

    await expect(apiRequest("/api/x", okSchema)).rejects.toMatchObject({
      code: "invalid_response",
    });
  });

  it("reports an expired sign-in and network failures clearly", async () => {
    stubFetch(new Response(null, { status: 401 }));
    await expect(apiRequestNoContent("/api/x")).rejects.toMatchObject({ code: "unauthorized" });

    stubFetch(new TypeError("Failed to fetch"));
    await expect(apiRequestNoContent("/api/x")).rejects.toBeInstanceOf(ApiError);
  });
});
