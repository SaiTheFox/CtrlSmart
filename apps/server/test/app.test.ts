import { env } from "cloudflare:workers";
import { describe, expect, it } from "vitest";
import { createApp } from "../src/app";
import { AppError, type ErrorBody } from "../src/lib/errors";

describe("app error handling", () => {
  it("answers an unknown API path with the not_found error shape", async () => {
    const response = await createApp().request("/api/does-not-exist", {}, env);

    expect(response.status).toBe(404);
    expect(await response.json()).toEqual<ErrorBody>({
      error: { code: "not_found", message: "No route matches this request." },
    });
  });

  it("maps an AppError to its own status and code", async () => {
    const app = createApp();
    app.get("/api/test-app-error", () => {
      throw new AppError("not_found", 404, "No such thing.");
    });

    const response = await app.request("/api/test-app-error", {}, env);

    expect(response.status).toBe(404);
    expect(await response.json()).toEqual<ErrorBody>({
      error: { code: "not_found", message: "No such thing." },
    });
  });

  it("hides unexpected errors behind internal_error", async () => {
    const app = createApp();
    app.get("/api/test-crash", () => {
      throw new Error("database password is hunter2");
    });

    const response = await app.request("/api/test-crash", {}, env);

    expect(response.status).toBe(500);
    expect(await response.json()).toEqual<ErrorBody>({
      error: { code: "internal_error", message: "Something went wrong." },
    });
  });
});
