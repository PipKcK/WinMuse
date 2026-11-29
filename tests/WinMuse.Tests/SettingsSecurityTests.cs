using WinMuse.Helpers;
using WinMuse.Models;
using WinMuse.Services;
using Xunit;

namespace WinMuse.Tests;

/// <summary>API keys are saved encrypted for this Windows account; the version 5 settings upgrade.</summary>
public class SettingsSecurityTests
{
    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "WinMuseUnitTests", "keys-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    [Fact]
    public void Protect_RoundTrips_AndIsNotPlainText()
    {
        var stored = ProtectedStringConverter.Protect("secret-key-123");
        Assert.StartsWith(ProtectedStringConverter.Prefix, stored);
        Assert.DoesNotContain("secret-key-123", stored);
        Assert.Equal("secret-key-123", ProtectedStringConverter.Unprotect(stored));
    }

    [Fact]
    public void Unprotect_PlainTextFromAnOlderVersion_IsReadAsIs()
    {
        Assert.Equal("old-plain-key", ProtectedStringConverter.Unprotect("old-plain-key"));
        Assert.Null(ProtectedStringConverter.Unprotect(null));
    }

    [Fact]
    public void Unprotect_ValueFromAnotherAccount_ReadsAsEmpty()
    {
        Assert.Null(ProtectedStringConverter.Unprotect(ProtectedStringConverter.Prefix + "bm90IGVuY3J5cHRlZA=="));
        Assert.Null(ProtectedStringConverter.Unprotect(ProtectedStringConverter.Prefix + "%%%not base64%%%"));
    }

    [Fact]
    public void SavedSettings_HoldNoKeyInPlainText_AndReadBack()
    {
        var folder = NewFolder();
        var settings = new SettingsService(new RecordingNotifier(), folder);
        settings.Set(nameof(AppSettings.AcoustIdApiKey), s => { s.AcoustIdApiKey = "acoust-1234"; s.SpotifyClientSecret = "spotify-5678"; });
        settings.Save();

        var json = File.ReadAllText(Path.Combine(folder, "settings.json"));
        Assert.DoesNotContain("acoust-1234", json);
        Assert.DoesNotContain("spotify-5678", json);

        var reread = new SettingsService(new RecordingNotifier(), folder);
        Assert.Equal("acoust-1234", reread.Current.AcoustIdApiKey);
        Assert.Equal("spotify-5678", reread.Current.SpotifyClientSecret);
    }

    [Fact]
    public void UpgradeToVersion5_EncryptsOldPlainKeys_RefreshesTheBackup_AndRetiresSystemMode()
    {
        var folder = NewFolder();
        File.WriteAllText(Path.Combine(folder, "settings.json"),
            """{ "SettingsVersion": 4, "Theme": "System", "LastFmApiKey": "plain-lastfm-key", "MusicFolders": [] }""");

        var settings = new SettingsService(new RecordingNotifier(), folder);

        Assert.Equal("plain-lastfm-key", settings.Current.LastFmApiKey);
        Assert.Equal(5, settings.Current.SettingsVersion);
        Assert.Contains(settings.Current.Theme, new[] { AppTheme.Light, AppTheme.Dark });
        Assert.DoesNotContain("plain-lastfm-key", File.ReadAllText(Path.Combine(folder, "settings.json")));
        Assert.DoesNotContain("plain-lastfm-key", File.ReadAllText(Path.Combine(folder, "settings.backup.json")));
    }
}
