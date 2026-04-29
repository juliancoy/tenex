# Tenex Editor Refactor Plan

This plan reorganizes the current `Assets/Editor` directory around one authoritative product flow: `tenex.cs`.

Tenex should remain the user-facing agent chain. Existing helper windows and copy tools are useful implementation material, but their standalone menu flows should be phased out unless they directly support Tenex.

## Current Files And Weight

### Authoritative

- `Tenex/tenex.cs`
  - Main Unity Editor agent window.
  - Owns prompt, history, memory, provider configuration, hierarchy context, console context, editor log context, AI calls, patch extraction, and generated script handling.
  - This remains the product spine.

### Supporting, Keep But Internalize

- `HierarchyPatchWindow.cs`
  - Applies Tenex-generated hierarchy patches.
  - Keep the patch application engine, but reduce the standalone patch-authoring workflow over time.
  - Target state: Tenex invokes patch preview/apply services directly, with a patch window only as an optional inspector.

- `EditorLogViewerWindow.cs`
  - Duplicates editor log extraction already present in `tenex.cs`.
  - Keep any useful viewing/debug UI temporarily.
  - Target state: shared log extraction service, no competing `Tools/Show Editor Log...` primary flow.

### Phase Out As Standalone Flows

- `CopyConsoleLogs.cs`
  - Duplicates Tenex console warning/error ingestion.
  - Target state: remove standalone menu item, keep extraction logic only if moved into a shared Tenex context service.

- `CopyEditorLog.cs`
  - Duplicates Tenex editor log ingestion and overlaps with `EditorLogViewerWindow.cs`.
  - Target state: remove standalone menu item after shared log extraction is in place.

- `CopyHierarchyTool.cs`
  - Duplicates Tenex hierarchy dumping.
  - Target state: remove standalone menu item or hide behind a Tenex debug/export action.

### Repository Metadata

- `README.md`
  - Keep as product overview.
  - Update whenever the Tenex flow changes.

- `TENEX_GATEWAY.md`
  - Keep as monetized backend contract.
  - Expand when Supabase PKCE and Stripe entitlement implementation lands.

- `.gitignore`
  - Keep at repo root.

- `*.meta`
  - Move with their matching Unity assets whenever files are reorganized.

## Target Folder Layout

```text
Assets/Editor/
  README.md
  TENEX_GATEWAY.md
  REFACTOR_PLAN.md
  .gitignore

  Tenex/
    tenex.cs
    tenex.Settings.cs
    tenex.Agent.cs
    tenex.History.cs

    Auth/
      TenexAuthSession.cs
      TenexPkceFlow.cs

    Providers/
      TenexProviderPreset.cs
      TenexProviderCatalog.cs
      TenexChatClient.cs
      TenexModelClient.cs

    Context/
      TenexContextBuilder.cs
      TenexHierarchyContext.cs
      TenexConsoleContext.cs
      TenexEditorLogContext.cs

    Patching/
      TenexPatchParser.cs
      TenexPatchApplier.cs
      TenexPatchPreviewWindow.cs

    Storage/
      TenexEditorPrefsStore.cs
      TenexHistoryStore.cs
      TenexMemoryStore.cs

    Generated/
      TenexScriptSaver.cs
```

Short-term Unity-safe variant: keep all classes in `Assets/Editor/Tenex/` and preserve `.meta` files through moves. Avoid asmdef work until the code compiles cleanly after extraction.

## Refactor Principles

1. `Tenex/tenex.cs` is the only primary menu entry and authoritative chain.
2. AI request execution must flow through Tenex provider configuration.
3. Subscription gating must flow through the Tenex Gateway preset, not through standalone helper windows.
4. Direct API access remains available, but it is a provider mode inside Tenex, not a parallel product.
5. Extraction helpers should return strings/data; they should not own UI, clipboard, provider state, or persistence.
6. Patch application should be callable by Tenex without requiring users to paste text into another window.
7. Standalone helper menu items should be removed, hidden, or marked debug-only once their logic is consumed by Tenex.

