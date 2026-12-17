namespace v2rayN.Desktop.Common;

public static class AppBuilderExtension
{
    private static readonly string DefaultFontFamilyName =
        Path.Combine(Global.AvaAssets, "Fonts#Inter");

    // V2pn: in a folder of its own. Avalonia loads every font of an embedded folder the first time one of
    // them is used, so beside Inter this 10 MB font was read into memory at every start.
    public static readonly string CjkFontFamilyName =
        Path.Combine(Global.AvaAssets, "Cjk#Noto Sans SC");

    /// <summary>
    /// Windows and macOS draw Chinese, Japanese and Korean with their own fonts (Microsoft YaHei, PingFang and others),
    /// which the system fallback finds; a Linux may have none. Where this is false the font is never read: named as a
    /// fallback, it was held in memory twice, 21 MB, from the first text on.
    /// </summary>
    public static bool BundlesCjk => !OperatingSystem.IsWindows() && !OperatingSystem.IsMacOS();

    public static AppBuilder WithFontByDefault(this AppBuilder appBuilder)
    {
        var fallbacks = new List<FontFallback>();

        if (BundlesCjk)
        {
            fallbacks.Add(new FontFallback
            {
                FontFamily = new FontFamily(CjkFontFamilyName)
            });
        }

        if (OperatingSystem.IsWindows())
        {
            AddFontFallback(fallbacks, "Segoe UI Emoji");
            AddFontFallback(fallbacks, "Segoe UI Symbol");
        }
        // V2pn: macOS is not told which font has the emoji. A fallback named here is asked for in the weight of the text
        // around it; Apple Color Emoji has one weight, so Avalonia made the bolder ones itself, each from a copy of the
        // whole font file in memory: one emoji in a server's name cost two copies of 183 MB for as long as V2pn ran.
        // The system's own match finds the same fonts and takes them as they are.
        else if (OperatingSystem.IsLinux())
        {
            AddFontFallback(fallbacks, "Noto Color Emoji");
            AddFontFallback(fallbacks, "Noto Sans Symbols");
        }

        return appBuilder.With(new FontManagerOptions
        {
            DefaultFamilyName = DefaultFontFamilyName,
            FontFallbacks = fallbacks.ToArray()
        });
    }

    private static void AddFontFallback(List<FontFallback> fallbacks, string fontFamilyName)
    {
        fallbacks.Add(new FontFallback
        {
            FontFamily = new FontFamily(fontFamilyName)
        });
    }
}
