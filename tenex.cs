using UnityEngine;
using UnityEditor;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

public class Tenex : EditorWindow
{
    private const string PrefPrefix = "Tenex.";
    private const string PrefApiKey = PrefPrefix + "ApiKey";
    private const string PrefEndpoint = PrefPrefix + "Endpoint";
    private const string PrefModel = PrefPrefix + "Model";
    private const string PrefProviderPreset = PrefPrefix + "ProviderPreset";
    private const string PrefAvailableModels = PrefPrefix + "AvailableModels";
    private const string PrefPrompt = PrefPrefix + "Prompt";
    private const string PrefRootPath = PrefPrefix + "RootPath";
    private const string PrefMemory = PrefPrefix + "Memory";
    private const string PrefHistory = PrefPrefix + "History";
    private const string PrefIncludeHierarchy = PrefPrefix + "IncludeHierarchy";
    private const string PrefIncludeConsole = PrefPrefix + "IncludeConsole";
    private const string PrefIncludeEditorLog = PrefPrefix + "IncludeEditorLog";
    private const string PrefMaxIterations = PrefPrefix + "MaxIterations";
    private const string PrefAutoSummarizeMemory = PrefPrefix + "AutoSummarizeMemory";
    private const string PrefTimeout = PrefPrefix + "TimeoutSeconds";
    private const string PrefCurrentTab = PrefPrefix + "CurrentTab";
    private const string PrefAutoUseSelectionAsRoot = PrefPrefix + "AutoUseSelectionAsRoot";
    private const string PrefIncludeSceneRootsFallback = PrefPrefix + "IncludeSceneRootsFallback";
    private const string PrefMaxHierarchyChars = PrefPrefix + "MaxHierarchyChars";
    private const string PrefMaxConsoleChars = PrefPrefix + "MaxConsoleChars";
    private const string PrefMaxEditorLogChars = PrefPrefix + "MaxEditorLogChars";

    private const string PromptControlName = "TenexPromptInput";

    private static readonly ProviderPreset[] ProviderPresets =
    {
        new ProviderPreset("Tenex Gateway", "https://YOUR_SUPABASE_PROJECT.functions.supabase.co/tenex-chat", "tenex-gated-default", true),
        new ProviderPreset("OpenAI", "https://api.openai.com/v1/chat/completions", "gpt-4.1-mini", true),
        new ProviderPreset("DeepSeek", "https://api.deepseek.com/chat/completions", "deepseek-chat", true),
        new ProviderPreset("OpenRouter", "https://openrouter.ai/api/v1/chat/completions", "openai/gpt-4.1-mini", true),
        new ProviderPreset("Groq", "https://api.groq.com/openai/v1/chat/completions", "llama-3.3-70b-versatile", true),
        new ProviderPreset("Together AI", "https://api.together.xyz/v1/chat/completions", "meta-llama/Llama-3.3-70B-Instruct-Turbo", true),
        new ProviderPreset("Fireworks AI", "https://api.fireworks.ai/inference/v1/chat/completions", "accounts/fireworks/models/llama-v3p1-70b-instruct", true),
        new ProviderPreset("Mistral", "https://api.mistral.ai/v1/chat/completions", "mistral-large-latest", true),
        new ProviderPreset("xAI", "https://api.x.ai/v1/chat/completions", "grok-3-mini", true),
        new ProviderPreset("Local Ollama", "http://localhost:11434/v1/chat/completions", "llama3.1", false),
        new ProviderPreset("Custom", "", "", true)
    };

    private enum TenexTab
    {
        Agent = 0,
        Settings = 1
    }

    private enum ContextSource
    {
        None,
        TenexRoot,
        ActiveSelection,
        SceneRootsFallback
    }

    private static GameObject tenexRoot;

    private string apiKey = "";
    private string endpoint = "https://api.openai.com/v1/chat/completions";
    private string model = "gpt-4.1-mini";
    private int providerPresetIndex = 1;
    private readonly List<string> availableModels = new List<string>();

    private string prompt = "Inspect this Unity hierarchy, identify issues, and propose the best fix.";
    private string extractedPatch = "";
    private string extractedCode = "";
    private string status = "Ready.";

    private bool includeHierarchy = true;
    private bool includeConsole = true;
    private bool includeEditorLog = false;

    private int maxIterations = 3;
    private int timeoutSeconds = 120;
    private bool autoSummarizeMemory = true;
    private bool autoUseSelectionAsRoot = false;
    private bool includeSceneRootsFallback = true;
    private int maxHierarchyChars = 18000;
    private int maxConsoleChars = 12000;
    private int maxEditorLogChars = 12000;

    private bool isRunning = false;
    private bool isFetchingModels = false;

    private Vector2 historyScroll;
    private Vector2 memoryScroll;
    private Vector2 settingsScroll;

    private readonly List<string> memoryEntries = new List<string>();
    private readonly List<ChatHistoryEntry> chatHistory = new List<ChatHistoryEntry>();

    private TenexTab currentTab = TenexTab.Agent;

    private GUIStyle _userBubbleStyle;
    private GUIStyle _agentBubbleStyle;
    private GUIStyle _metaStyle;
    private GUIStyle _statusStyle;
    private GUIStyle _historyTextStyle;
    private bool _historyScrollToBottom;

    [MenuItem("Tools/Tenex")]
    public static void OpenWindow()
    {
        var window = GetWindow<Tenex>("Tenex");
        window.minSize = new Vector2(440, 560);
        window.Show();
    }

    [MenuItem("GameObject/Set Tenex Root", false, 0)]
    private static void SetTenexRoot(MenuCommand command)
    {
        tenexRoot = command.context as GameObject;
        SaveRootPath();
        Debug.Log(tenexRoot != null
            ? $"Tenex root set to: {GetGameObjectPath(tenexRoot)}"
            : "Tenex root cleared.");
    }

    [MenuItem("GameObject/Clear Tenex Root", false, 1)]
    private static void ClearTenexRoot(MenuCommand command)
    {
        tenexRoot = null;
        EditorPrefs.DeleteKey(PrefRootPath);
        Debug.Log("Tenex root cleared.");
    }

