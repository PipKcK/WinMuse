using System.Text.Json.Serialization;

namespace WinMuse.Models;

/// <summary>Who took a theme's photo, and where it comes from: shown when a theme is opened, and in Credits.</summary>
public sealed record ImageCredit(string Author, string? Url = null, string? Source = null, string? License = null);

/// <summary>
/// A named look: theme mode, accent, background, cards, highlight, greeting and visualizer, applied together.
/// Every part is optional: a theme sets only the parts it has (Light, Dark and OLED set the mode and bring the accent
/// and background back to the album art, as before) and leaves the rest as the user had it. Built-in themes are
/// defined in <see cref="Services.BuiltInThemes"/>; the user's are saved in settings and can be shared as files.
/// </summary>
public sealed class AppearanceTheme
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>Ships with the app (can't be renamed or deleted).</summary>
    [JsonIgnore] public bool IsBuiltIn { get; init; }
    /// <summary>Light, Dark and OLED: always on Home, without a Show on Home switch.</summary>
    [JsonIgnore] public bool IsBase { get; init; }

    public AppTheme? Mode { get; set; }
    public AccentSource? AccentSource { get; set; }
    public string? CustomAccent { get; set; }
    public BackgroundMode? Background { get; set; }
    /// <summary>The background image: a file in the app (built-in themes) or in the data folder's Themes folder.</summary>
    public string? Image { get; set; }
    public double? Blur { get; set; }
    public BlurStyle? BlurStyle { get; set; }
    public double? Dim { get; set; }
    public double? Intensity { get; set; }
    public bool? Animate { get; set; }
    public string? GradientColor1 { get; set; }
    public string? GradientColor2 { get; set; }
    public string? GradientColor3 { get; set; }
    public ShelfCardColor? CardStyle { get; set; }
    public PlayingHighlight? Highlight { get; set; }
    public GreetingStyle? Greeting { get; set; }
    public VisualizerStyle? Visualizer { get; set; }

    public ImageCredit? Credit { get; set; }

    /// <summary>The settings a theme can change, for the change notifications when one is applied.</summary>
    public static readonly IReadOnlyList<string> SettingNames = new[]
    {
        nameof(AppSettings.Theme), nameof(AppSettings.AccentSource), nameof(AppSettings.CustomAccent), nameof(AppSettings.BackgroundMode),
        nameof(AppSettings.WallpaperPath), nameof(AppSettings.WallpaperBlur), nameof(AppSettings.WallpaperBlurStyle), nameof(AppSettings.WallpaperDim),
        nameof(AppSettings.BackgroundIntensity), nameof(AppSettings.AnimateBackground), nameof(AppSettings.GradientColor1),
        nameof(AppSettings.GradientColor2), nameof(AppSettings.GradientColor3), nameof(AppSettings.ShelfCardColor),
        nameof(AppSettings.PlayingHighlight), nameof(AppSettings.GreetingStyle), nameof(AppSettings.VisualizerStyle),
    };

    /// <summary>Sets the parts this theme has.</summary>
    public void ApplyTo(AppSettings s)
    {
        if (Mode is { } mode) s.Theme = mode;
        if (AccentSource is { } accent) s.AccentSource = accent;
        if (CustomAccent is { } custom) s.CustomAccent = custom;
        if (Background is { } background) s.BackgroundMode = background;
        if (Image is { } image) s.WallpaperPath = image;
        if (Blur is { } blur) s.WallpaperBlur = blur;
        if (BlurStyle is { } blurStyle) s.WallpaperBlurStyle = blurStyle;
        if (Dim is { } dim) s.WallpaperDim = dim;
        if (Intensity is { } intensity) s.BackgroundIntensity = intensity;
        if (Animate is { } animate) s.AnimateBackground = animate;
        if (GradientColor1 is { } g1) s.GradientColor1 = g1;
        if (GradientColor2 is { } g2) s.GradientColor2 = g2;
        if (GradientColor3 is { } g3) s.GradientColor3 = g3;
        if (CardStyle is { } card) s.ShelfCardColor = card;
        if (Highlight is { } highlight) s.PlayingHighlight = highlight;
        if (Greeting is { } greeting) s.GreetingStyle = greeting;
        if (Visualizer is { } visualizer) s.VisualizerStyle = visualizer;
    }

    /// <summary>Whether the settings look like this theme: every part it has is set that way.</summary>
    public bool Matches(AppSettings s) =>
        Same(Mode, s.Theme) && Same(AccentSource, s.AccentSource) && Same(Background, s.BackgroundMode)
        && SameText(CustomAccent, s.CustomAccent) && SameText(Image, s.WallpaperPath)
        && SameNumber(Blur, s.WallpaperBlur) && Same(BlurStyle, s.WallpaperBlurStyle) && SameNumber(Dim, s.WallpaperDim)
        && SameNumber(Intensity, s.BackgroundIntensity) && Same(Animate, s.AnimateBackground)
        && SameText(GradientColor1, s.GradientColor1) && SameText(GradientColor2, s.GradientColor2) && SameText(GradientColor3, s.GradientColor3)
        && Same(CardStyle, s.ShelfCardColor) && Same(Highlight, s.PlayingHighlight) && Same(Greeting, s.GreetingStyle) && Same(Visualizer, s.VisualizerStyle);

    /// <summary>
    /// A theme of the current look (Save current look), with only the parts that show: no blur without an image, no
    /// gradient colors without a gradient. The image is the current one; the caller copies it somewhere the theme owns.
    /// </summary>
    public static AppearanceTheme Capture(AppSettings s, string id, string name)
    {
        bool image = s.BackgroundMode == BackgroundMode.Wallpaper && !string.IsNullOrEmpty(s.WallpaperPath);
        bool gradient = s.BackgroundMode == BackgroundMode.Gradient;
        bool ambient = s.BackgroundMode is BackgroundMode.AlbumArt or BackgroundMode.Gradient;
        return new AppearanceTheme
        {
            Id = id, Name = name,
            Mode = s.Theme, AccentSource = s.AccentSource, Background = s.BackgroundMode,
            CustomAccent = s.AccentSource == Models.AccentSource.Custom ? s.CustomAccent : null,
            Image = image ? s.WallpaperPath : null,
            Blur = image ? s.WallpaperBlur : null, BlurStyle = image ? s.WallpaperBlurStyle : null, Dim = image ? s.WallpaperDim : null,
            Intensity = ambient ? s.BackgroundIntensity : null, Animate = ambient ? s.AnimateBackground : null,
            GradientColor1 = gradient ? s.GradientColor1 : null, GradientColor2 = gradient ? s.GradientColor2 : null, GradientColor3 = gradient ? s.GradientColor3 : null,
            CardStyle = s.ShelfCardColor, Highlight = s.PlayingHighlight, Greeting = s.GreetingStyle, Visualizer = s.VisualizerStyle,
        };
    }

    /// <summary>Whether the theme shows a photo behind the app.</summary>
    [JsonIgnore] public bool HasImage => Background == BackgroundMode.Wallpaper && !string.IsNullOrEmpty(Image);

    private static bool Same<T>(T? wanted, T actual) where T : struct => wanted is null || EqualityComparer<T>.Default.Equals(wanted.Value, actual);
    private static bool SameNumber(double? wanted, double actual) => wanted is null || Math.Abs(wanted.Value - actual) < 0.5;
    private static bool SameText(string? wanted, string? actual) => wanted is null || string.Equals(wanted, actual, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Name;
}
