using UnityEngine;
using UnityEditor;
using System;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;

public class HierarchyPatchWindow : EditorWindow
{
    private string patchText =
@"@ laser_cutter
+ GameObject door_handle_cover_hinge

@ laser_cutter/door_handle_cover_hinge
Transform.localPosition = (0,0,0)
Transform.localRotation = (0,0,0,1)
Transform.localScale = (1,1,1)
+ Rigidbody
+ HingeJoint
+ XRGrabInteractable
+ BoxCollider
Rigidbody.useGravity = false
Rigidbody.mass = 1
Rigidbody.isKinematic = false
HingeJoint.anchor = (0,0,0)
HingeJoint.axis = (1,0,0)
HingeJoint.useLimits = true
HingeJoint.limits.min = 0
HingeJoint.limits.max = 110
XRGrabInteractable.movementType = VelocityTracking
XRGrabInteractable.trackRotation = false
XRGrabInteractable.throwOnDetach = false

@ laser_cutter/door_handle_cover_hinge/door_handle_cover
Transform.parent = laser_cutter/door_handle_cover_hinge
";

    private Vector2 patchScroll;
    private Vector2 logScroll;
    private string statusMessage = "Ready.";
    private string resultLog = "";
    private bool dryRun = false;

    // Internal preview window. Tenex remains the primary entry point.
    public static void ShowWindow()
    {
        GetWindow<HierarchyPatchWindow>("Hierarchy Patch");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Hierarchy Patch", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Supported commands:\n" +
            "@ object/path\n" +
            "+ GameObject Name\n" +
            "- GameObject\n" +
            "+ ComponentName\n" +
            "- ComponentName\n" +
            "Component.member = value\n" +
            "Transform.parent = some/path",
            MessageType.Info);

        dryRun = EditorGUILayout.ToggleLeft("Dry Run (preview only)", dryRun);

