# StudioCLI Implementation Guide

This document is the authoritative implementation procedure for future work in this repository. Follow it exactly unless a later user request explicitly overrides a rule.

## 1. Current Baseline

The repository is at release `v0.4.0-alpha`.

Implemented scope:

- Deterministic .NET 9 console CLI.
- Local Studio project creation and management.
- Multiple projects under one launch directory.
- Session selection plus persistent workspace selection.
- No AI, providers, networking, Figma, MCP, or translation engine.

Do not add a dependency, package, service, abstraction, or feature that is not explicitly required by the active milestone.

## 2. Technology and Non-Negotiable Rules

| Area | Requirement |
| --- | --- |
| Language | C# |
| Target framework | .NET 9 (`net9.0`) |
| Packages | None unless an explicit milestone requires one |
| Console | Native `Console` API only |
| Command contract | Every command implements `ICommand` |
| Command classes | One command per class in `src/commands/` |
| Program.cs | Register commands, initialize startup state, render prompt, read input, dispatch commands, and run the loop only |
| Implementation style | Small, deterministic, manually verifiable changes only |

Do not move command-specific behavior into `Program.cs`. Do not introduce AI-related code before an explicitly authorized AI milestone.

## 3. Repository Layout

```text
StudioCLI/
  src/
    commands/
      ConfigCommand.cs
      DeleteCommand.cs
      ExitCommand.cs
      HelpCommand.cs
      InitCommand.cs
      PreviewCommand.cs
      SelectCommand.cs
      TranslateCommand.cs
      ViewCommand.cs
    ConsoleInput.cs
    ICommand.cs
    Program.cs
    ProjectWorkspace.cs
  Program.csproj
  README.md
  ROADMAP.md
  IMPLEMENTATION_GUIDE.md
```

`StatusCommand.cs` does not exist and must not be restored unless a later milestone explicitly requires it.

## 4. Command Contract and Dispatcher

Every command implements:

```csharp
public interface ICommand
{
    string Name { get; }

    bool Execute(string[] args);
}
```

Return values:

- `true`: continue the CLI loop.
- `false`: terminate the CLI loop. Only `exit` currently returns `false`.

`Program.cs` stores commands in a case-insensitive dictionary. User input is trimmed and split on spaces. The first token is the command name. Remaining tokens are arguments. Commands that accept a project name with spaces must reconstruct it with `string.Join(' ', args)`.

Unknown commands must print exactly:

```text
Unknown command '<command>'. Type "help" to view commands.
```

## 5. Workspace and Project Storage Model

### 5.1 Root directory

`ProjectWorkspace.RootDirectory` is the current directory when Studio starts. It must never change for the lifetime of that Studio process.

All projects are direct child directories of this root. Do not discover projects recursively.

### 5.2 Project directory

Every Studio project has this exact shape:

```text
<RootDirectory>/
  <ProjectName>/
    .studio/
      studio.json
```

The exact JSON shape is:

```json
{
  "projectName": "Sample1",
  "target": "React"
}
```

Recognized targets are exactly:

| Index | Target |
| --- | --- |
| `0` | `React` |
| `1` | `Framer` |
| `2` | `Webflow` |

### 5.3 Workspace directory

The root directory can contain workspace metadata:

```text
<RootDirectory>/
  .studio/
    workspace.json
```

The exact JSON shape is:

```json
{
  "selectedProject": "Sample1"
}
```

When no project is active, the exact JSON shape is:

```json
{
  "selectedProject": null
}
```

The root `.studio` directory is workspace metadata, not a project. It must never be returned by project discovery.

## 6. Selected Project State

`ProjectWorkspace` owns all selected-project state.

| State | Meaning |
| --- | --- |
| `SelectedProjectName` is `null` | No active project; current directory is `RootDirectory` |
| `SelectedProjectDirectory` is `null` | No active project |
| Both values present | Active project; current directory is that project directory |

Only these operations may alter selected-project state:

1. `init` creates a project and selects it.
2. `select` selects an existing project.
3. `select .` clears selection.
4. `config name` selects the renamed project after moving its folder.
5. `delete` clears selection before deleting the selected project folder.
6. Startup restoration selects the saved project only if it still exists.

Every explicit selection must write `workspace.json`. Every deselection must write `selectedProject: null`.

Startup restoration must not write `workspace.json` when the saved project is valid. If the file is missing, malformed, has no usable `selectedProject`, or names a project that no longer exists, start with no project selected and persist `selectedProject: null` when clearing stale selection.

## 7. Startup and Prompt Behavior

