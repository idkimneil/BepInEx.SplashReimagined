#nullable enable

using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using BepInExLogger = BepInEx.Logging.Logger;

namespace BepInEx.SplashReimagined;

public class SplashManager
{
    private const string PluginStyleMessagePrefix = "__BEPINEX_SPLASH_STYLE__:";
    private static readonly JsonSerializerOptions PluginStyleJsonOptions = CreatePluginStyleJsonOptions();

    private static readonly ManualLogSource console = BepInExLogger.CreateLogSource("SplashScreen");
    
    private static readonly ConcurrentQueue<string> MessageQueue = new();
    private static Process? splashProcess;
    private static volatile bool isFinished;
    
    public static void Setup()
    {
        var assemblyLocation = typeof(SplashManager).Assembly.Location;
        var assemblyDirectory = Path.GetDirectoryName(assemblyLocation) ?? Path.Combine(Paths.PatcherPluginPath, "ThetaHalo.BepInExSplash");

        var runtimeDirectory = Path.GetFullPath(Path.Combine(assemblyDirectory, "..", "ThetaHalo.BepInExSplash"));
        const string executableName = "ThetaHalo.BepInExSplash.exe";
        var exePath = Path.Combine(runtimeDirectory, executableName);
        if (!File.Exists(exePath))
            exePath = Path.Combine(assemblyDirectory, "runtime", executableName);
        if (!File.Exists(exePath))
            exePath = Path.Combine(assemblyDirectory, executableName);

        if (!File.Exists(exePath))
        {
            exePath = Path.Combine(assemblyDirectory, "SplashScreen.exe");
            if (!File.Exists(exePath))
                throw new FileNotFoundException($"Splash executable not found at {exePath}");
        }
        
        console.LogDebug("Starting main splash exe at path " + exePath);
        
        var proc = new ProcessStartInfo(exePath)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        proc.ArgumentList.Add("--config-dir");
        proc.ArgumentList.Add(Paths.BepInExRootPath);
        proc.ArgumentList.Add(Environment.ProcessId.ToString());
        
        Process process = Process.Start(proc)
            ?? throw new InvalidOperationException("Failed to start the splash screen process.");
        splashProcess = process;
        
        new Thread(() => CommunicationThread(process)) { IsBackground = true }.Start();
    }
    
    public static void SendMessage(string message)
    {
        if (isFinished) return;
        MessageQueue.Enqueue(message);
    }

    /// <summary>
    /// Registers a color and optional PNG icon for plugins whose BepInEx name contains
    /// <paramref name="pluginNameMatch"/>. The icon is shown after the name.
    /// </summary>
    public static void RegisterPluginStyle(
        string pluginNameMatch,
        Color color,
        string? iconPath = null,
        bool bold = false)
    {
        if (string.IsNullOrWhiteSpace(pluginNameMatch))
            throw new ArgumentException("A plugin name match is required.", nameof(pluginNameMatch));
        pluginNameMatch = pluginNameMatch.Trim();

        color = new Color(
            ClampChannel(color.r, nameof(color)),
            ClampChannel(color.g, nameof(color)),
            ClampChannel(color.b, nameof(color)),
            ClampChannel(color.a, nameof(color)));

        if (iconPath != null)
        {
            iconPath = Path.GetFullPath(iconPath);
            if (!string.Equals(Path.GetExtension(iconPath), ".png", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Plugin style icons must be PNG files.", nameof(iconPath));
            if (!File.Exists(iconPath))
                throw new FileNotFoundException("Plugin style icon was not found.", iconPath);
        }

        if (isFinished || splashProcess == null)
        {
            console.LogWarning("Could not register plugin style because the splash screen is not running.");
            return;
        }

        string registration = JsonSerializer.Serialize(
            new PluginStyleRegistration(pluginNameMatch, color, bold, iconPath),
            PluginStyleJsonOptions);
        SendMessage(PluginStyleMessagePrefix + registration);
    }

    private static float ClampChannel(float value, string parameterName)
    {
        if (!float.IsFinite(value))
            throw new ArgumentOutOfRangeException(parameterName, "Color channels must be finite values.");

        return Math.Clamp(value, 0f, 1f);
    }

    private static JsonSerializerOptions CreatePluginStyleJsonOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new UnityColorJsonConverter());
        return options;
    }

    private static void CommunicationThread(Process process)
    {
        try
        {
            process.OutputDataReceived += (_, _) => { };
            process.ErrorDataReceived += (_, args) =>
            {
                if (args.Data != null)
                    console.LogError($"[Splash] {args.Data}");
            };

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            process.StandardInput.AutoFlush = false;

            while (!process.HasExited)
            {
                bool wroteMessages = false;
                while (MessageQueue.TryDequeue(out string? message))
                {
                    if (message != null) 
                        process.StandardInput.WriteLine(message.Replace("\r", "").Replace("\n", " "));
                    wroteMessages = true;
                }

                if (wroteMessages) process.StandardInput.Flush();
                Thread.Sleep(50);
            }
        }
        catch (Exception exception)
        {
            console.LogWarning($"Splash ended: {exception.Message}");
        }
        finally
        {
            splashProcess = null;
            isFinished = true;
            process.Dispose();
        }
    }

    private sealed record PluginStyleRegistration(
        string Match,
        Color Color,
        bool Bold,
        string? IconPath);

    private sealed class UnityColorJsonConverter : JsonConverter<Color>
    {
        public override Color Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using JsonDocument document = JsonDocument.ParseValue(ref reader);
            JsonElement value = document.RootElement;
            return new Color(
                value.GetProperty("r").GetSingle(),
                value.GetProperty("g").GetSingle(),
                value.GetProperty("b").GetSingle(),
                value.GetProperty("a").GetSingle());
        }

        public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("r", value.r);
            writer.WriteNumber("g", value.g);
            writer.WriteNumber("b", value.b);
            writer.WriteNumber("a", value.a);
            writer.WriteEndObject();
        }
    }
}