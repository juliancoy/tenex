# Tenex

Tenex is a Unity Editor agent for inspecting scene hierarchy, console output, and Editor logs, then asking an AI model for iterative fixes, patches, or generated C# scripts.

The intended commercial path is a Tenex backend gateway:

1. Unity starts a Supabase PKCE sign-in flow.
2. Supabase returns a user session to the editor.
3. Tenex sends AI requests to a Supabase Edge Function.
4. The Edge Function checks the user's Stripe-backed subscription status.
5. Only active subscribers can reach the upstream AI provider.

Direct provider access is also supported for development, local use, and user-owned API keys.

## Unity Entry Point

Open Tenex from:

```text
Tools > Tenex
```

The current editor implementation lives in:

```text
Tenex/tenex.cs
```

## Package Installation

This repository is structured as a Unity package. Add it from a Git URL in
Unity Package Manager, or place it under a Unity project's `Packages/`
directory as an embedded package.

Tenex is compiled through `Tenex.Editor.asmdef`, which restricts the assembly
to the Unity Editor so `UnityEditor` references do not enter player builds.

Distribution and release notes live in `DISTRIBUTION.md`.

## Provider Modes

Tenex includes OpenAI-compatible chat completion presets for:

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

DeepSeek is available at:

```text
https://api.deepseek.com/chat/completions
```

with the default model:

```text
deepseek-chat
```

The Settings tab can fetch models from providers that expose a compatible `/models` endpoint. If that fails, Tenex keeps reasonable built-in model defaults.

## Monetization Boundary

For production monetization, prefer the `Tenex Gateway` preset over direct API keys. The Unity editor should send a Supabase access token to the gateway, not an upstream provider secret.

Recommended gateway responsibilities:

- Validate the Supabase JWT.
- Resolve the authenticated user.
- Check subscription or entitlement state mirrored from Stripe.
- Enforce usage limits by plan.
- Forward allowed requests to the configured AI provider.
- Return normalized chat completion responses.
- Refuse requests from expired, missing, or canceled subscriptions.

Direct API mode intentionally bypasses this monetization boundary and should be treated as a developer/user-owned-key mode.

## Supabase And Stripe Notes

Use Supabase Auth with PKCE for desktop/editor authentication. Stripe should report subscription changes through webhooks, and those webhooks should update entitlement tables in Supabase.

Suggested entitlement table shape:

```sql
create table public.tenex_entitlements (
  user_id uuid primary key references auth.users(id) on delete cascade,
  stripe_customer_id text,
  stripe_subscription_id text,
  status text not null,
  plan text,
  current_period_end timestamptz,
  updated_at timestamptz not null default now()
);
```

The Edge Function can gate AI access by requiring a status such as `active` or `trialing`.
