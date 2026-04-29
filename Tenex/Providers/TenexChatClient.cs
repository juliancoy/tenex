using UnityEngine;
using UnityEngine.Networking;
using System;
using System.Text;
using System.Threading.Tasks;

public static class TenexChatClient
{
    public static async Task<string> SendChatRequestAsync(
        string endpoint,
        string apiKey,
        string model,
        string userPrompt,
        int timeoutSeconds)
    {
        var requestBody = new TenexChatCompletionsRequest
        {
            model = model,
            temperature = 0.2f,
            messages = new[]
            {
                new TenexChatMessage
                {
                    role = "user",
                    content = userPrompt
                }
            }
        };

        string json = JsonUtility.ToJson(requestBody, false);

        using (var request = new UnityWebRequest(endpoint, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();

            request.SetRequestHeader("Content-Type", "application/json");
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
                    $"HTTP request failed.\nURL: {endpoint}\nStatus: {request.responseCode}\nError: {request.error}\nBody:\n{body}"
                );
            }

            string raw = request.downloadHandler.text;
            string parsedText = TryExtractChatContent(raw);
            return string.IsNullOrWhiteSpace(parsedText) ? raw : parsedText;
        }
    }

    private static string TryExtractChatContent(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return "";

        try
        {
            var parsed = JsonUtility.FromJson<TenexChatCompletionsResponse>(rawJson);
            if (parsed != null &&
                parsed.choices != null &&
                parsed.choices.Length > 0 &&
                parsed.choices[0] != null &&
                parsed.choices[0].message != null)
            {
                return parsed.choices[0].message.content ?? "";
            }
        }
        catch
        {
        }

        return rawJson;
    }

    [Serializable]
    private class TenexChatCompletionsRequest
    {
        public string model;
        public float temperature;
        public TenexChatMessage[] messages;
    }

    [Serializable]
    private class TenexChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    private class TenexChatCompletionsResponse
    {
        public TenexChoice[] choices;
    }

    [Serializable]
    private class TenexChoice
    {
        public TenexChatMessage message;
    }
}
