using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using WinMuse.Helpers;
using WinMuse.Models;

namespace WinMuse.Services;

/// <summary>
/// Themes: the built-in ones and the user's (saved from the current look, or imported from a file). Applying a theme
/// sets its parts of the appearance settings in one step; the active theme is the one the settings currently match,
/// so changing any setting by hand simply makes no theme active. A user theme's image is a copy in the data folder's
/// Themes folder, so it stays when the background image is changed. Themes are shared as .musictheme files: a zip of
/// theme.json and the image.
/// </summary>
public sealed class ThemeLibraryService
{
    public const string FileExtension = ".musictheme";
    public const int MaxNameLength = 40;
    private const string ThemeEntry = "theme.json";
    private const long MaxImageBytes = 40 * 1024 * 1024;
    private static readonly string[] ImageTypes = { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly SettingsService _settings;
    private readonly string _folder;

    /// <param name="folder">Where user themes keep their images; by default the data folder's Themes folder.</param>
    public ThemeLibraryService(SettingsService settings, string? folder = null)
    {
        _settings = settings;
        _folder = folder ?? Path.Combine(AppPaths.DataDir, "Themes");
    }

    /// <summary>A theme was added, renamed, removed, or shown on or hidden from Home.</summary>
    public event Action? Changed;

    private AppSettings S => _settings.Current;

    public IReadOnlyList<AppearanceTheme> UserThemes => S.UserThemes;
    public IEnumerable<AppearanceTheme> All => BuiltInThemes.All.Concat(S.UserThemes);
    public AppearanceTheme? Find(string id) => All.FirstOrDefault(t => t.Id == id);

    /// <summary>
    /// The theme the settings look like now, or null (the user changed something since). Full themes are checked
    /// before the base ones, which set only the mode, accent and background and would match many looks.
    /// </summary>
    public AppearanceTheme? Active =>
        S.UserThemes.Concat(BuiltInThemes.Photo).Concat(BuiltInThemes.Base).FirstOrDefault(t => t.Matches(S));

    public void Apply(AppearanceTheme theme) => _settings.Set(AppearanceTheme.SettingNames, theme.ApplyTo);

    // ---------------- Home ----------------

    /// <summary>Base themes are always on Home; other built-in themes are until hidden, the user's once shown.</summary>
    public bool IsOnHome(AppearanceTheme theme) =>
        theme.IsBase || (S.ThemesOnHome.TryGetValue(theme.Id, out var shown) ? shown : theme.IsBuiltIn);

    public IEnumerable<AppearanceTheme> OnHome => All.Where(IsOnHome);

    public void SetOnHome(AppearanceTheme theme, bool shown)
    {
        if (theme.IsBase || IsOnHome(theme) == shown) return;
        Save(nameof(AppSettings.ThemesOnHome), s => s.ThemesOnHome[theme.Id] = shown);
    }

    // ---------------- The user's themes ----------------

    /// <summary>Saves the current look as a new theme (not on Home until the user shows it there).</summary>
    public AppearanceTheme SaveCurrent(string name, ImageCredit? credit)
    {
        var theme = AppearanceTheme.Capture(S, NewId(), CleanName(name));
        if (theme.Image != null)
        {
            theme.Image = CopyImage(theme.Image, theme.Id);
            if (theme.Image == null) DropImage(theme); // the background image is gone: keep the rest of the look
        }
        theme.Credit = theme.Image != null ? Clean(credit) : null;
        Save(nameof(AppSettings.UserThemes), s => s.UserThemes.Add(theme));
        return theme;
    }

    public void Rename(AppearanceTheme theme, string name)
    {
        RequireUserTheme(theme);
        Save(nameof(AppSettings.UserThemes), _ => theme.Name = CleanName(name));
    }

    /// <summary>Who took the theme's photo; null removes the credit.</summary>
    public void SetCredit(AppearanceTheme theme, ImageCredit? credit)
    {
        RequireUserTheme(theme);
        Save(nameof(AppSettings.UserThemes), _ => theme.Credit = Clean(credit));
    }

    /// <summary>Removes a user theme and its image (kept while it is still the background).</summary>
    public void Delete(AppearanceTheme theme)
    {
        RequireUserTheme(theme);
        Save(nameof(AppSettings.UserThemes), s =>
        {
            s.UserThemes.Remove(theme);
            s.ThemesOnHome.Remove(theme.Id);
        });
        if (theme.Image is { } image && IsOwnImage(image) && !string.Equals(image, S.WallpaperPath, StringComparison.OrdinalIgnoreCase))
            try { File.Delete(image); } catch (Exception ex) { AppPaths.Log("Theme image delete: " + ex.Message); }
    }

    // ---------------- Sharing ----------------

    /// <summary>Writes <paramref name="theme"/> to a .musictheme file: theme.json and, when it has one, its image.</summary>
    public void Export(AppearanceTheme theme, string file)
    {
        var shared = JsonSerializer.Deserialize<AppearanceTheme>(JsonSerializer.Serialize(theme, Json), Json)!;
        string? imageEntry = theme.HasImage && File.Exists(theme.Image) ? "image" + Path.GetExtension(theme.Image).ToLowerInvariant() : null;
        shared.Image = imageEntry;
        using var zip = ZipFile.Open(file, ZipArchiveMode.Create);
        using (var writer = new StreamWriter(zip.CreateEntry(ThemeEntry).Open()))
            writer.Write(JsonSerializer.Serialize(shared, Json));
        if (imageEntry != null) zip.CreateEntryFromFile(theme.Image!, imageEntry, CompressionLevel.NoCompression);
    }

    /// <summary>
    /// Adds the theme in a .musictheme file as a new user theme. Only theme.json and the image it names are read; paths
    /// inside the file are never used. Throws <see cref="InvalidDataException"/> when the file isn't a theme.
    /// </summary>
    public AppearanceTheme Import(string file)
    {
        using var zip = ZipFile.OpenRead(file);
        var entry = zip.GetEntry(ThemeEntry) ?? throw new InvalidDataException("This file isn't a theme (it has no theme.json).");
        AppearanceTheme theme;
        try
        {
            using var reader = new StreamReader(entry.Open());
            theme = JsonSerializer.Deserialize<AppearanceTheme>(reader.ReadToEnd(), Json) ?? throw new InvalidDataException("The theme is empty.");
        }
        catch (JsonException ex) { throw new InvalidDataException("The theme's settings can't be read. " + ex.Message, ex); }

        theme.Id = NewId();
        theme.Name = CleanName(theme.Name);
        theme.Credit = Clean(theme.Credit);
        var image = theme.Image is { } name ? zip.GetEntry(Path.GetFileName(name)) : null;
        if (image != null && ImageTypes.Contains(Path.GetExtension(image.Name).ToLowerInvariant()) && image.Length <= MaxImageBytes)
        {
            Directory.CreateDirectory(_folder);
            theme.Image = Path.Combine(_folder, theme.Id + Path.GetExtension(image.Name).ToLowerInvariant());
            image.ExtractToFile(theme.Image);
        }
        else DropImage(theme); // no usable image: the theme keeps the rest of its look
        Save(nameof(AppSettings.UserThemes), s => s.UserThemes.Add(theme));
        return theme;
    }

    // ---------------- Helpers ----------------

    private void Save(string setting, Action<AppSettings> change)
    {
        _settings.Set(setting, change);
        Changed?.Invoke();
    }

    private static string NewId() => "user-" + Guid.NewGuid().ToString("N")[..12];

    /// <summary>A theme without its image shows the album art behind the app instead.</summary>
    private static void DropImage(AppearanceTheme theme)
    {
        theme.Image = null;
        theme.Credit = null;
        theme.Blur = null; theme.BlurStyle = null; theme.Dim = null;
        if (theme.Background == BackgroundMode.Wallpaper) theme.Background = BackgroundMode.AlbumArt;
    }

    private static void RequireUserTheme(AppearanceTheme theme)
    {
        if (theme.IsBuiltIn) throw new InvalidOperationException("Built-in themes can't be changed.");
    }

    /// <summary>A theme's name as shown: trimmed, at most <see cref="MaxNameLength"/> characters, never empty.</summary>
    public static string CleanName(string? name)
    {
        var clean = (name ?? "").Trim();
        if (clean.Length > MaxNameLength) clean = clean[..MaxNameLength].TrimEnd();
        return clean.Length > 0 ? clean : "My theme";
    }

    /// <summary>A credit with its text trimmed; null when it names nobody. Only web links are kept.</summary>
    private static ImageCredit? Clean(ImageCredit? credit)
    {
        if (credit == null || string.IsNullOrWhiteSpace(credit.Author)) return null;
        static string? Text(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        return new ImageCredit(credit.Author.Trim(), WebLink.Clean(credit.Url ?? ""), Text(credit.Source), Text(credit.License));
    }

    private bool IsOwnImage(string path) =>
        Path.GetFullPath(path).StartsWith(Path.GetFullPath(_folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private string? CopyImage(string source, string id)
    {
        if (!File.Exists(source)) return null;
        Directory.CreateDirectory(_folder);
        var target = Path.Combine(_folder, id + Path.GetExtension(source).ToLowerInvariant());
        File.Copy(source, target, overwrite: true);
        return target;
    }
}
