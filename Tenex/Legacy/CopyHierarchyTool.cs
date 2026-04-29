using UnityEngine;
using UnityEditor;
using System.Text;

public static class CopyHierarchyTool
{
    // Legacy helper retained for extraction into Tenex context services.
    private static void CopyHierarchyWithPaths()
    {
        if (Selection.activeGameObject == null)
        {
            Debug.LogWarning("No GameObject selected.");
            return;
        }

        var root = Selection.activeGameObject.transform;
        var sb = new StringBuilder();
        DumpTransform(root, root, 0, sb);

        EditorGUIUtility.systemCopyBuffer = sb.ToString();
        Debug.Log("Hierarchy copied to clipboard.");
    }

    private static void DumpTransform(Transform root, Transform current, int depth, StringBuilder sb)
    {
        string indent = new string(' ', depth * 2);
        string path = GetRelativePath(root, current);

        sb.AppendLine($"{indent}{current.name}    [path: {path}]");

        foreach (var comp in current.GetComponents<Component>())
        {
            if (comp == null) continue;
            sb.AppendLine($"{indent}  - {comp.GetType().Name}");
        }

        foreach (Transform child in current)
        {
            DumpTransform(root, child, depth + 1, sb);
        }
    }

    private static string GetRelativePath(Transform root, Transform current)
    {
        if (current == root) return current.name;

        var stack = new System.Collections.Generic.Stack<string>();
        var t = current;
        while (t != null && t != root)
        {
            stack.Push(t.name);
            t = t.parent;
        }
        stack.Push(root.name);

        return string.Join("/", stack.ToArray());
    }
}