        patchScroll = EditorGUILayout.BeginScrollView(patchScroll, GUILayout.Height(position.height * 0.45f));
        patchText = EditorGUILayout.TextArea(patchText, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Apply Patch", GUILayout.Height(32)))
            {
                ApplyPatch(patchText, dryRun);
            }

            if (GUILayout.Button("Paste Clipboard", GUILayout.Height(32), GUILayout.Width(140)))
            {
                patchText = EditorGUIUtility.systemCopyBuffer;
                Repaint();
            }

            if (GUILayout.Button("Copy Result Log", GUILayout.Height(32), GUILayout.Width(140)))
            {
                EditorGUIUtility.systemCopyBuffer = resultLog;
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(statusMessage, MessageType.None);

        EditorGUILayout.LabelField("Result Log", EditorStyles.boldLabel);
        logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.ExpandHeight(true));
        EditorGUILayout.TextArea(resultLog ?? "", GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private void ApplyPatch(string text, bool isDryRun)
    {
        var log = new List<string>();
        int applied = 0;
        int failed = 0;
        string currentPath = null;

        try
        {
            var lines = text.Replace("\r\n", "\n").Split('\n');

            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string raw = lines[lineIndex];
                string line = raw.Trim();

                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#"))
                    continue;

                if (line.StartsWith("@"))
                {
                    currentPath = line.Substring(1).Trim();
                    log.Add($"[TARGET] {currentPath}");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(currentPath))
                {
                    log.Add($"[WARN] Line {lineIndex + 1}: no active target for '{line}'");
                    failed++;
                    continue;
                }

                GameObject go = FindByPath(currentPath);
                bool success = false;
                string message = "";

                try
                {
                    if (line.StartsWith("+ GameObject ", StringComparison.OrdinalIgnoreCase))
                    {
                        string childName = line.Substring("+ GameObject ".Length).Trim();
                        success = AddGameObject(currentPath, childName, isDryRun, out message);
                    }
                    else if (line.Equals("- GameObject", StringComparison.OrdinalIgnoreCase))
                    {
                        success = RemoveGameObject(currentPath, isDryRun, out message);
                    }
                    else
                    {
                        if (go == null)
                        {
                            message = $"Target not found: {currentPath}";
                            success = false;
                        }
                        else if (line.StartsWith("+ "))
                        {
                            string componentName = line.Substring(2).Trim();
                            success = AddComponentByName(go, componentName, isDryRun, out message);
                        }
                        else if (line.StartsWith("- "))
                        {
                            string componentName = line.Substring(2).Trim();
                            success = RemoveComponentByName(go, componentName, isDryRun, out message);
                        }
                        else
                        {
                            success = ApplyAssignment(go, line, isDryRun, out message);
                        }
                    }
                }
                catch (Exception ex)
                {
                    success = false;
                    message = ex.Message;
                }

                if (success)
                {
                    applied++;
                    log.Add($"[OK]   Line {lineIndex + 1}: {line} -> {message}");
                }
                else
                {
                    failed++;
                    log.Add($"[FAIL] Line {lineIndex + 1}: {line} -> {message}");
                }
            }

            if (!isDryRun)
            {
                AssetDatabase.SaveAssets();
            }

            statusMessage = isDryRun
                ? $"Dry run complete. {applied} would apply, {failed} failed."
                : $"Patch complete. {applied} applied, {failed} failed.";
        }
        catch (Exception ex)
        {
            statusMessage = "Patch failed: " + ex.Message;
            log.Add("[ERROR] " + ex);
        }

        resultLog = string.Join("\n", log);
        Debug.Log(statusMessage);
        Repaint();
    }

    private static GameObject FindByPath(string path)
    {
        var parts = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return null;

        var root = GameObject.Find(parts[0]);
        if (root == null) return null;

        Transform current = root.transform;
        for (int i = 1; i < parts.Length; i++)
        {
            current = current.Find(parts[i]);
            if (current == null) return null;
        }

        return current.gameObject;
    }

    private static bool AddGameObject(string parentPath, string childName, bool dryRun, out string message)
    {
        GameObject parent = FindByPath(parentPath);
        if (parent == null)
        {
            message = $"Parent not found: {parentPath}";
            return false;
        }

        var existing = parent.transform.Find(childName);
        if (existing != null)
        {
            message = $"GameObject already exists: {parentPath}/{childName}";
            return false;
        }

        if (!dryRun)
        {
            var child = new GameObject(childName);
            Undo.RegisterCreatedObjectUndo(child, "Create GameObject");
            child.transform.SetParent(parent.transform, false);
            EditorUtility.SetDirty(parent);
        }

        message = $"Created GameObject {parentPath}/{childName}";
        return true;
    }

    private static bool RemoveGameObject(string path, bool dryRun, out string message)
    {
        GameObject go = FindByPath(path);
        if (go == null)
        {
            message = $"Target not found: {path}";
            return false;
        }

        if (!dryRun)
        {
            Undo.DestroyObjectImmediate(go);
        }

        message = $"Removed GameObject {path}";
        return true;
    }

    private static bool AddComponentByName(GameObject go, string componentName, bool dryRun, out string message)
    {
        var type = FindComponentType(componentName);
        if (type == null)
        {
            message = $"Unknown component type: {componentName}";
            return false;
        }

        if (!typeof(Component).IsAssignableFrom(type))
        {
            message = $"Type is not a Component: {componentName}";
            return false;
        }

        if (go.GetComponent(type) != null)
        {
            message = $"Component already exists on {GetGameObjectPath(go)}: {componentName}";
            return false;
        }

        if (!dryRun)
        {
            Undo.AddComponent(go, type);
            EditorUtility.SetDirty(go);
        }

        message = $"Added {componentName} to {GetGameObjectPath(go)}";
        return true;
    }

    private static bool RemoveComponentByName(GameObject go, string componentName, bool dryRun, out string message)
    {
        var component = FindComponentByName(go, componentName);
        if (component == null)
        {
            message = $"Component '{componentName}' not found on {GetGameObjectPath(go)}";
            return false;
        }

        if (component is Transform)
        {
            message = "Cannot remove Transform.";
            return false;
        }

        if (!dryRun)
        {
            Undo.DestroyObjectImmediate(component);
            EditorUtility.SetDirty(go);
        }

        message = $"Removed {componentName} from {GetGameObjectPath(go)}";
        return true;
    }

    private static bool ApplyAssignment(GameObject go, string line, bool dryRun, out string message)
    {
        int eq = line.IndexOf('=');
        if (eq < 0)
        {
            message = $"Invalid assignment: {line}";
            return false;
        }

        string lhs = line.Substring(0, eq).Trim();
        string rhs = line.Substring(eq + 1).Trim();

        int dot = lhs.IndexOf('.');
        if (dot < 0)
        {
            message = $"Expected Component.member syntax: {line}";
            return false;
        }

        string componentName = lhs.Substring(0, dot).Trim();
        string memberPath = lhs.Substring(dot + 1).Trim();

        if (componentName.Equals("Transform", StringComparison.OrdinalIgnoreCase) &&
            memberPath.Equals("parent", StringComparison.OrdinalIgnoreCase))
        {
            return ApplyTransformParent(go, rhs, dryRun, out message);
        }

        Component component = componentName.Equals("Transform", StringComparison.OrdinalIgnoreCase)
            ? go.transform
            : FindComponentByName(go, componentName);

        if (component == null)
        {
            message = $"Component '{componentName}' not found on {GetGameObjectPath(go)}";
            return false;
        }

        if (!dryRun)
        {
            Undo.RecordObject(component, $"Patch {componentName}.{memberPath}");
        }

        bool ok = SetMemberPath(component, memberPath, rhs, dryRun, out message);
        if (ok && !dryRun)
        {
            EditorUtility.SetDirty(component);
        }

        return ok;
    }

    private static bool ApplyTransformParent(GameObject go, string rhs, bool dryRun, out string message)
    {
        GameObject newParent = FindByPath(rhs);
        if (newParent == null)
        {
            message = $"Parent target not found: {rhs}";
            return false;
        }

        if (!dryRun)
        {
            Undo.SetTransformParent(go.transform, newParent.transform, "Patch Transform.parent");
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(newParent);
        }

        message = $"Set parent of {GetGameObjectPath(go)} to {rhs}";
        return true;
    }

    private static Component FindComponentByName(GameObject go, string componentName)
    {
        return go.GetComponents<Component>()
            .FirstOrDefault(c => c != null &&
                string.Equals(c.GetType().Name, componentName, StringComparison.OrdinalIgnoreCase));
    }

    private static Type FindComponentType(string componentName)
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();

        foreach (var asm in assemblies)
        {
            Type found = null;
            try
            {
                found = asm.GetTypes().FirstOrDefault(t =>
                    typeof(Component).IsAssignableFrom(t) &&
                    string.Equals(t.Name, componentName, StringComparison.OrdinalIgnoreCase));
            }
            catch (ReflectionTypeLoadException ex)
            {
                found = ex.Types?.FirstOrDefault(t =>
                    t != null &&
                    typeof(Component).IsAssignableFrom(t) &&
                    string.Equals(t.Name, componentName, StringComparison.OrdinalIgnoreCase));
            }

            if (found != null)
                return found;
        }

        return null;
    }

