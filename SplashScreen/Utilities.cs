using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;
using Color = Raylib_cs.Color;
using Rectangle = Raylib_cs.Rectangle;

namespace BepInEx.SplashReimagined;

public static class Utilities
{
    private static float displayedBarProgress;
    
    private static readonly SplashScreenState[] Checkpoints =
    {
        SplashScreenState.ChainloaderStarted,
        SplashScreenState.LoadingPlugins,
        SplashScreenState.Done
    };
    
    public static void DrawImage(Texture2D texture, float x, float y, float width, float height, bool flip = false)
    {
        Rectangle source = new(0, 0, flip ? -texture.Width : texture.Width, texture.Height);
        Rectangle destination = new(x, y, width, height);
        Raylib.DrawTexturePro(texture, source, destination, Vector2.Zero, 0, Color.White);
    }

    public static void ScaleImage(Texture2D texture, float x, float y, float maxWidth, float maxHeight, bool flip = false)
    {
        float scale = MathF.Min(
            1f,
            MathF.Min(
                maxWidth / texture.Width,
                maxHeight / texture.Height));

        DrawImage(texture, x, y, texture.Width * scale, texture.Height * scale, flip);
    }

    public static void ScaleImage(Texture2D texture, Rectangle bounds, float scaleFactor = 1f, bool flip = false)
    {
        float scale = MathF.Min(
            1f,
            MathF.Min(
                bounds.Width / texture.Width,
                bounds.Height / texture.Height)) * scaleFactor;
        float width = texture.Width * scale;
        float height = texture.Height * scale;

        DrawImage(
            texture,
            bounds.X + (bounds.Width - width) / 2,
            bounds.Y + (bounds.Height - height) / 2,
            width,
            height,
            flip);
    }
    
