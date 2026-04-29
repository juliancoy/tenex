using UnityEngine;
using UnityEditor;
using System;
using System.Text;
using System.Reflection;

public static class CopyConsoleLogs
{
    // Legacy helper retained for extraction into Tenex context services.
    public static void CopyLogs()
    {
        var sb = new StringBuilder();

        var logEntriesType = Type.GetType("UnityEditor.LogEntries, UnityEditor.dll");
        var getCountMethod = logEntriesType.GetMethod("GetCount", BindingFlags.Static | BindingFlags.Public);
        var startGettingEntriesMethod = logEntriesType.GetMethod("StartGettingEntries", BindingFlags.Static | BindingFlags.Public);
        var endGettingEntriesMethod = logEntriesType.GetMethod("EndGettingEntries", BindingFlags.Static | BindingFlags.Public);

        var logEntryType = Type.GetType("UnityEditor.LogEntry, UnityEditor.dll");
        var logEntry = Activator.CreateInstance(logEntryType);

        var getEntryInternalMethod = logEntriesType.GetMethod(
            "GetEntryInternal",
            BindingFlags.Static | BindingFlags.Public
        );

        int count = (int)getCountMethod.Invoke(null, null);

        startGettingEntriesMethod.Invoke(null, null);

        for (int i = 0; i < count; i++)
        {
            getEntryInternalMethod.Invoke(null, new object[] { i, logEntry });

            var condition = logEntryType.GetField("condition").GetValue(logEntry) as string;
            var stacktrace = logEntryType.GetField("stackTrace").GetValue(logEntry) as string;
            var mode = (int)logEntryType.GetField("mode").GetValue(logEntry);

            // mode: 0=log, 1=warning, 2=error
            if (mode == 1 || mode == 2)
            {
                sb.AppendLine("--------------------------------------------------");
                sb.AppendLine(mode == 2 ? "ERROR:" : "WARNING:");
                sb.AppendLine(condition);
                sb.AppendLine(stacktrace);
            }
        }

        endGettingEntriesMethod.Invoke(null, null);

        if (sb.Length == 0)
        {
            sb.AppendLine("No warnings or errors found.");
        }

        EditorGUIUtility.systemCopyBuffer = sb.ToString();

        Debug.Log("Console warnings/errors copied to clipboard!");
    }
}
