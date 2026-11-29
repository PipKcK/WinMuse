using System.Text.Json;
using System.Text.Json.Serialization;
using WinMuse.Helpers;
using WinMuse.Models;

namespace WinMuse.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Debouncer _saveDebounce = new(TimeSpan.FromMilliseconds(600));

    public AppSettings Current { get; }
    private const int CurrentVersion = 5;

    /// <summary>Raised on the calling thread with the name of the setting that changed.</summary>
    public event Action<string>? Changed;

    private readonly INotifier _notifier;
    private readonly string _path, _backupPath, _damagedPath;

    /// <summary>Reads the settings in <paramref name="folder"/> (by default the app's data folder).</summary>
    public SettingsService(INotifier notifier, string? folder = null)
    {
        _notifier = notifier;
        folder ??= AppPaths.DataDir;
        _path = Path.Combine(folder, "settings.json");
        _backupPath = Path.Combine(folder, "settings.backup.json");
        _damagedPath = Path.Combine(folder, "settings.damaged.json");
        Current = Load();
        if (Current.EqBands is not { Length: 10 }) Current.EqBands = new float[10];

        // First run: start with the user's Music folder.
        if (!File.Exists(_path) && Current.MusicFolders.Count == 0)
        {
            var music = AppPaths.MusicFolder;
            if (!string.IsNullOrEmpty(music) && Directory.Exists(music)) Current.MusicFolders.Add(music);
            Current.Theme = WindowsTheme.IsDark() ? AppTheme.Dark : AppTheme.Light;
            Current.SettingsVersion = CurrentVersion;
            Save();
        }

        // Version 2: edits are kept in the library only, and the equalizer follows each song's genre.
        if (Current.SettingsVersion < 2)
        {
            Current.WriteMode = MetadataWriteMode.LibraryOnly;
            Current.EqMatchGenre = true;
        }
        // Version 3: changing music files is a setting of its own (off by default). Someone who had chosen to write
        // edits into file tags keeps doing so; everyone else keeps their files untouched.
        if (Current.SettingsVersion < 3)
            Current.AllowFileChanges = Current.WriteMode == MetadataWriteMode.WriteToFiles;
        // Version 4: the background image's Blur slider has a new scale (the old one was a full wash from about 10 up),
        // so the blur someone picked looks the same after the update.
        if (Current.SettingsVersion < 4)
            Current.WallpaperBlur = WallpaperBlur.AmountFromOldScale(Current.WallpaperBlur);
        // Version 5: "System default" is gone, so it becomes the mode Windows uses now. API keys are saved encrypted
        // from now on (the save below writes them so), and the backup copy is refreshed so no plain copy is left.
        if (Current.SettingsVersion < 5 && Current.Theme == AppTheme.System)
            Current.Theme = WindowsTheme.IsDark() ? AppTheme.Dark : AppTheme.Light;
        if (Current.SettingsVersion < CurrentVersion)
        {
            Current.SettingsVersion = CurrentVersion;
            Save();
            RefreshBackup();
        }
    }

    private void RefreshBackup()
    {
        try { if (File.Exists(_path)) File.Copy(_path, _backupPath, true); }
        catch (Exception ex) { AppPaths.Log("Settings backup failed: " + ex.Message); }
    }

    /// <summary>
    /// Reads settings.json. A file that reads correctly is copied to settings.backup.json, the last working copy. A
    /// damaged file is kept as settings.damaged.json (for a bug report) and the backup is used instead; with no usable
    /// backup the defaults are. Each of the three files has one fixed name and is replaced each time, so they never pile up.
    /// </summary>
    private AppSettings Load()
    {
        var path = _path;
        if (!File.Exists(path)) return new AppSettings();
        if (TryRead(path, out var current, out var error))
        {
            try { File.Copy(path, _backupPath, true); } catch (Exception ex) { AppPaths.Log("Settings backup failed: " + ex.Message); }
            return current!;
        }

        AppPaths.Log("Settings file damaged: " + error);
        try { File.Move(path, _damagedPath, true); } catch (Exception ex) { AppPaths.Log("Settings: " + ex.Message); }
        if (File.Exists(_backupPath) && TryRead(_backupPath, out var backup, out _))
        {
            try { File.Copy(_backupPath, path, true); } catch (Exception ex) { AppPaths.Log("Settings restore failed: " + ex.Message); }
            AppPaths.Log("Settings restored from the backup");
            _notifier.Show("Settings restored", "Your settings file was damaged, so the last working copy was used. Recent changes to settings may be missing.",
                NoticeSeverity.Warning);
            return backup!;
        }
        _notifier.Show("Settings reset", "Your settings file was damaged and no working copy was found, so settings are back to their defaults. Add your music folders and API keys again in Settings: your songs come back with their playlists and plays.",
            NoticeSeverity.Warning, NoticeAction.OpenLog);
        // The first-run API key dialog would cover this message: the keys are added again in Settings.
        return new AppSettings { LibraryFoldersLost = true, ApiKeysPrompted = true };
    }

    private static bool TryRead(string path, out AppSettings? settings, out string? error)
    {
        settings = null; error = null;
        try
        {
            settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json);
            if (settings == null) error = "empty";
        }
        catch (Exception ex) { error = ex.Message; }
        return settings != null;
    }

    public void Set(string name, Action<AppSettings> mutate) => Set(new[] { name }, mutate);

    /// <summary>Changes several settings at once (a theme), then says each of them changed.</summary>
    public void Set(IReadOnlyList<string> names, Action<AppSettings> mutate)
    {
        mutate(Current);
        _saveDebounce.Run(Save);
        foreach (var name in names) Changed?.Invoke(name);
    }

    public void Save()
    {
        try
        {
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Json));
            File.Move(tmp, _path, true);
        }
        catch (Exception ex) { AppPaths.Log("Settings save failed: " + ex.Message); }
    }
}
