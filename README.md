# StudioCLI

Studio is a deterministic design operating system. The CLI manages local Studio projects and provides Figma integration for design-to-code translation.

## v0.5.0-alpha

Studio now includes a WebSocket relay server for connecting to a Figma plugin. The relay receives Figma design data and provides a design context processor that converts Figma node trees into a token-efficient, deduplicated format suitable for code generation.

### Commands

| Command | Description |
| --- | --- |
| `init` | Creates a project folder and its Studio configuration. |
| `select` | Selects a project from the available projects. |
| `select .` | Returns to the original workspace directory. |
| `config` | Displays the selected project's configuration. |
| `config name` | Renames the selected project and its folder. |
| `config target` | Changes the selected project's target. |
| `view <projectName>` | Displays information for the named project. |
| `view` | Prompts to select a project, then displays its information. |
| `delete` | Deletes a selected project after confirmation and exact-name verification. |
| `figma` | Manages the Figma relay server. |
| `figma start` | Starts the WebSocket relay on port 3055. |
| `figma stop` | Stops the relay. |
| `figma restart` | Restarts the relay. |

The active project is displayed in the prompt:

```text
Studio (ProjectName) >
```

### Figma Integration Architecture

The Figma integration follows the same architecture as [Figwright](https://github.com/awdr74100/figwright):

```
Studio CLI  ───  WebSocket Relay (port 3055)  ───  Figma Plugin (figma-plugin/)
```

#### Server side (`src/Figma/`)

| File | Purpose |
|------|---------|
| `FigmaRelayServer.cs` | WebSocket server that Figma plugin instances connect to. |
| `FigmaSessionManager.cs` | Tracks plugin sessions with activity-based routing. |
| `FigmaProtocol.cs` | Message envelope format (JSON-based request/response/error/event protocol). |
| `FigmaToolRegistry.cs` | Registers tool handlers and dispatches incoming requests. |
| `FigmaHandlers.cs` | Read tool handlers: ping, get_selection, get_document, get_node, get_metadata, get_design_context, get_styles, get_variable_defs, get_local_components. |
| `FigmaTypes.cs` | All serialized Figma data types (nodes, paints, effects, auto-layout, variables, styles, components). |
| `DesignContext.cs` | Token-efficient design tree processor with style deduplication, content-hash refs, and three detail levels. |
| `FigmaEngine.cs` | Ties all components together. |

#### Plugin side (`figma-plugin/`)

| File | Purpose |
|------|---------|
| `manifest.json` | Figma plugin manifest (import in Figma desktop: Menu → Plugins → Development → Import plugin from manifest...). |
| `dist/index.html` | Plugin UI (vanilla JS WebSocket client, connects to relay, forwards tool calls to sandbox). |
| `dist/code.js` | Plugin sandbox (runs inside Figma, dispatches tool calls to Figma API handlers). |

**Setup:**
1. Run `figma start` in StudioCLI to start the relay.
2. In Figma desktop: **Menu → Plugins → Development → Import plugin from manifest…** and select `figma-plugin/manifest.json`.
3. Open the StudioCLI plugin in Figma (**Plugins → Development → StudioCLI**).

## v0.4.0-alpha

Studio stores the selected project for the launch directory in `.studio\workspace.json`. The selection is restored automatically when Studio starts again. `select .` and deletion of the active project clear the saved selection.

## v0.3.0-alpha

Studio projects are created as folders in the directory where the Studio starts:

```text
ProjectName/
  .studio/
    studio.json
```

Selection menus use zero-based indexes. Interactive commands display `Press Esc to abort.`; pressing Escape cancels the command without making changes.

## Run

```powershell
dotnet build Program.csproj
dotnet run --project Program.csproj
```