Startup order in `Program.Main` is fixed:

1. Set `Console.Title` to `Studio`.
2. Call `ProjectWorkspace.RestoreSelection()`.
3. Print:

   ```text
   Studio > Type "help" to view commands.
   ```

4. Enter the command loop.

Prompt rules:

| Selected project | Prompt |
| --- | --- |
| None | `Studio > ` |
| `Sample1` | `Studio (Sample1) > ` |

The prompt must always reflect the current `ProjectWorkspace.SelectedProjectName`.

Blank command input must not print another prompt. Repeated Enter presses leave the existing prompt active until the user types a non-empty command. `ConsoleInput.ReadCommandLine()` owns this behavior; do not replace it with `Console.ReadLine()` in `Program.cs`.

## 8. Interactive Input and Cancellation

`ConsoleInput.ReadLineOrAbort()` is the only input method for an interactive command prompt.

Rules:

1. Every command flow that asks for a value or selection must display exactly `Press Esc to abort.` before the first interactive input in that flow.
2. Pressing Escape prints exactly `Command aborted.` and returns to the main prompt.
3. Escape must make no persistent changes.
4. If a flow has multiple prompts, Escape must abort at every prompt.
5. For redirected input used in automation, the helper may use `Console.ReadLine()` because Escape is unavailable there.
6. Do not use `Console.ReadLine()` directly in interactive commands.

The interactive flows that require cancellation are:

- `init`: project name and target choice.
- `select`: project choice.
- `view` with no argument: project choice.
- `config target`: target choice.
- `config name`: replacement name.
- `delete`: project choice, yes/no confirmation, and exact-name confirmation.

## 9. Current Command Specification

### help

Prints the available command names in this order:

```text
help
init
select
translate
config
preview
view
delete
exit
```

### init

Procedure:

1. Print `Press Esc to abort.`.
2. Prompt `Project Name > `.
3. Reject an empty name with `Project name is required.`.
4. Build `<RootDirectory>/<ProjectName>`.
5. If that directory already exists, print `A folder with this project name already exists.` and do not create or select anything.
6. Show the target menu using indexes `0`, `1`, and `2`.
7. Create `<ProjectDirectory>/.studio/studio.json` with `projectName` and `target`.
8. Select the new project and persist the workspace selection.
9. Print `Studio project initialized.`.

### select

`select` without arguments:

1. Discover direct-child project folders containing `.studio/studio.json`.
2. If no projects exist, print:

   ```text
   No Studio projects found.
   Run "init" first.
   ```

3. Otherwise show:

   ```text
   Available Studio Projects
   -------------------------
   0 <FirstProject>
   1 <SecondProject>
   Press Esc to abort.
   Project >
   ```

4. Accept only a valid zero-based integer index.
5. Select that project, switch the current directory to its project folder, and persist its name in `workspace.json`.

`select .`:

1. Clear in-memory selection.
2. Set current directory to `RootDirectory`.
3. Persist `selectedProject: null`.
4. Do not show a menu.

### config

Requires an active project. If none is selected, print:

```text
No project selected.
Run "select" first.
```

`config` without arguments prints:

```text
Project Configuration
---------------------
Name   : <ProjectName>
Target : <Target>
```

`config target`:

1. Print `Press Esc to abort.`.
2. Print the current target and the zero-based target menu.
3. Accept only `0`, `1`, or `2`.
4. Replace only the `target` value in `studio.json`; retain `projectName`.
5. Print `Configuration updated.`.

`config name`:

1. Print `Press Esc to abort.`.
2. Prompt for a non-empty replacement name.
3. Reject a sibling directory collision with `A folder with this project name already exists.`.
4. Update `studio.json` with the replacement `projectName` and unchanged `target`.
5. Move the project folder to the replacement name under the same root directory.
6. Select the renamed folder and persist the replacement name in `workspace.json`.
7. Print `Configuration updated.`.

### view

`view <projectName>`:

1. Reconstruct the name from all arguments joined by spaces.
2. Find a project by its `projectName`, case-insensitively.
3. Do not change the active selection.
4. Print:

   ```text
   Studio Project
   --------------
   Name      : <ProjectName>
   Target    : <Target>
   Directory : <AbsoluteProjectDirectory>
   Config    : .studio\studio.json
   ```

5. If absent, print:

   ```text
   Project '<ProjectName>' not found.
   Use "select" to choose an available project.
   ```

`view` without arguments must invoke the same project-selection menu as `select`. A successful menu selection becomes the active selection, then `view` prints that project.

### delete

Procedure:

