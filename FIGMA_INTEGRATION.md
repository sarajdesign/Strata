# StudioCLI Figma Integration — Architecture Reference

This document captures the understanding distilled from studying the [Figwright](https://github.com/awdr74100/figwright) repository (v0.3.0) and the grafted C# implementation in StudioCLI. It serves as context for future development.

---

## Overview

Figwright is an open-source, bidirectional Figma MCP server. It connects an MCP client (Claude Code, Cursor, etc.) to a Figma plugin via a local WebSocket relay, providing 112 tools for reading designs and writing back to the canvas.

StudioCLI's Figma layer adapts this architecture into a .NET 9 C# implementation, focusing first on the **receiving/server side** — the WebSocket relay, protocol handling, tool dispatching, and design context processing.

---

## Key Architectural Decisions (from Figwright)

### 1. Two-Half Architecture

```
MCP Client / CLI  ←──→  WebSocket Relay (port 3055)  ←──→  Figma Plugin
```

- **Server half** (what's implemented now): Runs in StudioCLI as a WebSocket server. Listens for plugin connections, receives tool requests, dispatches them to handlers, returns results.
- **Client half** (next phase): A Figma plugin (Vue 3 + Figma Plugin API sandbox) that connects to the relay and performs actual Figma API calls.

### 2. Provider-First Codegen

Rather than a fixed compiler pipeline, the tools surface faithful design context and let the LLM generate code matching the user's actual stack (framework + styling system). The `get_design_context` tool is the primary codegen entry point.

### 3. Three Detail Levels

| Level | Content | Use Case |
|-------|---------|----------|
| `minimal` | id, name, type | Tree scanning, section plans |
| `compact` | + position, size, visibility | Fast overviews |
| `full` | + styling, layout, text, segments, component props, bound vars, dedup refs | Code generation |

### 4. Design Context Deduplication

- **Style dedup**: Inline fills/strokes/effects are replaced with content-hash references (SHA256 prefix like `fill_AB12CD`) in a `globalVars.styles` table.
- **Component dedup**: Repeated INSTANCE nodes of the same main component emit only `mainComponentId` and `componentProperties` on subsequent occurrences.
- **Budgets**: 1500-node bail (plugin-side), 100K-char budget (server-side). Beyond that, a `sectionPlan` is returned instead.

### 5. Wire Protocol (JSON over WebSocket)

Every message is an `Envelope` with fields:
- `v` — protocol version (`"0.1.0"`)
- `id` — unique message ID
- `ts` — Unix epoch ms
- `sessionId` — plugin session identifier
- `kind` — `req` | `res` | `err` | `evt`
- `method` — RPC method name (for req/evt)
- `params` / `result` / `error` — payload (JSON)

Protocol flow:
1. Plugin connects → sends `$hello` handshake (`clientType: "plugin"`, `protocolVersion`)
2. Server responds with `HelloResult` (`serverVersion`, `sessionResumed`)
3. Server sends `RequestEnvelope` envelopes for tool calls
4. Plugin responds with `ResponseEnvelope` or `ErrorEnvelope`
5. Plugin sends `$activity` events on user interaction (selection/page change)
6. Server sends `$ping` heartbeats every 15s; 2 missed = timeout

---

## Implemented C# Files (src/Figma/)

| File | Purpose | Lines | Status |
|------|---------|-------|--------|
| `FigmaProtocol.cs` | Envelope types, protocol constants, error codes, JSON codec | ~180 | Complete |
| `FigmaTypes.cs` | SerializedNode, paints, effects, auto-layout, variables, styles, components, all result types | ~350 | Complete |
| `DesignContext.cs` | DesignContextNode, three detail levels, style dedup, content hashing, metrics | ~220 | Complete |
| `FigmaSessionManager.cs` | Session creation, activity tracking, stale cleanup, active session routing | ~100 | Complete |
| `FigmaRelayServer.cs` | WebSocket server (HttpListener), connection accept, receive loop, message dispatch | ~240 | Complete |
| `FigmaToolRegistry.cs` | Tool handler interface, registration, dispatch, pending response tracking | ~85 | Complete |
| `FigmaHandlers.cs` | 9 read tool handler stubs (ping, get_selection, get_document, get_node, get_metadata, get_design_context, get_styles, get_variable_defs, get_local_components) | ~140 | Stubs |
| `FigmaEngine.cs` | Ties everything together, registers default tools, Start/Stop lifecycle | ~50 | Complete |

### commands/FigmaCommand.cs

CLI command `figma [start|stop|restart]` that manages the relay lifecycle.

---

## What the Stubs Return

The read tool handlers currently return empty/placeholder results. They become functional when the Figma plugin side is built and connected. The flow then works:

```
1. Plugin connects → SessionManager creates session
2. StudioCLI calls get_selection → ToolRegistry dispatches → RelayServer sends envelope → Plugin handles → Plugin sends response envelope → ToolRegistry resolves pending → Result returned
```

---

## Next Phase: Client Side (Figma Plugin)

Based on Figwright's plugin architecture, the Figma plugin needs:

1. **Sandbox** (`code.ts`): Runs inside Figma, performs actual `figma.*` API calls. Handlers map tool names to Figma API operations.
2. **UI** (Vue 3): WebSocket client that connects to the relay, receives tool call envelopes, forwards to sandbox via `postMessage`, sends results back.
3. **Dispatcher**: Routes `PluginBridgeMessage` tool calls to registered sandbox handlers.
4. **Handlers Registry**: Maps each tool name (e.g., `get_selection`) to a function that calls the corresponding Figma API and serializes the result.

### Plugin Message Bridge (Internal)

```
RelayClient (UI)  ──postMessage──>  Sandbox (code.ts)
                                     │
                                     ▼
                                  Dispatcher
                                     │
                                     ▼
                                  Handler → figma.* API
```

Messages use `PluginBridgeMessage` format (not Envelope) for the internal UI↔sandbox channel, tagged with `@figwright/bridge`.

### Key Plugin Files to Create

| File | Purpose |
|------|---------|
| `src/code.ts` | Figma plugin entry, UI management, context events |
| `src/dispatcher.ts` | Routes sandbox messages to handlers |
| `src/handlers/registry.ts` | Maps tool names → sandbox handler functions |
| `src/handlers/read.ts` | Read handler implementations (get_selection, etc.) |
| `src/handlers/write.ts` | Write handler implementations (create_frame, etc.) |
| `ui/index.html` + `ui/src/` | Vue 3 UI (RelayClient, connection status, activity log) |
| `manifest.json` | Figma plugin manifest |

---

## Design Context Node Serialization (from get_design_context)

The `get_design_context` tool is the primary codegen entry point. Flow:

1. Plugin walks the node tree from the selection root, respecting depth limit
2. Each node is serialized to a `SerializedNode` (full Figma data)
3. Server receives the raw tree via relay → calls `DesignContextProcessor.BuildDesignContext()`
4. Processor:
   - Converts to `DesignContextNode` (strips unnecessary fields at minimal/compact detail)
   - Deduplicates paints: simplifies SOLID colors to hex, content-hashes paint arrays → `fill_XXXX`
   - Deduplicates effects similarly → `effect_XXXX`
   - Deduplicates instances (marks subsequent instances with `deduped: true`)
   - Limits children when `maxDepth` is exceeded (marks `truncated: true`)
5. Returns `GetDesignContextResult` with nodes, globalVars, metrics

---

## Token Mapping (future)

Figwright implements three "join" mappings for provider-first codegen:

| Map | Purpose | Match Method |
|-----|---------|-------------|
| `component_map` | Figma components → code components | Dice similarity name matching + variant props |
| `token_map` | Figma variables/styles → project design tokens | Scale-aware name + color value matching |
| `icon_map` | Figma icons → project .svg files | Near-exact name matching (0.85 Dice floor) |

These are pure matching functions that would be implemented as Studio commands or internal services, scanning the project's source files (AST-based for components, CSS-parsed for tokens, filesystem for SVGs).

---

## Codegen Prompts (future)

Figwright's `figma_to_code` prompt is a 6-step workflow:
1. `get_design_context` — layout tree with tokens, dedup, component properties
2. `component_map` — Figma components grouped to code components
3. `token_map` — Figma variables joined to project tokens
4. Export assets (`save_image_fills`, `get_screenshot`, `icon_map`)
5. Responsive by default — ground breakpoints from sibling frames
6. Verify visually — render, screenshot, diff against Figma

The `code_to_figma` prompt is the reverse 6-step workflow for building Figma designs from code.