    public static void DrawButton(Texture2D inactive, Texture2D active, Rectangle bounds, string url, ref bool wasHovered)
    {
        bool hovered = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), bounds);
        Texture2D texture = hovered ? active : inactive;
        Raylib.DrawTexturePro(texture, new Rectangle(0, 0, texture.Width, texture.Height), bounds, Vector2.Zero, 0, Color.White);
        
        if (hovered && !wasHovered && Raylib.IsAudioDeviceReady())
            Raylib.PlaySound(Textures.HoverSound);

        wasHovered = hovered;

        if (!hovered || !Raylib.IsMouseButtonPressed(MouseButton.Left)) return;
        Log($"Opening URL: {url}");
        if (Raylib.IsAudioDeviceReady()) Raylib.PlaySound(Textures.ClickSound);
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    public static bool DrawCloseButton(ref bool wasHovered)
    {
        Rectangle bounds = new(12, 6, 48, 48);
        bool hovered = Raylib.CheckCollisionPointRec(Raylib.GetMousePosition(), bounds);
        Color tint = hovered ? new Color(200, 200, 200, 255) : Color.White;
        Raylib.DrawTexturePro(
            Textures.CloseButton,
            new Rectangle(0, 0, Textures.CloseButton.Width, Textures.CloseButton.Height),
            bounds,
            Vector2.Zero,
            0,
            tint);

        if (hovered && !wasHovered)
            Raylib.PlaySound(Textures.HoverSound);

        wasHovered = hovered;
        if (!hovered || !Raylib.IsMouseButtonPressed(MouseButton.Left))
            return false;

        Raylib.PlaySound(Textures.ClickSound);
        return true;
    }

    public static bool IsInteractiveArea(Vector2 position, bool connectedToGame)
    {
        if (Raylib.CheckCollisionPointRec(position, new Rectangle(12, 6, 48, 48)))
            return true;

        return connectedToGame &&
               (Raylib.CheckCollisionPointRec(position, new Rectangle(70, 40, 90, 90)) ||
                Raylib.CheckCollisionPointRec(position, new Rectangle(160, 40, 90, 90)) ||
                (SplashScreenProgram.GameDir != string.Empty &&
                 Directory.Exists(SplashScreenProgram.GameDir) &&
                 Raylib.CheckCollisionPointRec(position, new Rectangle(250, 40, 90, 90))));
    }
    
    public static void DrawLoadingBar(float progress)
    {
        const int barWidth = 660;
        const int barHeight = 60;

        int x = (SplashScreenProgram.SplashWidth - barWidth) / 2;
        int y = (SplashScreenProgram.SplashHeight - barHeight) - 50;

        progress = Math.Clamp(progress, 0f, 1f);
        
        // lerping looks more cool than just cutting
        float blend = 1f - MathF.Exp(-8f * Raylib.GetFrameTime());
        displayedBarProgress += (progress - displayedBarProgress) * blend;

        if (MathF.Abs(progress - displayedBarProgress) < 0.001f)
            displayedBarProgress = progress;

        DrawImage(Textures.Progressbar, x, y, barWidth, barHeight);

        if (!string.IsNullOrEmpty(StateManager.CurrentPluginMessage))
        {
            Configuration.PluginStyle style = Configuration.CurrentPluginStyle;
            float textX = x;
            string action = $"{StateManager.CurrentPluginAction}: ";
            SplashFonts.DrawText(action, textX, y - 28, 20, Color.White);
            textX += SplashFonts.MeasureText(action, 20) + 4;

            string pluginName = StateManager.CurrentPluginName;
            SplashFonts.DrawText(pluginName, textX, y - 28, 20, ToRaylibColor(style.Color), style.Bold);

            Texture2D icon = Textures.CurrentPluginIcon;
            float iconX = textX + SplashFonts.MeasureText(pluginName, 20, style.Bold) + 4;
            if (icon.Id != 0 && iconX + 22 <= x + barWidth)
                DrawImage(icon, iconX, y - 26, 22, 22);
        }

        int width = (int)(barWidth * displayedBarProgress);

        if (width > 0)
        {
            Raylib.BeginScissorMode(x, y, width, barHeight);
            DrawImage(Textures.ProgressbarMask, x, y, barWidth, barHeight);
            Raylib.EndScissorMode();
        }
    }

    private static Color ToRaylibColor(Configuration.PluginColor color) => new(
        ToByte(color.Red),
        ToByte(color.Green),
        ToByte(color.Blue),
        ToByte(color.Alpha));

    private static byte ToByte(float channel) =>
        (byte)MathF.Round(Math.Clamp(channel, 0f, 1f) * byte.MaxValue);
    
    public static void DrawCheckpoints()
    {
        for (int i = 0; i < Checkpoints.Length + 1; i++)
        {
            if (i == 0)
            {
                int y = 140;
                SplashFonts.DrawText($"{Configuration.GameName} is Loading.", 70, y, 30, Color.White, bold: true);
            }
            else
            {
                SplashScreenState state = Checkpoints[i - 1];
                int y = 140 + i * 40;
            
                Texture2D icon = StateManager.IsCheckpointComplete(state) ? Textures.Checkmark : Textures.X;
                DrawImage(icon, 70, y - 3, 27, 27);
                SplashFonts.DrawText(StateManager.GetMessage(state), 110, y, 20, Color.White);
            }
        }
    }
    
    public static bool IsWine()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        if (!NativeLibrary.TryLoad("ntdll.dll", out var handle))
            return false;

        try
        {
            return NativeLibrary.TryGetExport(
                handle, "wine_get_version", out _);
        }
        finally
        {
            NativeLibrary.Free(handle);
        }
    }

    public static void DeletePreviousLogFile()
    {
        if (!SplashScreenProgram.WriteLogs) return;
        string logFile = Configuration.GetBasePath() + Path.DirectorySeparatorChar + "splash.log";
        try
        {
            if (File.Exists(logFile))
                File.Delete(logFile);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Failed to delete previous log file: {e.Message}");
        }
    }
    
    public static void Log(string message)
    {
        if (!SplashScreenProgram.WriteLogs) return;
        string logFile = Configuration.GetBasePath() + Path.DirectorySeparatorChar + "splash.log";
        try
        {
            File.AppendAllText(logFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Failed to write to log file: {e.Message}");
        }
    }
    
    public static void LogError(string message, Exception exception)
    {
        if (!SplashScreenProgram.WriteLogs) return;
        string logFile = Configuration.GetBasePath() + Path.DirectorySeparatorChar + "splash.log";
        try
        {
            File.AppendAllText(logFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] ERROR: {message}{Environment.NewLine}{exception}{Environment.NewLine}");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"Failed to write to log file: {e.Message}");
        }
    }
}