    private void OnEnable()
    {
        apiKey = EditorPrefs.GetString(PrefApiKey, "");
        endpoint = EditorPrefs.GetString(PrefEndpoint, endpoint);
        model = EditorPrefs.GetString(PrefModel, model);
        providerPresetIndex = Mathf.Clamp(EditorPrefs.GetInt(PrefProviderPreset, providerPresetIndex), 0, ProviderPresets.Length - 1);
        LoadAvailableModels();
        prompt = EditorPrefs.GetString(PrefPrompt, prompt);
        includeHierarchy = EditorPrefs.GetBool(PrefIncludeHierarchy, includeHierarchy);
        includeConsole = EditorPrefs.GetBool(PrefIncludeConsole, includeConsole);
        includeEditorLog = EditorPrefs.GetBool(PrefIncludeEditorLog, includeEditorLog);
        maxIterations = Mathf.Max(1, EditorPrefs.GetInt(PrefMaxIterations, maxIterations));
        autoSummarizeMemory = EditorPrefs.GetBool(PrefAutoSummarizeMemory, autoSummarizeMemory);
        timeoutSeconds = Mathf.Max(5, EditorPrefs.GetInt(PrefTimeout, timeoutSeconds));
        autoUseSelectionAsRoot = EditorPrefs.GetBool(PrefAutoUseSelectionAsRoot, autoUseSelectionAsRoot);
        includeSceneRootsFallback = EditorPrefs.GetBool(PrefIncludeSceneRootsFallback, includeSceneRootsFallback);
        maxHierarchyChars = Mathf.Max(1000, EditorPrefs.GetInt(PrefMaxHierarchyChars, maxHierarchyChars));
        maxConsoleChars = Mathf.Max(1000, EditorPrefs.GetInt(PrefMaxConsoleChars, maxConsoleChars));
        maxEditorLogChars = Mathf.Max(1000, EditorPrefs.GetInt(PrefMaxEditorLogChars, maxEditorLogChars));
        currentTab = (TenexTab)Mathf.Clamp(EditorPrefs.GetInt(PrefCurrentTab, 0), 0, 1);

        LoadRootFromPrefs();
        LoadMemory();
        LoadHistory();
        InitStyles();
    }

    private void OnDisable()
    {
        EditorPrefs.SetString(PrefApiKey, apiKey ?? "");
        EditorPrefs.SetString(PrefEndpoint, endpoint ?? "");
        EditorPrefs.SetString(PrefModel, model ?? "");
        EditorPrefs.SetInt(PrefProviderPreset, Mathf.Clamp(providerPresetIndex, 0, ProviderPresets.Length - 1));
        SaveAvailableModels();
        EditorPrefs.SetString(PrefPrompt, prompt ?? "");
        EditorPrefs.SetBool(PrefIncludeHierarchy, includeHierarchy);
        EditorPrefs.SetBool(PrefIncludeConsole, includeConsole);
        EditorPrefs.SetBool(PrefIncludeEditorLog, includeEditorLog);
        EditorPrefs.SetInt(PrefMaxIterations, Mathf.Max(1, maxIterations));
        EditorPrefs.SetBool(PrefAutoSummarizeMemory, autoSummarizeMemory);
        EditorPrefs.SetInt(PrefTimeout, Mathf.Max(5, timeoutSeconds));
        EditorPrefs.SetInt(PrefCurrentTab, (int)currentTab);
        EditorPrefs.SetBool(PrefAutoUseSelectionAsRoot, autoUseSelectionAsRoot);
        EditorPrefs.SetBool(PrefIncludeSceneRootsFallback, includeSceneRootsFallback);
        EditorPrefs.SetInt(PrefMaxHierarchyChars, Mathf.Max(1000, maxHierarchyChars));
        EditorPrefs.SetInt(PrefMaxConsoleChars, Mathf.Max(1000, maxConsoleChars));
        EditorPrefs.SetInt(PrefMaxEditorLogChars, Mathf.Max(1000, maxEditorLogChars));

        SaveRootPath();
        SaveMemory();
        SaveHistory();
    }

    private void InitStyles()
    {
        if (_userBubbleStyle != null) return;

        _userBubbleStyle = new GUIStyle(EditorStyles.helpBox);
        _userBubbleStyle.wordWrap = true;
        _userBubbleStyle.richText = false;
        _userBubbleStyle.padding = new RectOffset(10, 10, 8, 8);
        _userBubbleStyle.margin = new RectOffset(60, 6, 4, 4);

        _agentBubbleStyle = new GUIStyle(EditorStyles.helpBox);
        _agentBubbleStyle.wordWrap = true;
        _agentBubbleStyle.richText = false;
        _agentBubbleStyle.padding = new RectOffset(10, 10, 8, 8);
        _agentBubbleStyle.margin = new RectOffset(6, 60, 4, 4);

        _metaStyle = new GUIStyle(EditorStyles.miniLabel);
        _metaStyle.wordWrap = true;
        _metaStyle.alignment = TextAnchor.UpperLeft;

        _statusStyle = new GUIStyle(EditorStyles.helpBox);
        _statusStyle.wordWrap = true;
        _statusStyle.padding = new RectOffset(8, 8, 6, 6);

        _historyTextStyle = new GUIStyle(EditorStyles.label);
        _historyTextStyle.wordWrap = true;
        _historyTextStyle.richText = false;
        _historyTextStyle.stretchHeight = false;
        _historyTextStyle.padding = new RectOffset(0, 0, 0, 0);
    }

    private void OnGUI()
    {
        InitStyles();
        DrawHeaderTabs();
        EditorGUILayout.Space(6);

        switch (currentTab)
        {
            case TenexTab.Agent:
                DrawAgentTab();
                break;
            case TenexTab.Settings:
                DrawSettingsTab();
                break;
        }

        if (_historyScrollToBottom)
        {
            historyScroll.y = 999999f;
            _historyScrollToBottom = false;
            Repaint();
        }
    }

