import { DurableObject } from "cloudflare:workers";
import {
  HEARTBEAT_PING,
  HEARTBEAT_PONG,
  MESSAGE_TYPES,
  type Message,
  PROTOCOL_ERROR_CODES,
  type SessionEndReason,
  technicianSchema,
} from "@ctrlsmart/protocol";
import { HUB_HEADERS, HUB_PATHS, type SocketAttachment } from "../core/hub/internal-api";
import {
  HEARTBEAT_INTERVAL_SEC,
  isAgentStale,
  lastHeardAt,
  PRESENCE_CHECK_INTERVAL_MS,
} from "../core/presence/presence";
import { ICE_SERVERS } from "../core/sessions/ice-servers";
import {
  type ActiveSession,
  acceptSession,
  decideViewerAttach,
  endReasonColumn,
  type SessionOutcome,
  setControl,
  startSession,
} from "../core/sessions/session-state";
import { TICKET_TTL_MS } from "../core/sessions/tickets";
import { decideRelay } from "../core/signaling/relay";
import { AUDIT_ACTIONS, agentActor, auditRepo, SYSTEM_ACTOR } from "../db/audit-repo";
import { devicesRepo } from "../db/devices-repo";
import { remoteSessionsRepo } from "../db/remote-sessions-repo";
import type { Env } from "../env";
import { systemClock } from "../lib/clock";
import { createLogger } from "../lib/logger";
import { createEnvelope, type ParsedFrame, parseFrame } from "./frames";

const log = createLogger("device-hub");

const AGENT_TAG = "agent";
const VIEWER_TAG = "viewer";
const ACTIVE_SESSION_KEY = "activeSession";
const USED_TICKET_PREFIX = "usedTicket:";

/** Application close codes (4000–4999 are reserved for applications). */
const CLOSE_CODES = { normal: 1000, unsupportedData: 1003, replaced: 4000, stale: 4001 } as const;

/**
 * One instance per device (`idFromName(deviceId)`). Holds the agent's WebSocket,
 * tracks presence and relays signaling between the agent and one viewer
 * (brief §7.3). A thin shell: what to do is decided in `core/`; this class owns
 * sockets, storage, alarms and the D1 writes that follow.
 */
