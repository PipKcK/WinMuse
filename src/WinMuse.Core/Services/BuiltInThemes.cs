using WinMuse.Helpers;
using WinMuse.Models;

namespace WinMuse.Services;

/// <summary>
/// The themes that ship with the app. Light, Dark and OLED are the base themes: they set the mode and take the accent
/// and background from the album art, and can't be removed. The other twelve each pair a photo (in Assets\Themes, all
/// from Unsplash under the Unsplash License) with a full look, half of them light and half dark.
/// </summary>
public static class BuiltInThemes
{
    private const string Unsplash = "Unsplash", UnsplashLicense = "Unsplash License";

    public static readonly IReadOnlyList<AppearanceTheme> Base = new[]
    {
        BaseTheme("light", "Light", AppTheme.Light),
        BaseTheme("dark", "Dark", AppTheme.Dark),
        BaseTheme("oled", "OLED", AppTheme.Oled),
    };

    public static readonly IReadOnlyList<AppearanceTheme> Photo = new[]
    {
        // Cities
        PhotoTheme("tokyo", "Tokyo", "Tokyo.jpg", AppTheme.Dark, "#FFFF3D8B", BlurStyle.Gaussian, 35, 45, ShelfCardColor.Glass, PlayingHighlight.Rainbow, GreetingStyle.Gradient, VisualizerStyle.Mirror,
            new ImageCredit("Jezael Melgoza", "https://unsplash.com/photos/cars-in-neon-shibuya-intersection-alY6_OpdwRQ", Unsplash, UnsplashLicense)),
        PhotoTheme("new-york", "New York", "NewYork.jpg", AppTheme.Dark, "#FFF2A65A", BlurStyle.Lens, 55, 35, ShelfCardColor.Smoke, PlayingHighlight.Accent, GreetingStyle.Banner, VisualizerStyle.Bars,
            new ImageCredit("Mike Chavarri", "https://unsplash.com/photos/new-york-city-skyline-from-hoboken-kZokA2VTKn4", Unsplash, UnsplashLicense)),
        PhotoTheme("hong-kong", "Hong Kong", "HongKong.jpg", AppTheme.Dark, null, BlurStyle.Motion, 45, 40, ShelfCardColor.Slate, PlayingHighlight.Accent, GreetingStyle.None, VisualizerStyle.Line,
            new ImageCredit("Natalya Letunova", "https://unsplash.com/photos/illuminated-skyline-and-harbor-in-hong-kong-lZXyGjsRnP0", Unsplash, UnsplashLicense)),
        PhotoTheme("paris", "Paris", "Paris.jpg", AppTheme.Light, "#FF7E6BC9", BlurStyle.Gaussian, 50, 10, ShelfCardColor.Glass, PlayingHighlight.Accent, GreetingStyle.Gradient, VisualizerStyle.Bars,
            new ImageCredit("Chris Karidis", "https://unsplash.com/photos/eiffel-tower-paris-france-nnzkZNYWHaU", Unsplash, UnsplashLicense)),
        PhotoTheme("london", "London", "London.jpg", AppTheme.Light, null, BlurStyle.Frosted, 55, 15, ShelfCardColor.Elevated, PlayingHighlight.Accent, GreetingStyle.Banner, VisualizerStyle.Mirror,
            new ImageCredit("Benjamin Davies", "https://unsplash.com/photos/aerial-photography-of-london-skyline-during-daytime-Oja2ty_9ZLM", Unsplash, UnsplashLicense)),
        PhotoTheme("venice", "Venice", "Venice.jpg", AppTheme.Light, "#FFD9733E", BlurStyle.Lens, 50, 10, ShelfCardColor.Neutral, PlayingHighlight.Rainbow, GreetingStyle.Gradient, VisualizerStyle.Bars,
            new ImageCredit("Rebe Adelaida", "https://unsplash.com/photos/gondolas-on-grand-canal-in-venice-zunQwMy5B6M", Unsplash, UnsplashLicense)),
        // Nature and sky
        PhotoTheme("aurora", "Aurora", "Aurora.jpg", AppTheme.Dark, "#FF3DDC97", BlurStyle.Gaussian, 60, 30, ShelfCardColor.Tinted, PlayingHighlight.Rainbow, GreetingStyle.Gradient, VisualizerStyle.Mirror,
            new ImageCredit("Vincent Guth", "https://unsplash.com/photos/silhouette-of-trees-near-aurora-borealis-at-night-62V7ntlKgL8", Unsplash, UnsplashLicense)),
        PhotoTheme("milky-way", "Milky Way", "MilkyWay.jpg", AppTheme.Dark, "#FF9B7BFF", BlurStyle.Lens, 40, 25, ShelfCardColor.Outline, PlayingHighlight.Accent, GreetingStyle.Gradient, VisualizerStyle.Bars,
            new ImageCredit("Dns Dgn", "https://unsplash.com/photos/milky-way-on-mountains-9wH624ALFQA", Unsplash, UnsplashLicense)),
        PhotoTheme("forest", "Forest", "Forest.jpg", AppTheme.Dark, "#FF8FBF6A", BlurStyle.Frosted, 45, 40, ShelfCardColor.Smoke, PlayingHighlight.Accent, GreetingStyle.Banner, VisualizerStyle.Line,
            new ImageCredit("Sebastian Unrau", "https://unsplash.com/photos/trees-on-forest-with-sun-rays-sp-p7uuT0tw", Unsplash, UnsplashLicense)),
        PhotoTheme("ocean", "Ocean", "Ocean.jpg", AppTheme.Light, "#FF0FA3B1", BlurStyle.Gaussian, 45, 5, ShelfCardColor.Glass, PlayingHighlight.Accent, GreetingStyle.Banner, VisualizerStyle.Line,
            new ImageCredit("dharmendra sahu", "https://unsplash.com/photos/ocean-surrounded-by-island-under-blue-sky-Ia2Kjtrx8y4", Unsplash, UnsplashLicense)),
        PhotoTheme("desert", "Desert", "Desert.jpg", AppTheme.Light, "#FFC8834A", BlurStyle.Motion, 40, 10, ShelfCardColor.Tinted, PlayingHighlight.Accent, GreetingStyle.None, VisualizerStyle.Bars,
            new ImageCredit("Keith Hardy", "https://unsplash.com/photos/desert-under-clear-blue-sky-during-daytime-PP8Escz15d8", Unsplash, UnsplashLicense)),
        PhotoTheme("cherry-blossom", "Cherry Blossom", "CherryBlossom.jpg", AppTheme.Light, "#FFE5739B", BlurStyle.Frosted, 50, 5, ShelfCardColor.Glass, PlayingHighlight.Rainbow, GreetingStyle.Gradient, VisualizerStyle.Mirror,
            new ImageCredit("Mark Tegethoff", "https://unsplash.com/photos/body-of-water-beside-cherry-blossom-trees-NMLv5HQZnK4", Unsplash, UnsplashLicense)),
    };

