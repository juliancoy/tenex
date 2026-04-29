# Tenex Gateway Contract

This is the production contract for monetized AI access.

## Request

Unity sends chat completion requests to a Supabase Edge Function:

```http
POST /functions/v1/tenex-chat
Authorization: Bearer <supabase_access_token>
Content-Type: application/json
```

Body:

```json
{
  "model": "gpt-4.1-mini",
  "temperature": 0.2,
  "messages": [
    {
      "role": "user",
      "content": "Inspect this Unity hierarchy..."
    }
  ]
}
```

## Gate

The Edge Function should:

1. Verify the Supabase user from the bearer token.
2. Read the user's Tenex entitlement.
3. Allow `active` or `trialing` subscriptions.
4. Reject missing, canceled, unpaid, expired, or over-limit accounts.
5. Forward allowed requests to the selected upstream provider.

## Response

Return an OpenAI-compatible chat completion response so the Unity client can parse all providers the same way:

```json
{
  "choices": [
    {
      "message": {
        "role": "assistant",
        "content": "SUMMARY:\n..."
      }
    }
  ]
}
```

## Direct Mode

Direct provider mode remains available in Tenex for development and user-owned API keys. It should not be used when subscription enforcement is required.