    private static bool SetMemberPath(object target, string memberPath, string rhs, bool dryRun, out string message)
    {
        var segments = memberPath.Split('.');
        var chain = new List<ObjectChainEntry>();

        object current = target;
        Type currentType = current.GetType();

        chain.Add(new ObjectChainEntry { Owner = null, OwnerType = null, MemberName = null, Value = current, ValueType = currentType });

        for (int i = 0; i < segments.Length - 1; i++)
        {
            string seg = segments[i];
            if (!TryGetMemberValue(current, currentType, seg, out object next, out Type nextType))
            {
                message = $"Could not resolve '{seg}' on {currentType.Name}";
                return false;
            }

            chain.Add(new ObjectChainEntry
            {
                Owner = current,
                OwnerType = currentType,
                MemberName = seg,
                Value = next,
                ValueType = nextType
            });

            current = next;
            currentType = nextType;

            if (current == null)
            {
                message = $"Intermediate member '{seg}' is null.";
                return false;
            }
        }

        string finalName = segments[segments.Length - 1];

        if (!TryAssignMember(current, currentType, finalName, rhs, dryRun))
        {
            message = $"Could not assign '{finalName}' on {currentType.Name}";
            return false;
        }

        object childValue = current;

        for (int i = chain.Count - 1; i >= 1; i--)
        {
            var entry = chain[i];
            if (entry.Owner == null || entry.MemberName == null)
                continue;

            if (!TrySetMemberValue(entry.Owner, entry.OwnerType, entry.MemberName, childValue, dryRun))
            {
                message = $"Failed to write back '{entry.MemberName}' on {entry.OwnerType.Name}";
                return false;
            }

            childValue = entry.Owner;
        }

        message = $"Set {memberPath}";
        return true;
    }

    private class ObjectChainEntry
    {
        public object Owner;
        public Type OwnerType;
        public string MemberName;
        public object Value;
        public Type ValueType;
    }

    private static bool TryGetMemberValue(object obj, Type type, string name, out object value, out Type valueType)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        var prop = type.GetProperty(name, flags);
        if (prop != null && prop.CanRead)
        {
            value = prop.GetValue(obj);
            valueType = prop.PropertyType;
            return true;
        }