1. Invoke the standard project selector. This selection becomes active.
2. Print `Press Esc to abort.`.
3. Prompt exactly:

   ```text
   Delete project '<ProjectName>'? (y/N) >
   ```

4. Continue only for `y` or `Y`. Any other answer prints `Deletion cancelled.`.
5. Prompt exactly:

   ```text
   Type "<ProjectName>" to confirm >
   ```

6. Continue only when the typed text exactly equals the project name, including case. Otherwise print `Deletion cancelled.`.
7. Clear the workspace selection before deleting the directory.
8. Recursively delete only the selected project directory.
9. Print `Project deleted.`.

Do not delete the root workspace directory or any path that was not returned by project discovery.

### translate and preview

These remain placeholders. Do not add implementation until their roadmap milestone explicitly authorizes it.

### exit

Terminates the CLI immediately by returning `false`.

## 10. Implementation Procedure for Every Future Milestone

Complete these steps in order.

1. Read the latest user milestone specification completely.
2. Compare every requested behavior against this guide and the current source files.
3. List the exact commands, storage files, and existing components affected.
4. Do not implement unspecified behavior. If a required data shape, command syntax, or destructive operation remains materially ambiguous, request clarification before writing code.
5. Reuse existing helpers when they exactly match the need:
   - `ProjectWorkspace` for project discovery, active selection, current-directory changes, and workspace persistence.
   - `ConsoleInput` for interactive command input and Escape cancellation.
6. Add a new source file only when the behavior cannot belong to an existing command or helper without violating the one-command-per-class rule or mixing responsibilities.
7. Update `README.md` when user-visible behavior changes.
8. Update `ROADMAP.md` to record only the completed active milestone behavior.
9. Build using:

   ```powershell
   dotnet build Program.csproj
   ```

10. Run the CLI from a temporary directory whenever testing creates, renames, or deletes projects. Do not use the repository root as test data.
11. Verify all new behavior plus relevant existing behavior manually.
12. Check `git status --short` before staging. Do not stage unrelated user changes.
13. Commit, tag, and push only when the user explicitly asks for the release workflow or the milestone specification explicitly includes those Git actions.

## 11. Required Verification Patterns

### Build

```powershell
dotnet build Program.csproj
```

Expected result:

```text
Build succeeded.
0 Warning(s)
0 Error(s)
```

### Run from an isolated workspace

1. Create an empty temporary directory.
2. Start Studio with that temporary directory as the current directory.
3. Use `init` to create test projects.
4. Test new behavior.
5. Inspect the exact generated JSON files.
6. Do not commit temporary test directories.

### Persistent workspace verification

For changes that affect selection persistence, run this exact scenario:

1. Start Studio in an empty temporary root.
2. Create `Sample1` and `Sample2`.
3. Run `select`, choose `Sample2` with index `1`, then exit.
4. Restart Studio in the same root.
5. Verify the first prompt is `Studio (Sample2) >`.
6. Run `select .`, exit, and restart.
7. Verify the first prompt is `Studio >`.
8. Select `Sample2`, run `delete`, choose `Sample2`, answer `y`, and type `Sample2` exactly.
9. Verify `Sample2` no longer exists, `workspace.json` contains `"selectedProject": null`, and a restart shows `Studio >`.

### Cancellation verification

For every new interactive flow:

1. Start the command.
2. Press Escape at the first prompt.
3. Verify `Command aborted.` appears.
4. Verify no file, directory, selected-project state, or workspace configuration changed.
5. Repeat at each later prompt in the same command if that command has multiple prompts.

## 12. Documentation and Release Procedure

When a milestone is complete and release actions are authorized:

1. Ensure `README.md` documents all user-visible commands and storage changes.
2. Ensure `ROADMAP.md` accurately lists completed features under the release version.
3. Build successfully.
4. Review changes with:

   ```powershell
   git status --short
   git diff --check
   ```

5. Stage only intended files, or use `git add .` only when the user explicitly authorizes all current repository changes.
6. Create the requested commit.
7. Create the requested tag.
8. Push the branch and tag.
9. Confirm the worktree is clean.

Standard release commands when explicitly requested:

```powershell
git add .
git commit -m "<requested commit message>"
git tag <requested version>
git push
git push origin <requested version>
git status --short
```

## 13. Future Milestones

The next roadmap entries are only placeholders:

- `v0.5.0`: Figma connection.
- `v0.6.0`: First component translation.

Do not infer their implementation. Require a detailed milestone specification that defines command syntax, required files, data formats, failure messages, verification cases, and release version before changing the codebase.
