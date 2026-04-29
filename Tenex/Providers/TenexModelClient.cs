using UnityEngine;
using UnityEngine.Networking;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

public static class TenexModelClient
{
    public static async Task<List<string>> FetchAvailableModelsAsync(
        string chatEndpoint,
        string apiKey,
        int timeoutSeconds)
    {
        string modelsEndpoint = BuildModelsEndpoint(chatEndpoint);
        if (string.IsNullOrWhiteSpace(modelsEndpoint))
            return new List<string>();

        using (var request = UnityWebRequest.Get(modelsEndpoint))
        {
            if (!string.IsNullOrWhiteSpace(apiKey))
                request.SetRequestHeader("Authorization", "Bearer " + apiKey);

            request.timeout = Mathf.Max(5, timeoutSeconds);

            var op = request.SendWebRequest();
            while (!op.isDone)
                await Task.Yield();

#if UNITY_2020_1_OR_NEWER
            bool failed = request.result != UnityWebRequest.Result.Success;
#else
            bool failed = request.isHttpError || request.isNetworkError;
#endif

            if (failed)
            {
                string body = request.downloadHandler != null ? request.downloadHandler.text : "";
                throw new Exception(
                    $"Model fetch failed.\nURL: {modelsEndpoint}\nStatus: {request.responseCode}\nError: {request.error}\nBody:\n{body}"
                );
            }

            string raw = request.downloadHandler != null ? request.downloadHandler.text : "";
            return ParseModelsResponse(raw);
        }
    }

    public static string BuildModelsEndpoint(string chatEndpoint)
    {
        if (string.IsNullOrWhiteSpace(chatEndpoint))
            return "";

        string trimmed = chatEndpoint.Trim().TrimEnd('/');
        if (trimmed.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            return trimmed.Substring(0, trimmed.Length - "/chat/completions".Length) + "/models";

        if (trimmed.EndsWith("/completions", StringComparison.OrdinalIgnoreCase))
            return trimmed.Substring(0, trimmed.Length - "/completions".Length) + "/models";

        if (trimmed.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        return trimmed + "/models";
    }

    private static List<string> ParseModelsResponse(string rawJson)
    {
        var models = new List<string>();
        if (string.IsNullOrWhiteSpace(rawJson))
            return models;

        try
        {
            var parsed = JsonUtility.FromJson<TenexModelsResponse>(rawJson);
            if (parsed != null && parsed.data != null)
            {
                foreach (var item in parsed.data)
                {
                    if (item != null)
                        TenexProviderCatalog.AddModel(models, item.id);
                }
            }
        }
        catch
        {
        }

        models.Sort(StringComparer.OrdinalIgnoreCase);
        return models;
    }

    [Serializable]
    private class TenexModelsResponse
    {
        public TenexModelInfo[] data;
    }

    [Serializable]
    private class TenexModelInfo
    {
        public string id;
    }
}
