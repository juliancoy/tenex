# Tenex Continuation Plan

Date written: 2026-04-29

This repository is the Unity Editor-side Tenex agent. The current branch is `master`, the working tree was clean when this plan was written, and the latest local commit was:

```text
8d853a3 Extract Tenex provider layer
```

## Current State

Completed:

- Initialized this directory as a Git repository.
- Established `Tenex/tenex.cs` as the authoritative product chain.
- Moved patch support into `Tenex/Patching/`.
- Moved old helper tools into `Tenex/Legacy/`.
- Removed standalone menu hooks from legacy helpers so Tenex is the main visible flow.
- Added `README.md`, `REFACTOR_PLAN.md`, `AUTH.md`, `ARCHITECTURE.md`, and `TENEX_GATEWAY.md`.
- Extracted provider logic into `Tenex/Providers/`:
  - `TenexProviderPreset.cs`
  - `TenexProviderCatalog.cs`
  - `TenexChatClient.cs`
  - `TenexModelClient.cs`

Still true:

- `Tenex/tenex.cs` remains the orchestrator.
- Direct provider mode remains available.
- DeepSeek direct mode is configured as `https://api.deepseek.com/chat/completions` with default model `deepseek-chat`.
- Tenex Gateway remains the intended monetized path.

## GitHub Push Blocker

The repo has no remote configured.

Attempting `git push` currently fails with:

```text
fatal: No configured push destination.
```

Also observed:

- `gh` is not installed.
- `GITHUB_TOKEN` is not set.
- `GH_TOKEN` is not set.
- The available GitHub connector can work with existing repositories but did not expose a repo-creation tool in this session.

Tomorrow, create an empty GitHub repository named `tenex`, then run:

```bash
git remote add origin <repo-url>
git push -u origin master
```

## First Checks Tomorrow

Run:

```bash
git status --short --branch
git log --oneline -8
git remote -v
```

Expected before adding a remote:

```text
## master
```

with no changed files listed.

## Next Engineering Step

Proceed with Phase 3 from `REFACTOR_PLAN.md`: extract the context layer and retire the legacy copy tools.

Goal:

Move hierarchy, console, and editor-log context gathering out of `Tenex/tenex.cs` into dedicated Tenex context services while keeping Tenex as the only product flow.

Target files:

```text
Tenex/Context/TenexContextBuilder.cs
Tenex/Context/TenexHierarchyContext.cs
Tenex/Context/TenexConsoleContext.cs
Tenex/Context/TenexEditorLogContext.cs
```

Recommended order:

1. Create `Tenex/Context/`.
2. Extract editor log path/read/filter helpers first because they are duplicated in legacy files.
3. Extract console warning/error reflection helper.
4. Extract hierarchy dumping and root description helpers.
5. Update `Tenex/tenex.cs` to call context services.
6. Keep legacy files compiling until the extracted services are proven.
7. Commit the extraction before deleting any legacy code.

## Review Targets For Phase 3

Search these symbols in `Tenex/tenex.cs`:

```text
BuildContext
ResolveHierarchyRoot
DumpHierarchy
ReadConsoleWarningsAndErrors
ReadEditorLogWarningsAndErrors
GetEditorLogPath
ReadAllLinesShared
ExtractWarningsAndErrors
LooksLikeWarningOrError
LooksLikeNoiseBoundary
```

Legacy files to mine for better implementations:

```text
Tenex/Legacy/CopyConsoleLogs.cs
Tenex/Legacy/CopyEditorLog.cs
Tenex/Legacy/CopyHierarchyTool.cs
Tenex/Legacy/EditorLogViewerWindow.cs
```

## Validation Available In Shell

Run after changes:

```bash
git diff --check
rg -n "\[MenuItem" .
```

Expected menu entries:

```text
Tools/Tenex
GameObject/Set Tenex Root
GameObject/Clear Tenex Root
```

Also run a brace/paren sanity check for edited C# files if Unity is not available.

## Validation Needed In Unity

Open Unity and confirm:

- `Tools > Tenex` opens.
- Provider dropdown still shows all presets.
- DeepSeek preset selects `deepseek-chat`.
- Fetch Models still handles failure gracefully.
- Prompt send still reaches the selected endpoint when credentials are valid.
- Include hierarchy/console/editor-log toggles still affect context.
- Insert patch still opens the internal patch preview path.

## Commit Guidance

Keep commits small:

```text
Extract Tenex context services
Route Tenex through context builder
Remove deprecated legacy context helpers
```

Do not delete legacy files in the same commit as the extraction unless Unity has compiled cleanly.

## Current Commit Stack

```text
8d853a3 Extract Tenex provider layer
ad5ab47 Add Unity metadata for Tenex docs
02ee5b2 Add Tenex auth and architecture docs
f5daf96 Reorganize Tenex editor files
47b6ced Document Tenex editor refactor plan
68ce41b Establish Tenex Unity agent repository
```
