using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

public static class CopyEditorLog
{
    // Legacy helper retained for extraction into Tenex context services.
    public static void CopyWarningsAndErrors()
    {
        try
        {
            string logPath = GetEditorLogPath();
            if (string.IsNullOrEmpty(logPath) || !File.Exists(logPath))
            {
                Debug.LogError("Could not find Unity Editor log file.");
                return;
            }

            string[] lines = File.ReadAllLines(logPath);
            var output = ExtractWarningsAndErrors(lines);

            EditorGUIUtility.systemCopyBuffer = output;
            Debug.Log("Copied Editor log warnings/errors to clipboard.");
        }
        catch (Exception ex)
        {
            Debug.LogError("CopyEditorLog failed:\n" + ex);
        }
    }

    private static string GetEditorLogPath()
    {
        if (Application.platform == RuntimePlatform.WindowsEditor)
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "Unity", "Editor", "Editor.log");
        }

        if (Application.platform == RuntimePlatform.OSXEditor)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            return Path.Combine(home, "Library", "Logs", "Unity", "Editor.log");
        }

        // Linux
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            return Path.Combine(home, ".config", "unity3d", "Editor.log");
        }
    }

    private static string ExtractWarningsAndErrors(string[] lines)
    {
        var sb = new StringBuilder();
        var blocks = new List<string>();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];

            if (!LooksLikeWarningOrError(line))
                continue;

            var block = new StringBuilder();
            block.AppendLine("--------------------------------------------------");
            block.AppendLine(line);

            int j = i + 1;

            while (j < lines.Length)
            {
                string next = lines[j];

                if (string.IsNullOrWhiteSpace(next))
                {
                    block.AppendLine();
                    j++;
                    break;
                }

                if (LooksLikeWarningOrError(next))
                    break;

                if (LooksLikeNoiseBoundary(next))
                    break;

                block.AppendLine(next);
                j++;
            }

            blocks.Add(block.ToString());
            i = j - 1;
        }

        if (blocks.Count == 0)
            return "No warnings or errors found in Editor.log.";

        foreach (var block in blocks)
            sb.Append(block);

        return sb.ToString();
    }

    private static bool LooksLikeWarningOrError(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        return
            line.Contains(" error ", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("error", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("warning", StringComparison.OrdinalIgnoreCase) ||
            line.Contains("Exception:", StringComparison.Ordinal) ||
            line.Contains("NullReferenceException", StringComparison.Ordinal) ||
            line.Contains("MissingReferenceException", StringComparison.Ordinal) ||
            line.Contains("ArgumentException", StringComparison.Ordinal) ||
            line.Contains("InvalidOperationException", StringComparison.Ordinal) ||
            line.Contains("Assertion failed", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeNoiseBoundary(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        return
            line.StartsWith("Uploading Crash Report", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("Initialize engine version", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("GfxDevice:", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("[", StringComparison.OrdinalIgnoreCase);
    }
}