export class DeviceHub extends DurableObject<Env> {
  constructor(ctx: DurableObjectState, env: Env) {
    super(ctx, env);
    // Heartbeats are answered by the runtime without waking this object (brief §3.1).
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair(HEARTBEAT_PING, HEARTBEAT_PONG));
  }

  override async fetch(request: Request): Promise<Response> {
    const path = new URL(request.url).pathname;
    const deviceId = request.headers.get(HUB_HEADERS.deviceId);
    if (deviceId === null) {
      return new Response("Missing device id", { status: 400 });
    }
    if (path === HUB_PATHS.agentConnect) {
      return this.acceptAgent(deviceId);
    }
    if (path === HUB_PATHS.viewerConnect) {
      return this.acceptViewer(request, deviceId);
    }
    return new Response("Not found", { status: 404 });
  }

  override async webSocketMessage(ws: WebSocket, data: string | ArrayBuffer): Promise<void> {
    const attachment = ws.deserializeAttachment() as SocketAttachment;
    if (typeof data !== "string") {
      ws.close(CLOSE_CODES.unsupportedData, "Text frames only");
      return;
    }
    const frame = parseFrame(data);
    await this.handleFrame(ws, attachment, frame);
  }

  override async webSocketClose(ws: WebSocket, code: number): Promise<void> {
    await this.onSocketGone(ws, code);
  }

  override async webSocketError(ws: WebSocket): Promise<void> {
    await this.onSocketGone(ws, CLOSE_CODES.normal);
  }

  /** Presence check (brief §3.1): disconnect an agent whose heartbeats stopped. */
  override async alarm(): Promise<void> {
    const now = systemClock();
    for (const ws of this.ctx.getWebSockets(AGENT_TAG)) {
      const attachment = ws.deserializeAttachment() as SocketAttachment;
      if (attachment.role !== "agent") {
        continue;
      }
      const heartbeat = this.ctx.getWebSocketAutoResponseTimestamp(ws)?.getTime() ?? null;
      if (isAgentStale(lastHeardAt(attachment.connectedAt, heartbeat), now)) {
        log.info("Agent stale; disconnecting", { deviceId: attachment.deviceId });
        closeQuietly(ws, CLOSE_CODES.stale, "No heartbeat");
        // A dead peer never completes the close handshake, so do the bookkeeping now.
        await this.onAgentGone(attachment.deviceId, ws);
      }
    }
    if (this.ctx.getWebSockets(AGENT_TAG).some((ws) => ws.readyState === WebSocket.OPEN)) {
      await this.ctx.storage.setAlarm(now + PRESENCE_CHECK_INTERVAL_MS);
    }
  }

  private async acceptAgent(deviceId: string): Promise<Response> {
    // A reconnecting agent replaces a half-open old socket.
    for (const old of this.ctx.getWebSockets(AGENT_TAG)) {
      closeQuietly(old, CLOSE_CODES.replaced, "Replaced by a new connection");
    }
    const { client, server } = createSocketPair();
    this.ctx.acceptWebSocket(server, [AGENT_TAG]);
    server.serializeAttachment({
      role: "agent",
      deviceId,
      connectedAt: systemClock(),
    } satisfies SocketAttachment);
    if ((await this.ctx.storage.getAlarm()) === null) {
      await this.ctx.storage.setAlarm(systemClock() + PRESENCE_CHECK_INTERVAL_MS);
    }
    log.info("Agent connected", { deviceId });
    return new Response(null, { status: 101, webSocket: client });
  }

  private async acceptViewer(request: Request, deviceId: string): Promise<Response> {
    const sessionId = request.headers.get(HUB_HEADERS.sessionId);
    const technician = technicianSchema.safeParse(
      JSON.parse(request.headers.get(HUB_HEADERS.technician) ?? "null"),
    );
    if (sessionId === null || !technician.success) {
      return new Response("Missing session identity", { status: 400 });
    }
    if (!(await this.claimTicket(sessionId))) {
      log.warn("Viewer ticket reused", { deviceId, sessionId });
      return Response.json(
        { error: { code: "ticket_used", message: "This session ticket was already used." } },
        { status: 409 },
      );
    }
    const { client, server } = createSocketPair();
    this.ctx.acceptWebSocket(server, [VIEWER_TAG, sessionId]);
    server.serializeAttachment({
      role: "viewer",
      deviceId,
      sessionId,
      technician: technician.data,
    } satisfies SocketAttachment);

    const active = await this.activeSession();
    const agent = this.agentSocket();
    const decision = decideViewerAttach({ active, agentConnected: agent !== undefined });
    if (decision.kind === "reject" || agent === undefined) {
      const reason = decision.kind === "reject" ? decision.reason : "agent_offline";
      send(server, createEnvelope(MESSAGE_TYPES.sessionRejected, { reason }, sessionId));
      closeQuietly(server, CLOSE_CODES.normal, "Session rejected");
      await this.recordEnd(sessionId, { kind: "rejected", reason }, SYSTEM_ACTOR);
      return new Response(null, { status: 101, webSocket: client });
    }
    await this.ctx.storage.put(
      ACTIVE_SESSION_KEY,
      startSession(sessionId, technician.data, systemClock()),
    );
    send(
      agent,
      createEnvelope(
        MESSAGE_TYPES.sessionRequest,
        { technician: technician.data, iceServers: [...ICE_SERVERS] },
        sessionId,
      ),
    );
    log.info("Session requested", { deviceId, sessionId });
    return new Response(null, { status: 101, webSocket: client });
  }

  private async handleFrame(
    ws: WebSocket,
    attachment: SocketAttachment,
    frame: ParsedFrame,
  ): Promise<void> {
    if (frame.kind === "invalid") {
      send(
        ws,
        createEnvelope(MESSAGE_TYPES.error, {
          code: PROTOCOL_ERROR_CODES.invalidMessage,
          message: "Message failed validation.",
          ...(frame.refId === undefined ? {} : { refId: frame.refId }),
        }),
      );
      return;
    }
    if (frame.kind === "unknown_type") {
      log.warn("Unknown message type ignored", { deviceId: attachment.deviceId, type: frame.type });
      return;
    }
    const active = await this.activeSession();
    const decision = decideRelay({
      from: attachment.role,
      message: frame.message,
      active,
      ...(attachment.role === "viewer" ? { viewerSessionId: attachment.sessionId } : {}),
    });
    if (decision.kind === "drop") {
      log.warn("Message dropped", {
        deviceId: attachment.deviceId,
        type: frame.message.type,
        reason: decision.reason,
      });
      return;
    }
    if (decision.kind === "handle") {
      await this.handleAgentMessage(ws, attachment.deviceId, frame.message);
      return;
    }
    const target =
      decision.to === "agent" ? this.agentSocket() : this.viewerSocket(active?.sessionId);
    if (target !== undefined) {
      send(target, frame.raw);
    }
    if (active !== undefined) {
      await this.afterRelay(frame.message, active, attachment);
    }
  }

  private async handleAgentMessage(
    ws: WebSocket,
    deviceId: string,
    message: Message,
  ): Promise<void> {
    if (message.type === MESSAGE_TYPES.agentHello) {
      await devicesRepo(this.env.DB).markOnline(deviceId, message.payload, systemClock());
      send(
        ws,
        createEnvelope(MESSAGE_TYPES.serverWelcome, {
          deviceId,
          serverTime: systemClock(),
          heartbeatIntervalSec: HEARTBEAT_INTERVAL_SEC,
        }),
      );
      log.info("Agent online", { deviceId, agentVersion: message.payload.agentVersion });
      return;
    }
    if (message.type === MESSAGE_TYPES.error) {
      log.warn("Agent reported an error", {
        deviceId,
        code: message.payload.code,
        refId: message.payload.refId,
      });
    }
  }

  /** Session bookkeeping for relayed messages: start, control, rejection and end. */
  private async afterRelay(
    message: Message,
    active: ActiveSession,
    attachment: SocketAttachment,
  ): Promise<void> {
    const actor =
      attachment.role === "agent" ? agentActor(attachment.deviceId) : attachment.technician.email;
    if (message.type === MESSAGE_TYPES.sessionAccepted) {
      await this.ctx.storage.put(ACTIVE_SESSION_KEY, acceptSession(active));
      const now = systemClock();
      await remoteSessionsRepo(this.env.DB).markStarted(active.sessionId, now);
      await auditRepo(this.env.DB).record({
        actor,
        action: AUDIT_ACTIONS.sessionStarted,
        targetType: "remote_session",
        targetId: active.sessionId,
        at: now,
        details: { display: message.payload.display },
      });
    } else if (message.type === MESSAGE_TYPES.sessionControl) {
      await this.recordControl(active.sessionId, message.payload.enabled, actor);
    } else if (message.type === MESSAGE_TYPES.sessionCommand) {
      await auditRepo(this.env.DB).record({
        actor,
        action: AUDIT_ACTIONS.sessionCommandSent,
        targetType: "remote_session",
        targetId: active.sessionId,
        at: systemClock(),
        details: { command: message.payload.command },
      });
    } else if (message.type === MESSAGE_TYPES.sessionRejected) {
      await this.finishSession(active, { kind: "rejected", reason: message.payload.reason }, actor);
    } else if (message.type === MESSAGE_TYPES.sessionEnd) {
      await this.finishSession(active, { kind: "ended", reason: message.payload.reason }, actor);
    }
  }

  /**
   * The audit flag (ADR-0009): the agent enforces control, the server records every change.
   * Awaiting D1 lets the next message in, so a quick on/off could be logged as off/on; other
   * messages wait until this change is written.
   */
  private recordControl(sessionId: string, enabled: boolean, actor: string): Promise<void> {
    return this.ctx.blockConcurrencyWhile(async () => {
      // Re-read inside the block: the session may have changed since this message arrived.
      const current = await this.activeSession();
      if (current?.sessionId === sessionId) {
        await this.ctx.storage.put(ACTIVE_SESSION_KEY, setControl(current, enabled));
      }
      await auditRepo(this.env.DB).record({
        actor,
        action: AUDIT_ACTIONS.sessionControlChanged,
        targetType: "remote_session",
        targetId: sessionId,
        at: systemClock(),
        details: { enabled },
      });
      if (enabled) {
        await remoteSessionsRepo(this.env.DB).markInputEnabled(sessionId);
      }
    });
  }

  private async onSocketGone(ws: WebSocket, code: number): Promise<void> {
    const attachment = ws.deserializeAttachment() as SocketAttachment;
    closeQuietly(ws, code === 1005 || code === 1006 ? CLOSE_CODES.normal : code, "Closing");
    if (attachment.role === "agent") {
      await this.onAgentGone(attachment.deviceId, ws);
      return;
    }
    const active = await this.activeSession();
    if (active?.sessionId === attachment.sessionId) {
      await this.endWithNotice(active, "viewer_closed", "agent", attachment.technician.email);
    }
  }

  private async onAgentGone(deviceId: string, gone: WebSocket): Promise<void> {
    const remaining = this.ctx
      .getWebSockets(AGENT_TAG)
      .filter((ws) => ws !== gone && ws.readyState === WebSocket.OPEN);
    if (remaining.length > 0) {
      return; // replaced by a newer connection; still online
    }
    await devicesRepo(this.env.DB).markOffline(deviceId, systemClock());
    log.info("Agent offline", { deviceId });
    const active = await this.activeSession();
    if (active !== undefined) {
      await this.endWithNotice(active, "agent_closed", "viewer", agentActor(deviceId));
    }
  }

  /** Tells the other side the session ended, then records it. */
  private async endWithNotice(
    active: ActiveSession,
    reason: SessionEndReason,
    notify: "agent" | "viewer",
    actor: string,
  ) {
    const target = notify === "agent" ? this.agentSocket() : this.viewerSocket(active.sessionId);
    if (target !== undefined) {
      send(target, createEnvelope(MESSAGE_TYPES.sessionEnd, { reason }, active.sessionId));
    }
    await this.finishSession(active, { kind: "ended", reason }, actor);
  }

  private async finishSession(
    active: ActiveSession,
    outcome: SessionOutcome,
    actor: string,
  ): Promise<void> {
    await this.ctx.storage.delete(ACTIVE_SESSION_KEY);
    const viewer = this.viewerSocket(active.sessionId);
    if (viewer !== undefined) {
      closeQuietly(viewer, CLOSE_CODES.normal, "Session ended");
    }
    await this.recordEnd(active.sessionId, outcome, actor);
    log.info("Session ended", { sessionId: active.sessionId, outcome: endReasonColumn(outcome) });
  }

  private async recordEnd(
    sessionId: string,
    outcome: SessionOutcome,
    actor: string,
  ): Promise<void> {
    const now = systemClock();
    await remoteSessionsRepo(this.env.DB).markEnded(sessionId, now, endReasonColumn(outcome));
    await auditRepo(this.env.DB).record({
      actor,
      action: AUDIT_ACTIONS.sessionEnded,
      targetType: "remote_session",
      targetId: sessionId,
      at: now,
      details: { reason: endReasonColumn(outcome) },
    });
  }

  /**
   * Marks a session's ticket as used. Returns false if it already was (tickets are
   * single use, ADR-0005). Entries older than a ticket's lifetime are pruned: an
   * expired ticket is refused by the Worker before it gets here.
   */
  private async claimTicket(sessionId: string): Promise<boolean> {
    const key = `${USED_TICKET_PREFIX}${sessionId}`;
    if ((await this.ctx.storage.get<number>(key)) !== undefined) {
      return false;
    }
    const now = systemClock();
    const used = await this.ctx.storage.list<number>({ prefix: USED_TICKET_PREFIX });
    const expired = [...used]
      .filter(([, usedAt]) => now - usedAt > TICKET_TTL_MS)
      .map(([oldKey]) => oldKey);
    if (expired.length > 0) {
      await this.ctx.storage.delete(expired);
    }
    await this.ctx.storage.put(key, now);
    return true;
  }

  private activeSession(): Promise<ActiveSession | undefined> {
    return this.ctx.storage.get<ActiveSession>(ACTIVE_SESSION_KEY);
  }

  private agentSocket(): WebSocket | undefined {
    return this.ctx.getWebSockets(AGENT_TAG).find((ws) => ws.readyState === WebSocket.OPEN);
  }

  private viewerSocket(sessionId: string | undefined): WebSocket | undefined {
    if (sessionId === undefined) {
      return undefined;
    }
    return this.ctx.getWebSockets(sessionId).find((ws) => ws.readyState === WebSocket.OPEN);
  }
}

function createSocketPair(): { client: WebSocket; server: WebSocket } {
  const pair = new WebSocketPair();
  return { client: pair[0], server: pair[1] };
}

function send(ws: WebSocket, frame: string): void {
  try {
    ws.send(frame);
  } catch (error) {
    // The peer went away between the lookup and the send; its close handler cleans up.
    log.warn("Send failed", { error: error instanceof Error ? error.message : String(error) });
  }
}

function closeQuietly(ws: WebSocket, code: number, reason: string): void {
  try {
    ws.close(code, reason);
  } catch {
    // Already closed: nothing left to do.
  }
}
