namespace BepInEx.SplashReimagined;

public static class StateManager
{
    private const string PluginStyleMessagePrefix = "__BEPINEX_SPLASH_STYLE__:";
    private static float loadingBarProgress = 0f;
    public static bool ShouldClose = false;
    
    public static int PluginsProcessed { get; private set; }
    public static int PluginCount { get; private set; }
    public static string CurrentPluginMessage { get; private set; } = string.Empty;
    public static string CurrentPluginName { get; private set; } = string.Empty;
    public static string CurrentPluginAction { get; private set; } = string.Empty;
    
    public static Dictionary<SplashScreenState, string> StateToMessage { get; } = new()
    {
        { SplashScreenState.ChainloaderStarted, "Chainloader Initialized" },
        { SplashScreenState.LoadingPlugins, "Loading plugins ({0}/{1})" },
        { SplashScreenState.Done, "Launching the game!" }
    };

    public static Dictionary<SplashScreenState, string> StateToLog { get; } = new()
    {
        { SplashScreenState.ChainloaderStarted, "Chainloader initialized" },
        { SplashScreenState.LoadingPlugins, "plugins to load" },
        { SplashScreenState.Done, "Chainloader startup complete" }
    };
    
    public static SplashScreenState CurrentState { get; private set; } = SplashScreenState.ChainloaderStarted;
    
    
    public static void ProcessLogMessage(string message)
    {
        message = message.Trim();

        if (message.StartsWith(PluginStyleMessagePrefix, StringComparison.Ordinal))
        {
            ProcessPluginStyleRegistration(message[PluginStyleMessagePrefix.Length..]);
            return;
        }
        
        if (message.Contains("Chainloader startup complete"))
        {
            ShouldClose = true;
            return;
        }

        foreach (var entry in StateToLog)
        {
            if (!message.Contains(entry.Value, StringComparison.Ordinal))
                continue;
            
            SetState(entry.Key);

            if (entry.Key == SplashScreenState.LoadingPlugins)
            {
                // "x plugins to load"
                string count = message.Split(' ')[0];

                if (int.TryParse(count, out int total))
                    SetPluginProgress(PluginsProcessed, total);
            }
            else if (entry.Key == SplashScreenState.Done)
            {
                SetPluginProgress(PluginCount, PluginCount);
            }
            break;
        }

        bool isLoadingPlugin = message.StartsWith("Loading [", StringComparison.Ordinal);
        bool isSkippingPlugin = message.StartsWith("Skipping [", StringComparison.Ordinal);
        if (isLoadingPlugin || isSkippingPlugin)
        {
            int nameStart = message.IndexOf('[') + 1;
            int nameEnd = message.IndexOf(']', nameStart);
            if (nameEnd > nameStart)
            {
                string pluginName = message[nameStart..nameEnd];
                CurrentPluginName = pluginName;
                CurrentPluginAction = isSkippingPlugin ? "Skipping" : "Loading";
                Configuration.SetCurrentPluginStyle(pluginName);
                CurrentPluginMessage = $"{CurrentPluginAction}: {pluginName}";
            }

            SetPluginProgress(PluginsProcessed + 1, PluginCount);
        }
    }

    private static void ProcessPluginStyleRegistration(string payload)
    {
        System.Text.Json.JsonDocument document;
        try
        {
            document = System.Text.Json.JsonDocument.Parse(payload);
        }
        catch (System.Text.Json.JsonException exception)
        {
            Console.Error.WriteLine($"[SplashScreen] Invalid plugin style registration: {exception.Message}");
            return;
        }

        using (document)
        {
            System.Text.Json.JsonElement root = document.RootElement;
            if (root.ValueKind != System.Text.Json.JsonValueKind.Object ||
                !root.TryGetProperty("Match", out System.Text.Json.JsonElement matchElement) ||
                matchElement.ValueKind != System.Text.Json.JsonValueKind.String ||
                string.IsNullOrWhiteSpace(matchElement.GetString()) ||
                !root.TryGetProperty("Color", out System.Text.Json.JsonElement colorElement) ||
                !TryReadColor(colorElement, out Configuration.PluginColor color) ||
                !root.TryGetProperty("Bold", out System.Text.Json.JsonElement boldElement) ||
                boldElement.ValueKind is not (System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False) ||
                !root.TryGetProperty("IconPath", out System.Text.Json.JsonElement iconPathElement) ||
                iconPathElement.ValueKind is not (System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.String))
            {
                Console.Error.WriteLine("[SplashScreen] Invalid plugin style registration: missing or invalid fields.");
                return;
            }

            string match = matchElement.GetString()!;
            string? iconPath = iconPathElement.GetString();
            if (iconPath != null && !File.Exists(iconPath))
            {
                Console.Error.WriteLine($"[SplashScreen] Plugin style icon not found: {iconPath}");
                return;
            }

            Configuration.RegisterPluginStyle(match, new Configuration.PluginStyle(
                color,
                boldElement.GetBoolean(),
                iconPath));

            if (CurrentPluginName.Contains(match, StringComparison.OrdinalIgnoreCase))
                Configuration.SetCurrentPluginStyle(CurrentPluginName);
        }
    }

