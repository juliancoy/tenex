using UnityEngine;
using UnityEditor;
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;

public class EditorLogViewerWindow : EditorWindow
{
    private string statusMessage = "Ready.";
    private string logPath = "";
    private string extractedText = "";
    private Vector2 scroll;

    // Legacy debug window retained temporarily while Tenex owns the primary log flow.
    public static void ShowWindow()
    {
        var window = GetWindow<EditorLogViewerWindow>("Editor Log Viewer");
        window.minSize = new Vector2(700, 500);
        window.Refresh();
        window.Show();
    }

    private void OnEnable()
    {
        Refresh();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Editor Log Warnings & Errors", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Status", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(statusMessage, EditorStyles.wordWrappedLabel, GUILayout.Height(36));

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Editor.log Path", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(logPath) ? "<not found>" : logPath, EditorStyles.textField, GUILayout.Height(36));
        }

        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Refresh / Reload", GUILayout.Height(32)))
            {
                Refresh();
            }

            GUI.enabled = !string.IsNullOrEmpty(logPath) && File.Exists(logPath);
            if (GUILayout.Button("Open Log File Location", GUILayout.Height(32)))
            {
                RevealLogFile();
            }

            GUI.enabled = !string.IsNullOrEmpty(extractedText);
            if (GUILayout.Button("Copy Extracted Text", GUILayout.Height(32)))
            {
                EditorGUIUtility.systemCopyBuffer = extractedText;
                EditorUtility.DisplayDialog("Copied", "Warnings/errors were copied to the clipboard.", "OK");
            }
            GUI.enabled = true;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Extracted Output", EditorStyles.boldLabel);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(extractedText ?? "", GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void Refresh()
    {
        try
        {
            logPath = GetEditorLogPath();

            if (string.IsNullOrEmpty(logPath))
            {
                statusMessage = "Could not determine the Editor.log path for this platform.";
                extractedText = "";
                Repaint();
                EditorUtility.DisplayDialog("Editor Log Viewer", statusMessage, "OK");
                return;
            }

            if (!File.Exists(logPath))
            {
                statusMessage = "Editor.log path was determined, but the file does not exist.";
                extractedText = "";
                Repaint();
                EditorUtility.DisplayDialog("Editor Log Viewer", statusMessage + "\n\n" + logPath, "OK");
                return;
            }

            string[] lines = ReadAllLinesShared(logPath);
            extractedText = ExtractWarningsAndErrors(lines);

            if (string.IsNullOrWhiteSpace(extractedText))
            {
                extractedText = "No warnings or errors found in Editor.log.";
            }

            statusMessage = $"Loaded {lines.Length} lines from Editor.log successfully.";
            Repaint();
        }
        catch (Exception ex)
        {
            statusMessage = "Failed to read Editor.log.";
            extractedText = ex.ToString();
            Repaint();
            EditorUtility.DisplayDialog("Editor Log Viewer Error", ex.ToString(), "OK");
        }
    }

    private static string[] ReadAllLinesShared(string path)
    {
        var lines = new List<string>();

        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
        {
            while (!reader.EndOfStream)
            {
                lines.Add(reader.ReadLine());
            }
        }

        return lines.ToArray();
    }

    private void RevealLogFile()
    {
        try
        {
            if (!string.IsNullOrEmpty(logPath) && File.Exists(logPath))
            {
                EditorUtility.RevealInFinder(logPath);
            }
            else
            {
                EditorUtility.DisplayDialog("Editor Log Viewer", "Editor.log was not found.", "OK");
            }
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("Editor Log Viewer Error", ex.ToString(), "OK");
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

        string linuxHome = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
        return Path.Combine(linuxHome, ".config", "unity3d", "Editor.log");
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

        foreach (var block in blocks)
            sb.Append(block);

        return sb.ToString().Trim();
    }

    private static bool LooksLikeWarningOrError(string line) 
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        return
            line.IndexOf("warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
            line.IndexOf(" error ", StringComparison.OrdinalIgnoreCase) >= 0 ||
            line.StartsWith("error", StringComparison.OrdinalIgnoreCase) ||
            line.IndexOf("Exception:", StringComparison.Ordinal) >= 0 ||
            line.IndexOf("NullReferenceException", StringComparison.Ordinal) >= 0 ||
            line.IndexOf("MissingReferenceException", StringComparison.Ordinal) >= 0 ||
            line.IndexOf("ArgumentException", StringComparison.Ordinal) >= 0 ||
            line.IndexOf("InvalidOperationException", StringComparison.Ordinal) >= 0 ||
            line.IndexOf("Assertion failed", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool LooksLikeNoiseBoundary(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return false;

        return
            line.StartsWith("Initialize engine version", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("GfxDevice:", StringComparison.OrdinalIgnoreCase) ||
            line.StartsWith("Uploading Crash Report", StringComparison.OrdinalIgnoreCase);
    }
}
