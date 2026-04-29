# Tenex Architecture

Tenex is a Unity Editor AI agent. Its authoritative chain lives in:

```text
Tenex/tenex.cs
```

Everything else should either support that chain or be phased out.

## Current Layout

```text
Assets/Editor/
  README.md
  AUTH.md
  ARCHITECTURE.md
  TENEX_GATEWAY.md
  REFACTOR_PLAN.md

  Tenex/
    tenex.cs

    Providers/
      TenexProviderPreset.cs
      TenexProviderCatalog.cs
      TenexChatClient.cs
      TenexModelClient.cs

    Patching/
      TenexPatchPreviewWindow.cs

    Legacy/
      CopyConsoleLogs.cs
      CopyEditorLog.cs
      CopyHierarchyTool.cs
      EditorLogViewerWindow.cs
```

## Authoritative Runtime Chain

The main flow is:

```text
Unity Menu
  -> Tools/Tenex
  -> Tenex editor window
  -> context collection
  -> provider or gateway request
  -> agent response parsing
  -> history/memory update
  -> patch preview/apply or script save
```

No alternative helper window should become a parallel product path.

## Core Responsibilities

`Tenex/tenex.cs` currently owns:

- editor window lifecycle
- prompt input
- settings UI
- provider selection
- direct API and gateway endpoint configuration
- model defaults and model fetch
- hierarchy context
- console warning/error context
- editor log context
- iterative agent loop
- response parsing
- patch extraction
- generated script saving
- history persistence
- memory persistence

This file remains authoritative until functionality is extracted into Tenex-named services.

## Provider Boundary

Tenex supports OpenAI-compatible chat completion APIs.

Provider modes:

- Tenex Gateway
- OpenAI
- DeepSeek
- OpenRouter
- Groq
- Together AI
- Fireworks AI
- Mistral
- xAI
- Local Ollama
- Custom

Direct provider mode sends requests from Unity to the configured provider through `TenexChatClient`.

Gateway mode sends requests from Unity to a Supabase Edge Function through the same client shape, and the gateway checks entitlements before calling an upstream provider.

Provider presets and known model defaults live in `TenexProviderCatalog`. Model discovery lives in `TenexModelClient`.

## Auth Boundary

Auth belongs to Tenex Gateway mode.

```text
Unity Editor
  -> Supabase PKCE
  -> Supabase session
  -> Tenex Gateway bearer token
  -> Stripe-backed entitlement check
  -> upstream AI provider
```

Direct provider mode does not use Supabase or Stripe. It uses a provider API key supplied by the user.

## Context Boundary

Context services should be pure extraction layers:

- read hierarchy
- read console warnings/errors
- read Editor.log warnings/errors
- truncate to configured limits
- return structured or plain text context

They should not own:

- menus
- clipboard flows
- AI calls
- auth state
- provider settings
- history
- memory

Legacy helper files exist only as extraction material until their logic is folded into Tenex context services.

## Patch Boundary

Patch application should become a Tenex service:

```text
agent PATCH section
  -> parse
  -> dry-run result
  -> preview
  -> user confirmation
  -> apply with Undo support
```

`Tenex/Patching/TenexPatchPreviewWindow.cs` is currently retained as a support window. It should not be the primary patch workflow. Tenex should eventually call the patch parser and applier directly.

## Persistence Boundary

Current persistence uses `EditorPrefs`.

Expected stores:

- provider settings
- selected model
- auth session
- prompt draft
- root path
- history
- memory
- context options

Future extraction should move persistence into Tenex storage classes so the editor window does not directly know every preference key.

## Target Modules

The long-term target is:

```text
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
    TenexPatchResult.cs
    TenexPatchPreviewWindow.cs

  Storage/
    TenexEditorPrefsStore.cs
    TenexHistoryStore.cs
    TenexMemoryStore.cs
```

## Rules For Future Refactors

1. Keep `Tenex/tenex.cs` as the orchestration authority.
2. Extract services only when Tenex still calls them directly.
3. Do not add standalone primary menu flows.
4. Keep direct API access inside provider settings.
5. Keep subscription enforcement inside gateway mode.
6. Move legacy logic into Tenex services before deleting legacy files.
7. Preserve Unity `.meta` files when moving assets.
8. Prefer behavior-preserving commits before deeper rewrites.

## Current User-Facing Menu Surface

Only these menu entries should exist:

```text
Tools/Tenex
GameObject/Set Tenex Root
GameObject/Clear Tenex Root
```

Any debug-only future menu entries should live under:

```text
Tools/Tenex/Debug/...
```