    private static bool TryReadColor(System.Text.Json.JsonElement element, out Configuration.PluginColor color)
    {
        color = new Configuration.PluginColor(1f, 1f, 1f, 1f);
        if (element.ValueKind != System.Text.Json.JsonValueKind.Object ||
            !element.TryGetProperty("r", out System.Text.Json.JsonElement redElement) ||
            !redElement.TryGetSingle(out float red) ||
            !element.TryGetProperty("g", out System.Text.Json.JsonElement greenElement) ||
            !greenElement.TryGetSingle(out float green) ||
            !element.TryGetProperty("b", out System.Text.Json.JsonElement blueElement) ||
            !blueElement.TryGetSingle(out float blue) ||
            !element.TryGetProperty("a", out System.Text.Json.JsonElement alphaElement) ||
            !alphaElement.TryGetSingle(out float alpha) ||
            !float.IsFinite(red) || !float.IsFinite(green) ||
            !float.IsFinite(blue) || !float.IsFinite(alpha))
            return false;

        color = new Configuration.PluginColor(
            Math.Clamp(red, 0f, 1f),
            Math.Clamp(green, 0f, 1f),
            Math.Clamp(blue, 0f, 1f),
            Math.Clamp(alpha, 0f, 1f));
        return true;
    }
    
    public static float GetLoadingBarProgress() => loadingBarProgress;
    public static void SetLoadingBarProgress(float progress) => loadingBarProgress = Math.Clamp(progress, 0f, 1f);
    private static void UpdateLoadingBarProgress()
    {
        int completed = 0;
        int total = 0;

        foreach (SplashScreenState state in Enum.GetValues<SplashScreenState>())
        {
            if (state == SplashScreenState.Done) continue;
            total++;
            if (IsCheckpointComplete(state)) completed++;
        }
        SetLoadingBarProgress(completed / (float)total);
    }
    
    public static void SetState(SplashScreenState state) 
    {
        if ((int)state > (int)CurrentState) CurrentState = state;
        Utilities.Log($"State changed to {state}. Progress: {GetLoadingBarProgress():P2}");
        UpdateLoadingBarProgress();
    }

    public static void SetPluginProgress(int processed, int total)
    {
        PluginCount = Math.Max(0, total);
        PluginsProcessed = Math.Clamp(processed, 0, PluginCount);
        Utilities.Log($"Plugin progress updated: {PluginsProcessed}/{PluginCount}. Progress: {GetLoadingBarProgress():P2}");
        UpdateLoadingBarProgress();
    }

    public static string GetMessage(SplashScreenState state)
    {
        return state == SplashScreenState.LoadingPlugins
            ? string.Format(StateToMessage[state], PluginsProcessed, PluginCount)
            : StateToMessage[state];
    }

    public static bool IsCheckpointComplete(SplashScreenState state)
    {
        int current = (int)CurrentState;
        return state switch
        {
            SplashScreenState.ChainloaderStarted => current >= (int)SplashScreenState.LoadingPlugins,
            SplashScreenState.LoadingPlugins => CurrentState == SplashScreenState.Done,
            SplashScreenState.Done => current >= (int)SplashScreenState.Done,
            _ => false
        };
    }
    
    public static void SetDebugState(SplashScreenState state)
    {
        CurrentState = state;
        UpdateLoadingBarProgress();
    }
}

public enum SplashScreenState
{
    ChainloaderStarted,
    LoadingPlugins,
    Done
}