## Phase 1: Rename And Group Without Behavior Changes

Goal: create the folder structure while preserving runtime behavior.

Status: completed initial grouping. `Tenex/tenex.cs` remains the authoritative chain, patch preview code moved under `Tenex/Patching/`, and legacy copy/log/hierarchy helpers moved under `Tenex/Legacy/`. Standalone legacy menu items were removed so the visible Unity menu surface now points users through Tenex.

Steps:

1. Create `Assets/Editor/Tenex/`.
2. Move `tenex.cs` to `Tenex/tenex.cs`.
3. Move `HierarchyPatchWindow.cs` to `Tenex/Patching/TenexPatchPreviewWindow.cs`.
4. Move log and hierarchy helper files to `Tenex/Legacy/`.
5. Move matching `.meta` files with each `.cs` file.
6. Keep class names unchanged during the first move to minimize Unity serialization and compile risk.
7. Update docs to point at the new location.

Acceptance:

- `Tools > Tenex` still opens.
- Existing Tenex prompt, context, provider, history, and patch insertion behavior still works.
- Git diff shows mostly moves, not logic rewrites.

## Phase 2: Extract Provider Layer From Tenex

Goal: keep direct API access and gateway access first-class, but move provider mechanics out of the window.

Status: completed initial extraction. Provider presets, known model defaults, authorization-header rules, chat completion transport, and model discovery now live under `Tenex/Providers/`. `Tenex/tenex.cs` still owns orchestration and settings state.

Extract from `Tenex/tenex.cs`:

- `ProviderPreset`
- provider preset array
- known model defaults
- model fetch endpoint inference
- chat completion request/response DTOs
- `SendChatRequestAsync`
- `FetchAvailableModelsAsync`

New files:

- `Providers/TenexProviderPreset.cs`
- `Providers/TenexProviderCatalog.cs`
- `Providers/TenexChatClient.cs`
- `Providers/TenexModelClient.cs`

Acceptance:

- Tenex still supports Tenex Gateway, OpenAI, DeepSeek, OpenRouter, Groq, Together AI, Fireworks AI, Mistral, xAI, Local Ollama, and Custom.
- DeepSeek still defaults to `https://api.deepseek.com/chat/completions` and `deepseek-chat`.
- Fetch Models still works when the provider exposes a compatible `/models` endpoint.

## Phase 3: Extract Context Layer And Retire Copy Tools

Goal: remove duplicate context gathering flows.

Extract from `Tenex/tenex.cs` and legacy helper files:

- hierarchy dumping
- active root resolution
- console warning/error extraction
- editor log path detection
- editor log warning/error extraction
- shared-file log reading

New files:

- `Context/TenexContextBuilder.cs`
- `Context/TenexHierarchyContext.cs`
- `Context/TenexConsoleContext.cs`
- `Context/TenexEditorLogContext.cs`

Deprecate:

- `CopyConsoleLogs.cs`
- `CopyEditorLog.cs`
- `CopyHierarchyTool.cs`

Migration path:

1. Move any stronger helper implementation into the Tenex context classes.
2. Remove duplicate standalone menu items.
3. Optionally expose clipboard/debug exports from inside Tenex Settings or a Tenex debug foldout.
4. Delete legacy files after one clean compile and manual Tenex context check.

Acceptance:

- Tenex can include hierarchy, console warnings/errors, and Editor.log warnings/errors.
- No separate copy menu item is needed for normal Tenex usage.
- All context extraction is available through Tenex services.

## Phase 4: Extract Patch Engine And Phase Out Paste-Based Patch Flow

Goal: make patch application part of the Tenex chain.

Extract from `HierarchyPatchWindow.cs`:

- patch parsing
- target lookup
- GameObject create/delete
- component add/remove
- assignment parsing
- dry-run/apply result model

New files:

