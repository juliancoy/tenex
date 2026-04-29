# Tenex Auth

Tenex has two authentication modes:

- Gateway mode: Supabase PKCE sign-in plus Stripe-backed entitlement gating.
- Direct mode: user-owned provider API keys stored locally in Unity editor preferences.

Gateway mode is the monetized production path. Direct mode is for development, local models, and users who intentionally bring their own API key.

## Gateway Auth Model

Tenex should use Supabase Auth with PKCE because Unity Editor is a desktop client and must not embed a client secret.

Flow:

1. Tenex creates a PKCE verifier and challenge.
2. Tenex opens the Supabase hosted auth URL in the user's browser.
3. Supabase redirects back to a configured callback URL.
4. Tenex receives the auth code.
5. Tenex exchanges the code plus verifier for a Supabase session.
6. Tenex stores the access token, refresh token, expiration, and user id in editor-local storage.
7. Tenex sends the Supabase access token to the Tenex Gateway.
8. The gateway validates the user and checks Stripe-backed entitlement state.

The Unity client should never receive Stripe secrets or upstream provider secrets in gateway mode.

## Recommended Callback Options

Use one of these callback strategies:

- Local loopback callback: `http://127.0.0.1:<ephemeral-port>/auth/callback`
- Custom app URI: `tenex://auth/callback`
- Manual code paste fallback for restrictive editor environments

Local loopback is usually the most ergonomic in editor tooling. Custom URI handlers are more polished, but require OS registration.

## Token Storage

Short-term implementation can use `EditorPrefs` with clear key names:

```text
Tenex.Auth.AccessToken
Tenex.Auth.RefreshToken
Tenex.Auth.ExpiresAtUnix
Tenex.Auth.UserId
Tenex.Auth.Email
```

Longer-term implementation should prefer OS-backed secure storage where available.

Rules:

- Never store upstream provider API keys for gateway mode.
- Refresh access tokens before they expire.
- Clear all auth keys on sign out.
- Treat missing, expired, or refresh-failed sessions as signed out.

## Entitlements

Stripe should not be checked directly from Unity. Stripe webhooks should update Supabase entitlement state, and the gateway should read that state.

Suggested table:

```sql
create table public.tenex_entitlements (
  user_id uuid primary key references auth.users(id) on delete cascade,
  stripe_customer_id text,
  stripe_subscription_id text,
  status text not null,
  plan text,
  current_period_end timestamptz,
  usage_limit integer,
  usage_count integer not null default 0,
  updated_at timestamptz not null default now()
);
```

Allowed statuses:

- `active`
- `trialing`

Denied statuses:

- `incomplete`
- `incomplete_expired`
- `past_due`
- `canceled`
- `unpaid`
- missing row

## Gateway Request Auth

Tenex sends the Supabase access token to the gateway:

```http
Authorization: Bearer <supabase_access_token>
```

The gateway must:

1. Verify the JWT with Supabase.
2. Resolve the user id.
3. Read entitlement state.
4. Enforce plan and usage limits.
5. Forward the AI request only after authorization succeeds.

## Direct Provider Mode

Direct mode bypasses Tenex monetization and uses provider credentials directly:

```http
Authorization: Bearer <provider_api_key>
```

Direct mode should be labeled clearly in the UI as user-owned API access. It should not be described as subscribed, gated, or managed by Tenex.

## UI Requirements

Tenex settings should eventually separate:

- Sign in / sign out for gateway mode
- Subscription status for gateway mode
- Provider API key for direct mode
- Active provider mode
- Token refresh or session error state

Avoid one generic `API Key` label once PKCE lands. Gateway mode uses a Supabase session; direct mode uses a provider key.

## Failure Behavior

Gateway mode failures:

- No session: prompt sign-in.
- Expired session: refresh once, then prompt sign-in.
- No entitlement: show subscription required.
- Past due or canceled: show subscription inactive.
- Usage exceeded: show plan limit reached.
- Gateway unavailable: show service unavailable and preserve the prompt/history.

Direct mode failures:

- Missing key: ask for provider API key unless endpoint is local.
- Provider 401/403: report invalid or unauthorized provider key.
- Model unavailable: suggest fetch models or choose a known default.
