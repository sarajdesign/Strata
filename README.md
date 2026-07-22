# StudioCLI

Studio is a deterministic design operating system. The current CLI manages local Studio projects only; it does not yet include AI, providers, networking, or Figma integration.

## v0.3.0-alpha

Studio projects are created as folders in the directory where the CLI starts:

```text
ProjectName/
  .studio/
    studio.json
```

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

The active project is displayed in the prompt:

```text
Studio (ProjectName) >
```

Selection menus use zero-based indexes. Interactive commands display `Press Esc to abort.`; pressing Escape cancels the command without making changes.

## v0.4.0-alpha

Studio stores the selected project for the launch directory in `.studio\workspace.json`. The selection is restored automatically when Studio starts again. `select .` and deletion of the active project clear the saved selection.

## Run

```powershell
dotnet build Program.csproj
dotnet run --project Program.csproj
```
