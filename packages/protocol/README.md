# @ctrlsmart/protocol

The wire contract between agent, server and viewer: the envelope, one zod schema per message type, and `parseMessage()`, which applies the protocol rules (unknown type → ignore, invalid → `error`/`invalid_message`).

`fixtures/` holds one canonical JSON example per message type. The TypeScript tests here and the C# tests in `apps/agent/tests/CtrlSmart.Agent.Protocol.Tests` both read them, which is what keeps the hand-written C# records in sync.

The human-readable catalog and the checklist for changing a message are in [docs/protocol.md](../../docs/protocol.md).

| Command | What |
|---|---|
| `pnpm test` | Every fixture parses; every type has a fixture; invalid input is rejected |
| `pnpm typecheck` | `tsc --noEmit` |

There is no build step: the server and web packages import the TypeScript source directly.