        var field = type.GetField(name, flags);
        if (field != null)
        {
            value = field.GetValue(obj);
            valueType = field.FieldType;
            return true;
        }

        value = null;
        valueType = null;
        return false;
    }

    private static bool TrySetMemberValue(object obj, Type type, string name, object value, bool dryRun)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        var prop = type.GetProperty(name, flags);
        if (prop != null && prop.CanWrite)
        {
            if (!dryRun) prop.SetValue(obj, value);
            return true;
        }

        var field = type.GetField(name, flags);
        if (field != null)
        {
            if (!dryRun) field.SetValue(obj, value);
            return true;
        }

        return false;
    }

    private static bool TryAssignMember(object obj, Type type, string name, string rhs, bool dryRun)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        var prop = type.GetProperty(name, flags);
        if (prop != null && prop.CanWrite)
        {
            object parsed = ParseValue(rhs, prop.PropertyType);
            if (!dryRun) prop.SetValue(obj, parsed);
            return true;
        }

        var field = type.GetField(name, flags);
        if (field != null)
        {
            object parsed = ParseValue(rhs, field.FieldType);
            if (!dryRun) field.SetValue(obj, parsed);
            return true;
        }

        return false;
    }

    private static object ParseValue(string s, Type targetType)
    {
        s = s.Trim();

        if (targetType == typeof(string))
            return Unquote(s);

        if (targetType == typeof(bool))
            return bool.Parse(s);

        if (targetType == typeof(int))
            return int.Parse(s, CultureInfo.InvariantCulture);

        if (targetType == typeof(float))
            return float.Parse(s, CultureInfo.InvariantCulture);

        if (targetType == typeof(double))
            return double.Parse(s, CultureInfo.InvariantCulture);

        if (targetType == typeof(Vector2))
            return ParseVector2(s);

        if (targetType == typeof(Vector3))
            return ParseVector3(s);

        if (targetType == typeof(Vector4))
            return ParseVector4(s);

        if (targetType == typeof(Quaternion))
            return ParseQuaternion(s);

        if (targetType == typeof(Color))
            return ParseColor(s);

        if (targetType.IsEnum)
            return ParseEnumValue(targetType, s);

        throw new Exception($"Unsupported type: {targetType.Name} for value '{s}'");
    }

    private static object ParseEnumValue(Type enumType, string s)
    {
        s = s.Trim();

        try
        {
            return Enum.Parse(enumType, s, true);
        }
        catch
        {
            foreach (var name in Enum.GetNames(enumType))
            {
                if (string.Equals(name.Replace("_", ""), s.Replace("_", ""), StringComparison.OrdinalIgnoreCase))
                    return Enum.Parse(enumType, name, true);
            }

            throw new Exception($"Could not parse enum {enumType.Name} from '{s}'");
        }
    }

    private static string Unquote(string s)
    {
        if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
            return s.Substring(1, s.Length - 2);
        return s;
    }

    private static float[] ParseTuple(string s, int count)
    {
        s = s.Trim();
        if (!s.StartsWith("(") || !s.EndsWith(")"))
            throw new Exception($"Expected tuple format like (1,2,3), got: {s}");

        var parts = s.Substring(1, s.Length - 2)
            .Split(',')
            .Select(x => float.Parse(x.Trim(), CultureInfo.InvariantCulture))
            .ToArray();

        if (parts.Length != count)
            throw new Exception($"Expected {count} values, got {parts.Length}: {s}");

        return parts;
    }

    private static Vector2 ParseVector2(string s)
    {
        var p = ParseTuple(s, 2);
        return new Vector2(p[0], p[1]);
    }

    private static Vector3 ParseVector3(string s)
    {
        var p = ParseTuple(s, 3);
        return new Vector3(p[0], p[1], p[2]);
    }

    private static Vector4 ParseVector4(string s)
    {
        var p = ParseTuple(s, 4);
        return new Vector4(p[0], p[1], p[2], p[3]);
    }

    private static Quaternion ParseQuaternion(string s)
    {
        var p = ParseTuple(s, 4);
        return new Quaternion(p[0], p[1], p[2], p[3]);
    }

    private static Color ParseColor(string s)
    {
        var p = ParseTuple(s, 4);
        return new Color(p[0], p[1], p[2], p[3]);
    }

    private static string GetGameObjectPath(GameObject go)
    {
        var parts = new List<string>();
        Transform t = go.transform;
        while (t != null)
        {
            parts.Add(t.name);
            t = t.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }
}
