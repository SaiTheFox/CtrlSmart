import type { Message, MessageType } from "@ctrlsmart/protocol";
import { call } from "./worker";

/**
 * A client WebSocket that queues incoming messages so a test can await the next
 * one of a given type.
 */
export class TestSocket {
  private readonly received: Message[] = [];
  private readonly waiters: Array<() => void> = [];
  closed = false;

  constructor(readonly ws: WebSocket) {
    ws.accept();
    ws.addEventListener("message", (event) => {
      this.received.push(JSON.parse(event.data as string) as Message);
      this.notify();
    });
    ws.addEventListener("close", () => {
      this.closed = true;
      this.notify();
    });
  }

  /** Opens a WebSocket to `path`; fails the test if the upgrade is refused. */
  static async open(path: string, headers: Record<string, string> = {}): Promise<TestSocket> {
    const response = await call(path, { headers: { Upgrade: "websocket", ...headers } });
    if (response.webSocket === null) {
      throw new Error(`Upgrade to ${path} refused with ${response.status}`);
    }
    return new TestSocket(response.webSocket);
  }

  send(message: Message | string): void {
    this.ws.send(typeof message === "string" ? message : JSON.stringify(message));
  }

  async next<T extends MessageType>(
    type: T,
    timeoutMs = 2_000,
  ): Promise<Extract<Message, { type: T }>> {
    const deadline = Date.now() + timeoutMs;
    for (;;) {
      const index = this.received.findIndex((message) => message.type === type);
      if (index >= 0) {
        return this.received.splice(index, 1)[0] as Extract<Message, { type: T }>;
      }
      if (Date.now() > deadline) {
        throw new Error(`Timed out waiting for ${type}`);
      }
      await this.waitForActivity(deadline - Date.now());
    }
  }

  async waitForClose(timeoutMs = 2_000): Promise<void> {
    const deadline = Date.now() + timeoutMs;
    while (!this.closed) {
      if (Date.now() > deadline) {
        throw new Error("Timed out waiting for close");
      }
      await this.waitForActivity(deadline - Date.now());
    }
  }

  private waitForActivity(timeoutMs: number): Promise<void> {
    return new Promise((resolve) => {
      const timer = setTimeout(resolve, timeoutMs);
      this.waiters.push(() => {
        clearTimeout(timer);
        resolve();
      });
    });
  }

  private notify(): void {
    for (const waiter of this.waiters.splice(0)) {
      waiter();
    }
  }
}