    private void DrawHeaderTabs()
    {
        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Tenex", EditorStyles.boldLabel);
            int selected = GUILayout.Toolbar((int)currentTab, new[] { "Agent", "Settings" });
            if (selected != (int)currentTab)
            {
                currentTab = (TenexTab)selected;
                EditorPrefs.SetInt(PrefCurrentTab, (int)currentTab);
                GUI.FocusControl(null);
            }
        }
    }

    private void DrawAgentTab()
    {
        using (new EditorGUILayout.VerticalScope())
        {
            DrawCompactStatusBar();

            GUILayout.Space(4f);

            using (new EditorGUILayout.VerticalScope(GUILayout.ExpandHeight(true)))
            {
                DrawHistoryAreaFlexible();
            }

            GUILayout.Space(4f);

            DrawPromptArea();
        }
    }

    private void DrawCompactStatusBar()
    {
        using (new EditorGUILayout.VerticalScope(_statusStyle))
        {
            EditorGUILayout.LabelField("Status", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(status, EditorStyles.wordWrappedMiniLabel);

            ContextSource previewSource;
            ResolveHierarchyRoot(out previewSource);

            string sourceText = DescribeCurrentRoot(previewSource);
            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField("Context", EditorStyles.miniBoldLabel);
            EditorGUILayout.LabelField(sourceText, EditorStyles.wordWrappedMiniLabel);
        }
    }

    private void DrawHistoryButtons()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Clear History", GUILayout.Height(22)))
            {
                chatHistory.Clear();
                extractedPatch = "";
                extractedCode = "";
                SaveHistory();
                status = "History cleared.";
            }

            GUI.enabled = !string.IsNullOrEmpty(extractedPatch);
            if (GUILayout.Button("Insert Patch", GUILayout.Height(22)))
                InsertIntoPatchWindow(extractedPatch);

            GUI.enabled = !string.IsNullOrEmpty(extractedCode);
            if (GUILayout.Button("Save Script", GUILayout.Height(22)))
                SaveScript(extractedCode);

            GUI.enabled = true;
        }
    }

    private void DrawHistoryAreaFlexible()
    {
        using (new EditorGUILayout.VerticalScope("box", GUILayout.ExpandHeight(true)))
        {
            EditorGUILayout.LabelField("History", EditorStyles.boldLabel);

            historyScroll = EditorGUILayout.BeginScrollView(
                historyScroll,
                GUILayout.ExpandHeight(true)
            );

            if (chatHistory.Count == 0)
            {
                EditorGUILayout.HelpBox("No interaction history yet.", MessageType.None);
            }
            else
            {
                foreach (var entry in chatHistory)
                {
                    DrawHistoryBubble(entry);
                }
            }

            EditorGUILayout.EndScrollView();

            DrawHistoryButtons();
        }
    }

    private void DrawHistoryBubble(ChatHistoryEntry entry)
    {
        GUIStyle bubble = entry.role == "user" ? _userBubbleStyle : _agentBubbleStyle;
        string sender = entry.role == "user" ? "You" : "Tenex";
        string meta = string.IsNullOrEmpty(entry.timestamp) ? sender : $"{sender} • {entry.timestamp}";
        string content = entry.content ?? "";

        using (new EditorGUILayout.VerticalScope())
        {
            EditorGUILayout.LabelField(meta, _metaStyle);

            float availableWidth = Mathf.Max(
                120f,
                EditorGUIUtility.currentViewWidth - bubble.margin.left - bubble.margin.right - 48f
            );

            float innerWidth = Mathf.Max(
                100f,
                availableWidth - bubble.padding.left - bubble.padding.right
            );

            float textHeight = _historyTextStyle.CalcHeight(new GUIContent(content), innerWidth);
            float totalHeight = textHeight + bubble.padding.top + bubble.padding.bottom;

            Rect rect = GUILayoutUtility.GetRect(
                0f,
                totalHeight,
                GUILayout.ExpandWidth(true)
            );

            GUI.Box(rect, GUIContent.none, bubble);

            Rect textRect = new Rect(
                rect.x + bubble.padding.left,
                rect.y + bubble.padding.top,
                rect.width - bubble.padding.left - bubble.padding.right,
                rect.height - bubble.padding.top - bubble.padding.bottom
            );

            GUI.Label(textRect, content, _historyTextStyle);
        }

        GUILayout.Space(2f);
    }

    private void DrawPromptArea()
    {
        using (new EditorGUILayout.VerticalScope("box", GUILayout.Height(140)))
        {
            EditorGUILayout.LabelField("Prompt", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Enter sends. Shift+Enter adds a newline.", EditorStyles.miniLabel);

            GUI.SetNextControlName(PromptControlName);

            prompt = EditorGUILayout.TextArea(
                prompt,
                GUILayout.ExpandHeight(true)
            );

            HandlePromptKeyboard();

            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.enabled = !isRunning;
                if (GUILayout.Button("Send", GUILayout.Height(24)))
                    TrySendPrompt();

                GUI.enabled = true;

                if (GUILayout.Button("Settings", GUILayout.Height(24), GUILayout.Width(90)))
                {
                    currentTab = TenexTab.Settings;
                    EditorPrefs.SetInt(PrefCurrentTab, (int)currentTab);
                }
            }
        }
    }

    private void HandlePromptKeyboard()
    {
        Event e = Event.current;
        if (e == null) return;

        bool isPromptFocused = GUI.GetNameOfFocusedControl() == PromptControlName;
        if (!isPromptFocused) return;

        bool isEnter = e.type == EventType.KeyDown &&
                       (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter);

        if (!isEnter) return;

        if (e.shift)
        {
            return;
        }

        e.Use();
        TrySendPrompt();
    }

    private void TrySendPrompt()
    {
        if (isRunning)
            return;

        if (string.IsNullOrWhiteSpace(prompt))
        {
            status = "Prompt is empty.";
            Repaint();
            return;
        }

        string userText = prompt.Trim();
        AddHistory("user", userText);
        prompt = "";
        EditorPrefs.SetString(PrefPrompt, prompt ?? "");
        _ = RunIterativeAgentAsync(userText);
    }

    private void DrawSettingsTab()
    {
        settingsScroll = EditorGUILayout.BeginScrollView(settingsScroll);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Connection", EditorStyles.boldLabel);

            string[] presetNames = ProviderPresets.Select(p => p.Name).ToArray();
            int selectedPreset = EditorGUILayout.Popup("Provider", providerPresetIndex, presetNames);
            if (selectedPreset != providerPresetIndex)
            {
                providerPresetIndex = selectedPreset;
                ApplyProviderPreset(ProviderPresets[providerPresetIndex]);
            }

            endpoint = EditorGUILayout.TextField("Endpoint", endpoint);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PrefixLabel("Model");

                string[] modelChoices = BuildModelChoices();
                int currentModelIndex = Array.IndexOf(modelChoices, model);
                int selectedModelIndex = EditorGUILayout.Popup(Mathf.Max(0, currentModelIndex), modelChoices);
                if (selectedModelIndex >= 0 && selectedModelIndex < modelChoices.Length)
                    model = modelChoices[selectedModelIndex];

                if (GUILayout.Button("Fetch", GUILayout.Width(64)))
                    _ = FetchAvailableModelsAsync();
            }

            model = EditorGUILayout.TextField("Custom Model", model);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("API Key / Token");
            apiKey = EditorGUILayout.PasswordField(apiKey);
            EditorGUILayout.EndHorizontal();

            timeoutSeconds = Mathf.Max(5, EditorGUILayout.IntField("Timeout (s)", timeoutSeconds));

            if (isFetchingModels)
                EditorGUILayout.HelpBox("Fetching models...", MessageType.None);
        }

        EditorGUILayout.Space(6);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Agent Behavior", EditorStyles.boldLabel);
            maxIterations = Mathf.Max(1, EditorGUILayout.IntField("Max iterations", maxIterations));
            autoSummarizeMemory = EditorGUILayout.ToggleLeft("Store step summaries in memory", autoSummarizeMemory);
        }

        EditorGUILayout.Space(6);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Context Options", EditorStyles.boldLabel);
            includeHierarchy = EditorGUILayout.ToggleLeft("Include hierarchy", includeHierarchy);
            includeConsole = EditorGUILayout.ToggleLeft("Include console warnings/errors", includeConsole);
            includeEditorLog = EditorGUILayout.ToggleLeft("Include Editor.log warnings/errors", includeEditorLog);
            autoUseSelectionAsRoot = EditorGUILayout.ToggleLeft("If no Tenex Root, use active selection as root", autoUseSelectionAsRoot);
            includeSceneRootsFallback = EditorGUILayout.ToggleLeft("If no root/selection, include all loaded scene roots", includeSceneRootsFallback);

            maxHierarchyChars = Mathf.Max(1000, EditorGUILayout.IntField("Max hierarchy chars", maxHierarchyChars));
            maxConsoleChars = Mathf.Max(1000, EditorGUILayout.IntField("Max console chars", maxConsoleChars));
            maxEditorLogChars = Mathf.Max(1000, EditorGUILayout.IntField("Max Editor.log chars", maxEditorLogChars));
        }

        EditorGUILayout.Space(6);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Root Management", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(
                tenexRoot != null ? GetGameObjectPath(tenexRoot) : "<none>",
                EditorStyles.textField,
                GUILayout.Height(34)
            );

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Use Selected As Root", GUILayout.Height(24)))
                {
                    tenexRoot = Selection.activeGameObject;
                    SaveRootPath();
                    status = tenexRoot != null ? $"Root set: {GetGameObjectPath(tenexRoot)}" : "No selection to use as root.";
                }

                if (GUILayout.Button("Clear Root", GUILayout.Height(24)))
                {
                    tenexRoot = null;
                    EditorPrefs.DeleteKey(PrefRootPath);
                    status = "Tenex root cleared.";
                }
            }
        }

        EditorGUILayout.Space(6);

        using (new EditorGUILayout.VerticalScope("box"))
        {
            EditorGUILayout.LabelField("Persistent Step Memory", EditorStyles.boldLabel);

            if (memoryEntries.Count == 0)
            {
                EditorGUILayout.HelpBox("No memory stored yet.", MessageType.None);
            }
            else
            {
                memoryScroll = EditorGUILayout.BeginScrollView(memoryScroll, GUILayout.MinHeight(120), GUILayout.MaxHeight(220));
                for (int i = 0; i < memoryEntries.Count; i++)
                {
                    EditorGUILayout.LabelField($"Memory {i + 1}", EditorStyles.miniBoldLabel);
                    EditorGUILayout.TextArea(memoryEntries[i], GUILayout.MinHeight(48));
                    EditorGUILayout.Space(4);
                }
                EditorGUILayout.EndScrollView();
            }

            if (GUILayout.Button("Clear Memory", GUILayout.Height(24)))
            {
                memoryEntries.Clear();
                SaveMemory();
                status = "Memory cleared.";
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void ApplyProviderPreset(ProviderPreset preset)
    {
        if (preset == null)
            return;

        if (!string.IsNullOrWhiteSpace(preset.Endpoint))
            endpoint = preset.Endpoint;

        if (!string.IsNullOrWhiteSpace(preset.DefaultModel))
            model = preset.DefaultModel;

        availableModels.Clear();
        AddKnownModelsForPreset(preset, availableModels);
        SaveAvailableModels();
        status = $"Provider set to {preset.Name}.";
        Repaint();
    }

    private string[] BuildModelChoices()
    {
        var models = new List<string>();
        ProviderPreset preset = GetCurrentProviderPreset();
        AddKnownModelsForPreset(preset, models);

        foreach (string availableModel in availableModels)
        {
            if (!string.IsNullOrWhiteSpace(availableModel) && !models.Contains(availableModel))
                models.Add(availableModel);
        }

        if (!string.IsNullOrWhiteSpace(model) && !models.Contains(model))
            models.Insert(0, model);

        if (models.Count == 0)
            models.Add("gpt-4.1-mini");

        return models.ToArray();
    }

    private static void AddKnownModelsForPreset(ProviderPreset preset, List<string> models)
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

    private static void AddModel(List<string> models, string modelName)
    {
        if (!string.IsNullOrWhiteSpace(modelName) && !models.Contains(modelName))
            models.Add(modelName);
    }

    private ProviderPreset GetCurrentProviderPreset()
    {
        int index = Mathf.Clamp(providerPresetIndex, 0, ProviderPresets.Length - 1);
        return ProviderPresets[index];
    }

    private bool RequiresAuthorizationHeader()
    {
        ProviderPreset preset = GetCurrentProviderPreset();
        if (preset != null && !preset.RequiresAuthorization)
            return false;

        return !IsLikelyLocalEndpoint(endpoint);
    }

    private static bool IsLikelyLocalEndpoint(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        return url.IndexOf("localhost", StringComparison.OrdinalIgnoreCase) >= 0 ||
               url.IndexOf("127.0.0.1", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private async Task RunIterativeAgentAsync(string userTask)
    {
        if (isRunning)
            return;

        if (RequiresAuthorizationHeader() && string.IsNullOrWhiteSpace(apiKey))
        {
            status = "API key or access token is missing.";
            AddHistory("agent", "API key or access token is missing. Open Settings and add it, or switch to a local/custom endpoint that does not require Authorization.");
            Repaint();
            return;
        }

        if (string.IsNullOrWhiteSpace(endpoint))
        {
            status = "Endpoint is missing.";
            AddHistory("agent", "Endpoint is missing. Open Settings and set it.");
            Repaint();
            return;
        }

        int liveAgentHistoryIndex = -1;

        try
        {
            isRunning = true;
            extractedPatch = "";
            extractedCode = "";
            status = "Running Tenex...";
            Repaint();

            ContextSource contextSource;
            string context = BuildContext(out contextSource);

            var transcript = new StringBuilder();
            transcript.AppendLine("TENEX ITERATIVE RUN");
            transcript.AppendLine("==================================================");
            transcript.AppendLine($"Task: {userTask}");
            transcript.AppendLine($"Root: {DescribeCurrentRoot(contextSource)}");
            transcript.AppendLine($"Time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            transcript.AppendLine();

            liveAgentHistoryIndex = AddHistoryEntry("agent", transcript.ToString().Trim());

            string lastSummary = "";
            string lastPatch = "";
            string lastCode = "";

            for (int step = 1; step <= Mathf.Max(1, maxIterations); step++)
            {
                status = $"Running step {step}/{maxIterations}...";
                Repaint();

                string stepPrompt = BuildStepPrompt(step, userTask, context, lastSummary, lastPatch, lastCode, contextSource);

                int stepStartLength = transcript.Length;
                transcript.AppendLine($"STEP {step}");
                transcript.AppendLine("--------------------------------------------------");
                transcript.AppendLine("Thinking...");
                transcript.AppendLine();

                UpdateHistoryEntry(liveAgentHistoryIndex, transcript.ToString().Trim());

                string stepResponse = await SendChatRequestAsync(stepPrompt);
                var parsed = ParseAgentStep(stepResponse);

                transcript.Length = stepStartLength;
                transcript.AppendLine($"STEP {step}");
                transcript.AppendLine("--------------------------------------------------");
                transcript.AppendLine(stepResponse.Trim());
                transcript.AppendLine();

                UpdateHistoryEntry(liveAgentHistoryIndex, transcript.ToString().Trim());

                if (!string.IsNullOrWhiteSpace(parsed.Summary))
                {
                    lastSummary = parsed.Summary.Trim();
                    if (autoSummarizeMemory)
                        AddMemoryEntry($"Step {step}: {lastSummary}");
                }

                if (!string.IsNullOrWhiteSpace(parsed.Patch) && !IsPlaceholder(parsed.Patch))
                    lastPatch = parsed.Patch.Trim();

                if (!string.IsNullOrWhiteSpace(parsed.Code) && !IsPlaceholder(parsed.Code))
                    lastCode = parsed.Code.Trim();

                extractedPatch = lastPatch;
                extractedCode = lastCode;

                if (!parsed.ShouldContinue)
                {
                    transcript.AppendLine("AGENT STOPPED");
                    transcript.AppendLine("--------------------------------------------------");
                    transcript.AppendLine("The agent indicated that no further iterations were needed.");
                    transcript.AppendLine();

                    UpdateHistoryEntry(liveAgentHistoryIndex, transcript.ToString().Trim());
                    break;
                }
            }

            status = "Tenex run complete.";
            SaveHistory();
            Repaint();
        }
        catch (Exception ex)
        {
            status = "Tenex run failed.";

            string errorText = "ERROR:\n" + ex;
            if (liveAgentHistoryIndex >= 0)
                UpdateHistoryEntry(liveAgentHistoryIndex, errorText);
            else
                AddHistory("agent", errorText);

            Repaint();
        }
        finally
        {
            isRunning = false;
            Repaint();
        }
    }

    private string BuildStepPrompt(int step, string userTask, string context, string lastSummary, string lastPatch, string lastCode, ContextSource contextSource)
    {
        var sb = new StringBuilder();

        sb.AppendLine("You are Tenex, a Unity coding agent.");
        sb.AppendLine();
        sb.AppendLine("Work like a task-focused coding agent. Use iterative reasoning across steps.");
        sb.AppendLine("You are not chatting casually. You are working toward a concrete result.");
        sb.AppendLine();
        sb.AppendLine("You MUST inspect the provided Unity context before concluding that context is missing.");
        sb.AppendLine("If the context includes hierarchy text, scene roots, selection data, components, or logs, use them.");
        sb.AppendLine("Do not ask for hierarchy context if hierarchy text is already present.");
        sb.AppendLine("If no explicit Tenex Root is set, the context may still come from the active selection or loaded scene roots.");
        sb.AppendLine();
        sb.AppendLine("Output must use these sections exactly when relevant:");
        sb.AppendLine("SUMMARY:");
        sb.AppendLine("A concise summary of what you learned or decided this step.");
        sb.AppendLine();
        sb.AppendLine("CONTINUE:");
        sb.AppendLine("YES or NO");
        sb.AppendLine();
        sb.AppendLine("NEXT_TASK:");
        sb.AppendLine("What the next iteration should focus on, if any.");
        sb.AppendLine();
        sb.AppendLine("PATCH:");
        sb.AppendLine("Optional plain-text hierarchy patch. Use plain text only. If none, write N/A.");
        sb.AppendLine();
        sb.AppendLine("CODE:");
        sb.AppendLine("Optional C# code in a csharp code block. If none, write N/A.");
        sb.AppendLine();
        sb.AppendLine("Be concrete. Prefer actionable Unity-specific guidance.");
        sb.AppendLine();
        sb.AppendLine($"ITERATION: {step} / {Mathf.Max(1, maxIterations)}");
        sb.AppendLine($"CONTEXT SOURCE: {DescribeCurrentRoot(contextSource)}");
        sb.AppendLine();
        sb.AppendLine("USER TASK:");
        sb.AppendLine(userTask);
        sb.AppendLine();

        if (memoryEntries.Count > 0)
        {
            sb.AppendLine("PERSISTENT MEMORY FROM PRIOR RUNS:");
            for (int i = 0; i < memoryEntries.Count; i++)
                sb.AppendLine($"- {memoryEntries[i]}");
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(lastSummary))
        {
            sb.AppendLine("PREVIOUS STEP SUMMARY:");
            sb.AppendLine(lastSummary);
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(lastPatch))
        {
            sb.AppendLine("CURRENT BEST PATCH:");
            sb.AppendLine(lastPatch);
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(lastCode))
        {
            sb.AppendLine("CURRENT BEST CODE:");
            sb.AppendLine("```csharp");
            sb.AppendLine(lastCode);
            sb.AppendLine("```");
            sb.AppendLine();
        }

        sb.AppendLine("UNITY CONTEXT:");
        sb.AppendLine(context);

        return sb.ToString();
    }

    private string BuildContext(out ContextSource contextSource)
    {
        var sb = new StringBuilder();

        sb.AppendLine("CONTEXT");
        sb.AppendLine("==================================================");

        GameObject rootToUse = ResolveHierarchyRoot(out contextSource);

        sb.AppendLine("[CONTEXT SOURCE]");
        sb.AppendLine(DescribeCurrentRoot(contextSource));
        sb.AppendLine();

        sb.AppendLine("[TENEX ROOT]");
        sb.AppendLine(tenexRoot != null ? GetGameObjectPath(tenexRoot) : "<none>");
        sb.AppendLine();

        sb.AppendLine("[ACTIVE SELECTION]");
        sb.AppendLine(Selection.activeGameObject != null ? GetGameObjectPath(Selection.activeGameObject) : "<none>");
        sb.AppendLine();

        if (includeHierarchy)
        {
            sb.AppendLine("[HIERARCHY]");

            if (rootToUse != null)
            {
                var hierarchySb = new StringBuilder();
                DumpHierarchy(rootToUse.transform, hierarchySb, 0);
                sb.AppendLine(TruncateText(hierarchySb.ToString().Trim(), maxHierarchyChars));
            }
            else if (contextSource == ContextSource.SceneRootsFallback)
            {
                var hierarchySb = new StringBuilder();
                DumpAllLoadedSceneRoots(hierarchySb);
                string output = hierarchySb.Length > 0 ? hierarchySb.ToString().Trim() : "<no loaded scene roots found>";
                sb.AppendLine(TruncateText(output, maxHierarchyChars));
            }
            else
            {
                sb.AppendLine("<no hierarchy available>");
            }

            sb.AppendLine();
        }

        if (includeConsole)
        {
            sb.AppendLine("[CONSOLE WARNINGS & ERRORS]");
            sb.AppendLine(TruncateText(ReadConsoleWarningsAndErrors(), maxConsoleChars));
            sb.AppendLine();
        }

        if (includeEditorLog)
        {
            sb.AppendLine("[EDITOR.LOG WARNINGS & ERRORS]");
            sb.AppendLine(TruncateText(ReadEditorLogWarningsAndErrors(), maxEditorLogChars));
            sb.AppendLine();
        }

        return sb.ToString().Trim();
    }

    private GameObject ResolveHierarchyRoot(out ContextSource source)
    {
        if (tenexRoot != null)
        {
            source = ContextSource.TenexRoot;
            return tenexRoot;
        }

        if (autoUseSelectionAsRoot && Selection.activeGameObject != null)
        {
            source = ContextSource.ActiveSelection;
            return Selection.activeGameObject;
        }

        if (!autoUseSelectionAsRoot && Selection.activeGameObject != null && !includeSceneRootsFallback)
        {
            source = ContextSource.ActiveSelection;
            return Selection.activeGameObject;
        }

        if (includeSceneRootsFallback && HasAnyLoadedSceneRoot())
        {
            source = ContextSource.SceneRootsFallback;
            return null;
        }

        if (Selection.activeGameObject != null)
        {
            source = ContextSource.ActiveSelection;
            return Selection.activeGameObject;
        }

        source = ContextSource.None;
        return null;
    }

    private bool HasAnyLoadedSceneRoot()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
                continue;

            if (scene.rootCount > 0)
                return true;
        }

        return false;
    }

    private void DumpAllLoadedSceneRoots(StringBuilder sb)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded)
                continue;

            sb.AppendLine($"[Scene] {scene.name}");
            GameObject[] roots = scene.GetRootGameObjects();
            if (roots == null || roots.Length == 0)
            {
                sb.AppendLine("<no roots>");
                sb.AppendLine();
                continue;
            }

            foreach (var root in roots)
                DumpHierarchy(root.transform, sb, 0);

            sb.AppendLine();
        }
    }

    private string DescribeCurrentRoot(ContextSource source)
    {
        switch (source)
        {
            case ContextSource.TenexRoot:
                return tenexRoot != null ? $"Tenex Root: {GetGameObjectPath(tenexRoot)}" : "Tenex Root";
            case ContextSource.ActiveSelection:
                return Selection.activeGameObject != null ? $"Active Selection: {GetGameObjectPath(Selection.activeGameObject)}" : "Active Selection";
            case ContextSource.SceneRootsFallback:
                return "Loaded Scene Roots Fallback";
            default:
                return "<none>";
        }
    }

    private void DumpHierarchy(Transform current, StringBuilder sb, int depth)
    {
        string indent = new string(' ', depth * 2);
        sb.AppendLine($"{indent}{current.name}");

        var comps = current.GetComponents<Component>();
        foreach (var comp in comps)
        {
            if (comp == null)
            {
                sb.AppendLine($"{indent}  - <MissingComponent>");
                continue;
            }

            sb.AppendLine($"{indent}  - {comp.GetType().Name}");

            if (comp is Transform t)
            {
                sb.AppendLine($"{indent}    localPosition = {FormatVector3(t.localPosition)}");
                sb.AppendLine($"{indent}    localRotation = {FormatQuaternion(t.localRotation)}");
                sb.AppendLine($"{indent}    localScale = {FormatVector3(t.localScale)}");
            }
        }

        foreach (Transform child in current)
            DumpHierarchy(child, sb, depth + 1);
    }

    private async Task<string> SendChatRequestAsync(string userPrompt)
    {
        var requestBody = new ChatCompletionsRequest
        {
            model = model,
            temperature = 0.2f,
            messages = new[]
            {
                new ChatMessage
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

    private async Task FetchAvailableModelsAsync()
    {
        if (isFetchingModels)
            return;

        string modelsEndpoint = BuildModelsEndpoint(endpoint);
        if (string.IsNullOrWhiteSpace(modelsEndpoint))
        {
            status = "Could not infer a models endpoint from the current endpoint.";
            Repaint();
            return;
        }

        if (RequiresAuthorizationHeader() && string.IsNullOrWhiteSpace(apiKey))
        {
            status = "Add an API key or token before fetching models for this provider.";
            Repaint();
            return;
        }

        try
        {
            isFetchingModels = true;
            status = $"Fetching models from {modelsEndpoint}...";
            Repaint();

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
                var fetched = ParseModelsResponse(raw);
                if (fetched.Count == 0)
                {
                    status = "No models were returned. Keeping known defaults.";
                }
                else
                {
                    availableModels.Clear();
                    foreach (string fetchedModel in fetched)
                        AddModel(availableModels, fetchedModel);

                    if (string.IsNullOrWhiteSpace(model) || !availableModels.Contains(model))
                        model = availableModels[0];

                    SaveAvailableModels();
                    status = $"Fetched {availableModels.Count} models.";
                }
            }
        }
        catch (Exception ex)
        {
            status = "Model fetch failed. See Console for details.";
            Debug.LogWarning(ex);
        }
        finally
        {
            isFetchingModels = false;
            Repaint();
        }
    }

    private static string BuildModelsEndpoint(string chatEndpoint)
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
            var parsed = JsonUtility.FromJson<ModelsResponse>(rawJson);
            if (parsed != null && parsed.data != null)
            {
                foreach (var item in parsed.data)
                {
                    if (item != null)
                        AddModel(models, item.id);
                }
            }
        }
        catch
        {
        }

        models.Sort(StringComparer.OrdinalIgnoreCase);
        return models;
    }

    private static string TryExtractChatContent(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return "";

        try
        {
            var parsed = JsonUtility.FromJson<ChatCompletionsResponse>(rawJson);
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

    private AgentStep ParseAgentStep(string text)
    {
        var step = new AgentStep
        {
            Raw = text ?? "",
            Summary = ExtractSection(text, "SUMMARY:"),
            NextTask = ExtractSection(text, "NEXT_TASK:"),
            Patch = ExtractPatch(text),
            Code = ExtractCode(text),
            ShouldContinue = ParseContinue(text)
        };

        return step;
    }

    private static bool ParseContinue(string text)
    {
        string value = ExtractSection(text, "CONTINUE:");
        if (string.IsNullOrWhiteSpace(value))
            return false;

        value = value.Trim();
        return value.StartsWith("YES", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractPatch(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        string patch = ExtractSection(text, "PATCH:");
        if (!string.IsNullOrWhiteSpace(patch))
            return patch.Trim();

        return "";
    }

    private static string ExtractCode(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        var match = Regex.Match(
            text,
            @"```csharp\s*(.*?)```",
            RegexOptions.Singleline | RegexOptions.IgnoreCase
        );

        if (match.Success && match.Groups.Count > 1)
            return match.Groups[1].Value.Trim();

        return "";
    }

    private static string ExtractSection(string text, string header)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(header))
            return "";

        int start = text.IndexOf(header, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            return "";

        start += header.Length;

        string[] headers =
        {
            "SUMMARY:",
            "CONTINUE:",
            "NEXT_TASK:",
            "PATCH:",
            "CODE:"
        };

        int end = text.Length;
        foreach (string h in headers)
        {
            if (string.Equals(h, header, StringComparison.OrdinalIgnoreCase))
                continue;

            int idx = text.IndexOf(h, start, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0 && idx < end)
                end = idx;
        }

        return text.Substring(start, end - start).Trim();
    }

    private void AddMemoryEntry(string entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return;

        memoryEntries.Add(entry.Trim());

        if (memoryEntries.Count > 20)
            memoryEntries.RemoveAt(0);

        SaveMemory();
    }

    private void LoadMemory()
    {
        memoryEntries.Clear();

        string raw = EditorPrefs.GetString(PrefMemory, "");
        if (string.IsNullOrWhiteSpace(raw))
            return;

        string[] parts = raw.Split(new[] { "\n<<TENEX_MEMORY_BREAK>>\n" }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            string trimmed = part.Trim();
            if (!string.IsNullOrWhiteSpace(trimmed))
                memoryEntries.Add(trimmed);
        }
    }

    private void SaveMemory()
    {
        string raw = string.Join("\n<<TENEX_MEMORY_BREAK>>\n", memoryEntries.ToArray());
        EditorPrefs.SetString(PrefMemory, raw);
    }

    private void LoadAvailableModels()
    {
        availableModels.Clear();

        string raw = EditorPrefs.GetString(PrefAvailableModels, "");
        if (!string.IsNullOrWhiteSpace(raw))
        {
            string[] parts = raw.Split(new[] { "\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
                AddModel(availableModels, part.Trim());
        }

        AddKnownModelsForPreset(GetCurrentProviderPreset(), availableModels);
    }

    private void SaveAvailableModels()
    {
        string raw = string.Join("\n", availableModels.ToArray());
        EditorPrefs.SetString(PrefAvailableModels, raw);
    }

    private void AddHistory(string role, string content)
    {
        if (string.IsNullOrWhiteSpace(role) || string.IsNullOrWhiteSpace(content))
            return;

        AddHistoryEntry(role, content);
    }

    private int AddHistoryEntry(string role, string content)
    {
        if (string.IsNullOrWhiteSpace(role))
            return -1;

        chatHistory.Add(new ChatHistoryEntry
        {
            role = role,
            content = content ?? "",
            timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        });

        if (chatHistory.Count > 100)
            chatHistory.RemoveAt(0);

        SaveHistory();
        _historyScrollToBottom = true;
        Repaint();

        return chatHistory.Count - 1;
    }

    private void UpdateHistoryEntry(int index, string content)
    {
        if (index < 0 || index >= chatHistory.Count)
            return;

        chatHistory[index].content = content ?? "";
        chatHistory[index].timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        SaveHistory();
        _historyScrollToBottom = true;
        Repaint();
    }

    private void LoadHistory()
    {
        chatHistory.Clear();

        string raw = EditorPrefs.GetString(PrefHistory, "");
        if (string.IsNullOrWhiteSpace(raw))
            return;

        try
        {
            ChatHistoryContainer container = JsonUtility.FromJson<ChatHistoryContainer>(raw);
            if (container != null && container.entries != null)
            {
                chatHistory.AddRange(container.entries.Where(e => e != null));
            }
        }
        catch
        {
        }
    }

    private void SaveHistory()
    {
        var container = new ChatHistoryContainer
        {
            entries = chatHistory
        };

        string raw = JsonUtility.ToJson(container);
        EditorPrefs.SetString(PrefHistory, raw);
    }

    private void InsertIntoPatchWindow(string patch)
    {
        if (string.IsNullOrWhiteSpace(patch))
        {
            EditorUtility.DisplayDialog("Tenex", "No patch text available.", "OK");
            return;
        }

        Type patchWindowType = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a =>
            {
                try { return a.GetTypes(); }
                catch { return Array.Empty<Type>(); }
            })
            .FirstOrDefault(t => t.Name == "HierarchyPatchWindow");

        if (patchWindowType == null)
        {
            EditorUtility.DisplayDialog("Tenex", "HierarchyPatchWindow was not found.", "OK");
            return;
        }

        EditorWindow window = EditorWindow.GetWindow(patchWindowType);
        if (window == null)
        {
            EditorUtility.DisplayDialog("Tenex", "Failed to open HierarchyPatchWindow.", "OK");
            return;
        }

        FieldInfo patchTextField = patchWindowType.GetField(
            "patchText",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
        );

        if (patchTextField != null)
        {
            patchTextField.SetValue(window, patch);
            window.Repaint();
            EditorUtility.DisplayDialog("Tenex", "Patch inserted into HierarchyPatchWindow.", "OK");
            return;
        }

        EditorGUIUtility.systemCopyBuffer = patch;
        EditorUtility.DisplayDialog(
            "Tenex",
            "Could not directly set patch text field. Patch has been copied to the clipboard instead.",
            "OK"
        );
    }

    private void SaveScript(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            EditorUtility.DisplayDialog("Tenex", "No C# code available.", "OK");
            return;
        }

        string fileName = InferFileName(code);
        string path = Path.Combine("Assets", fileName);

        File.WriteAllText(path, code, Encoding.UTF8);
        AssetDatabase.Refresh();

        status = $"Saved script: {path}";
        Repaint();

        var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path);
        if (obj != null)
        {
            EditorGUIUtility.PingObject(obj);
            Selection.activeObject = obj;
        }

        EditorUtility.DisplayDialog("Tenex", $"Saved script to:\n{path}", "OK");
    }

    private static string InferFileName(string code)
    {
        var match = Regex.Match(code, @"class\s+([A-Za-z_][A-Za-z0-9_]*)");
        if (match.Success && match.Groups.Count > 1)
            return match.Groups[1].Value + ".cs";

        return "TenexGeneratedScript.cs";
    }

    private static string ReadConsoleWarningsAndErrors()
    {
        try
        {
            var sb = new StringBuilder();

            var logEntriesType = Type.GetType("UnityEditor.LogEntries, UnityEditor.dll");
            if (logEntriesType == null)
                return "Unable to access UnityEditor.LogEntries.";

            var getCountMethod = logEntriesType.GetMethod("GetCount", BindingFlags.Static | BindingFlags.Public);
            var startGettingEntriesMethod = logEntriesType.GetMethod("StartGettingEntries", BindingFlags.Static | BindingFlags.Public);
            var endGettingEntriesMethod = logEntriesType.GetMethod("EndGettingEntries", BindingFlags.Static | BindingFlags.Public);
            var getEntryInternalMethod = logEntriesType.GetMethod("GetEntryInternal", BindingFlags.Static | BindingFlags.Public);

            if (getCountMethod == null || startGettingEntriesMethod == null ||
                endGettingEntriesMethod == null || getEntryInternalMethod == null)
            {
                return "Console reflection methods not available.";
            }

            var logEntryType = Type.GetType("UnityEditor.LogEntry, UnityEditor.dll");
            if (logEntryType == null)
                return "Unable to access UnityEditor.LogEntry.";

            object logEntry = Activator.CreateInstance(logEntryType);
            int count = (int)getCountMethod.Invoke(null, null);

            startGettingEntriesMethod.Invoke(null, null);

            try
            {
                for (int i = 0; i < count; i++)
                {
                    getEntryInternalMethod.Invoke(null, new object[] { i, logEntry });

                    string condition = SafeGetField<string>(logEntryType, logEntry, "condition");
                    string stackTrace = SafeGetField<string>(logEntryType, logEntry, "stackTrace");
                    int mode = SafeGetField<int>(logEntryType, logEntry, "mode");

                    if (mode == 1 || mode == 2)
                    {
                        sb.AppendLine("--------------------------------------------------");
                        sb.AppendLine(mode == 2 ? "ERROR:" : "WARNING:");
                        sb.AppendLine(condition ?? "");
                        if (!string.IsNullOrWhiteSpace(stackTrace))
                            sb.AppendLine(stackTrace);
                    }
                }
            }
            finally
            {
                endGettingEntriesMethod.Invoke(null, null);
            }

            if (sb.Length == 0)
                sb.AppendLine("No warnings or errors found.");

            return sb.ToString().Trim();
        }
        catch (Exception ex)
        {
            return "Failed to read console warnings/errors:\n" + ex;
        }
    }

    private static T SafeGetField<T>(Type type, object instance, string fieldName)
    {
        var field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (field == null)
            return default;

        object value = field.GetValue(instance);
        if (value == null)
            return default;

        return (T)value;
    }

    private static string ReadEditorLogWarningsAndErrors()
    {
        try
        {
            string path = GetEditorLogPath();
            if (string.IsNullOrEmpty(path))
                return "Could not determine Editor.log path.";

            if (!File.Exists(path))
                return "Editor.log not found:\n" + path;

            string[] lines = ReadAllLinesShared(path);
            string extracted = ExtractWarningsAndErrors(lines);

            if (string.IsNullOrWhiteSpace(extracted))
                extracted = "No warnings or errors found in Editor.log.";

            return extracted;
        }
        catch (Exception ex)
        {
            return "Failed to read Editor.log:\n" + ex;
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

    private static string[] ReadAllLinesShared(string path)
    {
        var lines = new List<string>();

        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(stream))
        {
            while (!reader.EndOfStream)
                lines.Add(reader.ReadLine());
        }

        return lines.ToArray();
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

    private static void SaveRootPath()
    {
        if (tenexRoot != null)
            EditorPrefs.SetString(PrefRootPath, GetGameObjectPath(tenexRoot));
        else
            EditorPrefs.DeleteKey(PrefRootPath);
    }

    private static void LoadRootFromPrefs()
    {
        string path = EditorPrefs.GetString(PrefRootPath, "");
        if (string.IsNullOrWhiteSpace(path))
        {
            tenexRoot = null;
            return;
        }

        tenexRoot = GameObject.Find(path);
    }

    private static string GetGameObjectPath(GameObject go)
    {
        if (go == null) return "<null>";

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

    private static string FormatVector3(Vector3 v)
    {
        return $"({v.x:0.###}, {v.y:0.###}, {v.z:0.###})";
    }

    private static string FormatQuaternion(Quaternion q)
    {
        return $"({q.x:0.###}, {q.y:0.###}, {q.z:0.###}, {q.w:0.###})";
    }

    private static string TruncateText(string s, int maxChars)
    {
        if (string.IsNullOrEmpty(s))
            return s ?? "";

        if (s.Length <= maxChars)
            return s;

        return s.Substring(0, maxChars) +
               "\n\n[TRUNCATED]\n" +
               $"Original length exceeded {maxChars} characters.";
    }

    private static bool IsPlaceholder(string s)
    {
        if (string.IsNullOrWhiteSpace(s))
            return true;

        string trimmed = s.Trim();
        return string.Equals(trimmed, "N/A", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(trimmed, "NONE", StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    private class ChatCompletionsRequest
    {
        public string model;
        public float temperature;
        public ChatMessage[] messages;
    }

    [Serializable]
    private class ChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    private class ChatCompletionsResponse
    {
        public Choice[] choices;
    }

    [Serializable]
    private class ModelsResponse
    {
        public ModelInfo[] data;
    }

    [Serializable]
    private class ModelInfo
    {
        public string id;
    }

    [Serializable]
    private class Choice
    {
        public ChatMessage message;
    }

    private class AgentStep
    {
        public string Raw;
        public string Summary;
        public string NextTask;
        public string Patch;
        public string Code;
        public bool ShouldContinue;
    }

    [Serializable]
    private class ChatHistoryEntry
    {
        public string role;
        public string content;
        public string timestamp;
    }

    [Serializable]
    private class ChatHistoryContainer
    {
        public List<ChatHistoryEntry> entries = new List<ChatHistoryEntry>();
    }

    private class ProviderPreset
    {
        public readonly string Name;
        public readonly string Endpoint;
        public readonly string DefaultModel;
        public readonly bool RequiresAuthorization;

        public ProviderPreset(string name, string endpoint, string defaultModel, bool requiresAuthorization)
        {
            Name = name;
            Endpoint = endpoint;
            DefaultModel = defaultModel;
            RequiresAuthorization = requiresAuthorization;
        }
    }
}
