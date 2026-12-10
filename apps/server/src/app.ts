import { Hono } from "hono";
import { requestId } from "hono/request-id";
import type { Env } from "./env";
import { AppError, errorBody } from "./lib/errors";
import { createLogger } from "./lib/logger";
import { healthRoutes } from "./routes/health";

const log = createLogger("app");

/** Builds the Hono app: middleware, routes and the uniform error shape. */
export function createApp(): Hono<{ Bindings: Env }> {
  const app = new Hono<{ Bindings: Env }>();

  app.use(requestId());
  app.route("/api", healthRoutes);

  app.notFound((c) => c.json(errorBody("not_found", "No route matches this request."), 404));

  app.onError((error, c) => {
    if (error instanceof AppError) {
      return c.json(errorBody(error.code, error.message), error.httpStatus);
    }
    log.error("Unhandled error", {
      requestId: c.get("requestId"),
      method: c.req.method,
      path: c.req.path,
      error: error.message,
      stack: error.stack,
    });
    return c.json(errorBody("internal_error", "Something went wrong."), 500);
  });

  return app;
}