    public static IEnumerable<AppearanceTheme> All => Base.Concat(Photo);

    /// <summary>The photographers of the built-in themes, for Settings &gt; About &gt; Credits.</summary>
    public static IReadOnlyList<Credit> PhotoCredits { get; } = Photo
        .Select(t => new Credit($"Photo by {t.Credit!.Author}", $"{t.Name} theme · {t.Credit.Source}", t.Credit.License, t.Credit.Url!))
        .ToArray();

    private static AppearanceTheme BaseTheme(string id, string name, AppTheme mode) => new()
    {
        Id = id, Name = name, IsBuiltIn = true, IsBase = true,
        Mode = mode, AccentSource = Models.AccentSource.AlbumArt, Background = BackgroundMode.AlbumArt,
    };

    /// <param name="accent">A color picked from the photo; null takes the accent from the album art.</param>
    private static AppearanceTheme PhotoTheme(string id, string name, string file, AppTheme mode, string? accent, BlurStyle blurStyle, double blur, double dim,
        ShelfCardColor cards, PlayingHighlight highlight, GreetingStyle greeting, VisualizerStyle visualizer, ImageCredit credit) => new()
    {
        Id = id, Name = name, IsBuiltIn = true,
        Mode = mode,
        AccentSource = accent == null ? Models.AccentSource.AlbumArt : Models.AccentSource.Custom, CustomAccent = accent,
        Background = BackgroundMode.Wallpaper, Image = Path.Combine(AppPaths.AssetsDir, "Themes", file),
        BlurStyle = blurStyle, Blur = blur, Dim = dim,
        CardStyle = cards, Highlight = highlight, Greeting = greeting, Visualizer = visualizer,
        Credit = credit,
    };
}
