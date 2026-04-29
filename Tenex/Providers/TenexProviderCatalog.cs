using System;
using System.Collections.Generic;

public static class TenexProviderCatalog
{
    public static readonly TenexProviderPreset[] Presets =
    {
        new TenexProviderPreset("Tenex Gateway", "https://YOUR_SUPABASE_PROJECT.functions.supabase.co/tenex-chat", "tenex-gated-default", true),
        new TenexProviderPreset("OpenAI", "https://api.openai.com/v1/chat/completions", "gpt-4.1-mini", true),
        new TenexProviderPreset("DeepSeek", "https://api.deepseek.com/chat/completions", "deepseek-chat", true),
        new TenexProviderPreset("OpenRouter", "https://openrouter.ai/api/v1/chat/completions", "openai/gpt-4.1-mini", true),
        new TenexProviderPreset("Groq", "https://api.groq.com/openai/v1/chat/completions", "llama-3.3-70b-versatile", true),
        new TenexProviderPreset("Together AI", "https://api.together.xyz/v1/chat/completions", "meta-llama/Llama-3.3-70B-Instruct-Turbo", true),
        new TenexProviderPreset("Fireworks AI", "https://api.fireworks.ai/inference/v1/chat/completions", "accounts/fireworks/models/llama-v3p1-70b-instruct", true),
        new TenexProviderPreset("Mistral", "https://api.mistral.ai/v1/chat/completions", "mistral-large-latest", true),
        new TenexProviderPreset("xAI", "https://api.x.ai/v1/chat/completions", "grok-3-mini", true),
        new TenexProviderPreset("Local Ollama", "http://localhost:11434/v1/chat/completions", "llama3.1", false),
        new TenexProviderPreset("Custom", "", "", true)
    };

    public static void AddKnownModels(TenexProviderPreset preset, List<string> models)
    {
        if (preset == null)
            return;

        AddModel(models, preset.DefaultModel);

        switch (preset.Name)
        {
            case "OpenAI":
                AddModel(models, "gpt-4.1-mini");
                AddModel(models, "gpt-4.1");
                AddModel(models, "gpt-4o-mini");
                AddModel(models, "gpt-4o");
                break;
            case "DeepSeek":
                AddModel(models, "deepseek-chat");
                AddModel(models, "deepseek-reasoner");
                break;
            case "OpenRouter":
                AddModel(models, "openai/gpt-4.1-mini");
                AddModel(models, "anthropic/claude-3.5-sonnet");
                AddModel(models, "deepseek/deepseek-chat");
                break;
            case "Groq":
                AddModel(models, "llama-3.3-70b-versatile");
                AddModel(models, "llama-3.1-8b-instant");
                AddModel(models, "deepseek-r1-distill-llama-70b");
                break;
            case "Together AI":
                AddModel(models, "meta-llama/Llama-3.3-70B-Instruct-Turbo");
                AddModel(models, "meta-llama/Meta-Llama-3.1-8B-Instruct-Turbo");
                AddModel(models, "deepseek-ai/DeepSeek-V3");
                break;
            case "Fireworks AI":
                AddModel(models, "accounts/fireworks/models/llama-v3p1-70b-instruct");
                AddModel(models, "accounts/fireworks/models/deepseek-v3");
                break;
            case "Mistral":
                AddModel(models, "mistral-large-latest");
                AddModel(models, "mistral-small-latest");
                AddModel(models, "codestral-latest");
                break;
            case "xAI":
                AddModel(models, "grok-3-mini");
                AddModel(models, "grok-3");
                AddModel(models, "grok-2-latest");
                break;
            case "Local Ollama":
                AddModel(models, "llama3.1");
                AddModel(models, "llama3.2");
                AddModel(models, "qwen2.5-coder");
                break;
            case "Tenex Gateway":
                AddModel(models, "tenex-gated-default");
                AddModel(models, "gpt-4.1-mini");
                AddModel(models, "deepseek-chat");
                break;
        }
    }

    public static bool RequiresAuthorizationHeader(TenexProviderPreset preset, string endpoint)
    {
        if (preset != null && !preset.RequiresAuthorization)
            return false;

        return !IsLikelyLocalEndpoint(endpoint);
    }

    public static bool IsLikelyLocalEndpoint(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        return url.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0 ||
               url.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static void AddModel(List<string> models, string modelName)
    {
        if (!string.IsNullOrWhiteSpace(modelName) && !models.Contains(modelName))
            models.Add(modelName);
    }
}
