using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using WinMuse.Helpers;
using WinMuse.Models;
using WinMuse.Services;

namespace WinMuse.ViewModels;

/// <summary>One theme as shown in a list: its name, preview, whether it's in use, and its Show on Home switch.</summary>
public sealed partial class ThemeItem : ObservableObject
{
    private readonly ThemeLibraryService _library;

    public ThemeItem(AppearanceTheme theme, ThemeLibraryService library)
    {
        Theme = theme;
        _library = library;
    }

    public AppearanceTheme Theme { get; }
    public string Id => Theme.Id;
    public string Name => Theme.Name;
    public bool IsUserTheme => !Theme.IsBuiltIn;
    /// <summary>Light, Dark and OLED are always on Home.</summary>
    public bool CanChangeShowOnHome => !Theme.IsBase;

    /// <summary>The theme's photo, or null (the preview then shows its mode's colors).</summary>
    public string? ImagePath => Theme.HasImage && File.Exists(Theme.Image) ? Theme.Image : null;

    public string ModeName => Theme.Mode switch { AppTheme.Light => "Light", AppTheme.Oled => "OLED", _ => "Dark" };

    /// <summary>The line under the name: base themes take their colors from the album art; the rest say light or dark.</summary>
    public string Subtitle => Theme.IsBase ? "Album art colors" : $"{ModeName} · {(Theme.HasImage ? "photo" : "your look")}";

    /// <summary>"Photo by Jezael Melgoza on Unsplash", or empty.</summary>
    public string CreditText => Theme.Credit is { } c ? $"Photo by {c.Author}" + (c.Source is { } s ? $" on {s}" : "") : "";
    public string? CreditUrl => Theme.Credit?.Url;
    public string LicenseText => Theme.Credit?.License ?? "";
    public bool HasCredit => Theme.Credit != null;

    [ObservableProperty] public partial bool IsActive { get; set; }

    public bool ShowOnHome
    {
        get => _library.IsOnHome(Theme);
        set { _library.SetOnHome(Theme, value); OnPropertyChanged(); }
    }

    /// <summary>The theme's name or credit changed: show them again.</summary>
    public void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>What screen readers announce for the tile.</summary>
    public override string ToString() => IsActive ? $"{Name}, in use" : Name;
}

/// <summary>
/// The themes in Settings (all of them) and in Home's Themes panel (the ones shown on Home), which one is in use, and
/// what the user can do with them: apply, save the current look, rename, credit, share and delete. Call
/// <see cref="Attach"/> while a page shows them and <see cref="Detach"/> when it goes.
/// </summary>
public sealed class ThemesViewModel
{
    private readonly ThemeLibraryService _library;
    private readonly SettingsService _settings;
    private readonly Dictionary<string, ThemeItem> _items = new();

    public ThemesViewModel(ThemeLibraryService library, SettingsService settings)
    {
        _library = library; _settings = settings;
        Refresh();
    }

    /// <summary>Every theme, built-in first.</summary>
    public ObservableCollection<ThemeItem> All { get; } = new();
    /// <summary>The themes shown on Home.</summary>
    public ObservableCollection<ThemeItem> OnHome { get; } = new();

    private bool _attached;

    public void Attach()
    {
        if (_attached) return;
        _attached = true;
        _library.Changed += Refresh;
        _settings.Changed += OnSettingChanged;
        Refresh();
    }

    public void Detach()
    {
        if (!_attached) return;
        _attached = false;
        _library.Changed -= Refresh;
        _settings.Changed -= OnSettingChanged;
    }

    // Any look setting can make another theme (or none) the one in use.
    private void OnSettingChanged(string name)
    {
        if (AppearanceTheme.SettingNames.Contains(name)) RefreshActive();
    }

    public void Refresh()
    {
        var themes = _library.All.ToList();
        foreach (var gone in _items.Keys.Except(themes.Select(t => t.Id)).ToList()) _items.Remove(gone);
        var items = themes.Select(t => _items.TryGetValue(t.Id, out var item) ? item : _items[t.Id] = new ThemeItem(t, _library)).ToList();
        Sync(All, items);
        Sync(OnHome, items.Where(i => _library.IsOnHome(i.Theme)).ToList());
        foreach (var item in items) item.Refresh();
        RefreshActive();
    }

    private void RefreshActive()
    {
        var active = _library.Active?.Id;
        foreach (var item in _items.Values) item.IsActive = item.Id == active;
    }

    private static void Sync(ObservableCollection<ThemeItem> target, IList<ThemeItem> items)
    {
        if (CollectionSync.Sync(target, items, i => i.Id)) return;
        target.Clear();
        foreach (var i in items) target.Add(i);
    }

    // ---------------- Actions ----------------

    public void Apply(ThemeItem item) => _library.Apply(item.Theme);

    /// <summary>Whether the current look has a background image (Save current look then asks who took it).</summary>
    public bool CurrentLookHasImage => _settings.Current.BackgroundMode == BackgroundMode.Wallpaper && !string.IsNullOrEmpty(_settings.Current.WallpaperPath);

    public ThemeItem SaveCurrent(string name, ImageCredit? credit) => ItemOf(_library.SaveCurrent(name, credit));
    public ThemeItem Import(string file) => ItemOf(_library.Import(file));
    public void Export(ThemeItem item, string file) => _library.Export(item.Theme, file);
    public void Rename(ThemeItem item, string name) { _library.Rename(item.Theme, name); item.Refresh(); }
    public void SetCredit(ThemeItem item, ImageCredit? credit) { _library.SetCredit(item.Theme, credit); item.Refresh(); }
    public void Delete(ThemeItem item) => _library.Delete(item.Theme);

    private ThemeItem ItemOf(AppearanceTheme theme)
    {
        Refresh();
        return _items[theme.Id];
    }
}