- `Patching/TenexPatchParser.cs`
- `Patching/TenexPatchApplier.cs`
- `Patching/TenexPatchResult.cs`
- `Patching/TenexPatchPreviewWindow.cs`

Tenex flow:

1. Agent produces `PATCH:`.
2. Tenex parses the patch.
3. Tenex shows preview/apply controls in the main history or action area.
4. User applies patch directly from Tenex.
5. Optional preview window can inspect the patch, but no paste is required.

Acceptance:

- `Insert Patch` becomes `Preview Patch` or `Apply Patch`.
- Patch dry-run and apply are callable directly from Tenex.
- Standalone `Tools/Hierarchy Patch Window` is removed or marked debug-only.

## Phase 5: Split Tenex Window Partial Classes

Goal: make the main window readable while keeping it authoritative.

Split `Tenex/tenex.cs` into partial classes while keeping `Tenex/tenex.cs` as the authoritative orchestration file:

- `tenex.cs`
  - class declaration, lifecycle, high-level orchestration
- `tenex.Agent.cs`
  - prompt handling, iterative run, agent step parsing
- `tenex.Settings.cs`
  - provider, context, root, and memory settings UI
- `tenex.History.cs`
  - history UI, bubbles, persistence hooks

Acceptance:

- `Tenex/tenex.cs` remains the only main editor window authority.
- No extracted partial file creates its own competing workflow.
- File names match their responsibility.

## Phase 6: Add Supabase PKCE And Entitlement State

Goal: prepare the monetized production path while preserving direct API mode.

New files:

- `Auth/TenexAuthSession.cs`
- `Auth/TenexPkceFlow.cs`
- `Storage/TenexEditorPrefsStore.cs`

Tenex Gateway flow:

1. User signs in through Supabase PKCE.
2. Tenex stores refresh/session metadata in editor-safe storage.
3. Tenex sends the Supabase access token to the Tenex Gateway endpoint.
4. Gateway enforces Stripe-backed entitlement.
5. Tenex displays subscription status and blocks gated calls when auth is missing.

Acceptance:

- Gateway mode uses Supabase bearer tokens.
- Direct mode uses provider API keys.
- UI clearly distinguishes `Gateway Token` from `Provider API Key`.

## Phase 7: Delete Or Archive Legacy Alternatives

Goal: remove duplicate user paths after Tenex owns the chain.

Delete or archive:

- `Tenex/Legacy/CopyConsoleLogs.cs`
- `Tenex/Legacy/CopyEditorLog.cs`
- `Tenex/Legacy/CopyHierarchyTool.cs`
- legacy standalone menu hooks in `EditorLogViewerWindow.cs`
- legacy standalone menu hooks in `HierarchyPatchWindow.cs`

Keep only if needed:

- debug-only windows under `Tools/Tenex/Debug/...`

Acceptance:

- The Unity menu surface points users to Tenex first.
- No helper flow bypasses Tenex provider/auth/subscription decisions.
- Context, patching, history, and AI request paths all originate from Tenex.

## Suggested Commit Sequence

1. `Move Tenex editor files into product folders`
2. `Extract Tenex provider catalog and chat client`
3. `Extract Tenex context builders`
4. `Route legacy copy tools through Tenex context services`
5. `Extract hierarchy patch parser and applier`
6. `Apply patches directly from Tenex`
7. `Split Tenex window partial classes`
8. `Add Supabase PKCE session scaffolding`
9. `Remove deprecated standalone editor tools`

## Final Definition Of Done

- `Tools > Tenex` is the only primary product entry.
- Direct API and Tenex Gateway modes both work from Tenex settings.
- DeepSeek direct mode remains available with `deepseek-chat`.
- Supabase PKCE and Stripe entitlement gating are represented only through Tenex Gateway mode.
- Helper code is organized by responsibility, not by historical one-off tools.
- Alternative standalone flows are gone, debug-only, or impossible to confuse with the main product.
