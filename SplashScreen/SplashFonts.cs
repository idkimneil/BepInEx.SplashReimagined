using System.Numerics;
using Raylib_cs;

namespace BepInEx.SplashReimagined;

public static class SplashFonts
{
    private static readonly byte[] BarlowRegularBytes = LoadBarlowBytes("Barlow-Regular.ttf");
    private static readonly byte[] BarlowBoldBytes = LoadBarlowBytes("Barlow-Bold.ttf");
    private static Font barlowRegular;
    private static Font barlowBold;
    private static bool isLoaded;

    public static void Load()
    {
        barlowRegular = Raylib.LoadFontFromMemory(".ttf", BarlowRegularBytes, 48, null, 0);
        barlowBold = Raylib.LoadFontFromMemory(".ttf", BarlowBoldBytes, 48, null, 0);
        isLoaded = true;
    }

    public static void DrawText(string text, float x, float y, float fontSize, Color color, bool bold = false)
    {
        Font font = bold ? barlowBold : barlowRegular;
        Raylib.DrawTextEx(font, text, new Vector2(x, y), fontSize, 0, color);
    }

    public static float MeasureText(string text, float fontSize, bool bold = false)
    {
        Font font = bold ? barlowBold : barlowRegular;
        return Raylib.MeasureTextEx(font, text, fontSize, 0).X;
    }

    public static void Unload()
    {
        if (!isLoaded) return;
        Raylib.UnloadFont(barlowBold);
        Raylib.UnloadFont(barlowRegular);
        isLoaded = false;
    }

    public static byte[] GetBarlowRegularBytes() => BarlowRegularBytes;
    public static byte[] GetBarlowBoldBytes() => BarlowBoldBytes;

    private static byte[] LoadBarlowBytes(string filename)
    {
        using Stream stream = typeof(SplashFonts).Assembly.GetManifestResourceStream($"Assets/{filename}")
            ?? throw new FileNotFoundException($"Embedded Barlow font not found: {filename}");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
