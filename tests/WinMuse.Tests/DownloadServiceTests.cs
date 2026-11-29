using WinMuse.Models;
using Xunit;

namespace WinMuse.Tests;

/// <summary>The download service's rules: songs only go into a library folder, and every part must be in place.</summary>
public class DownloadServiceTests
{
    private static TestApp WithFolders(params string[] names)
    {
        var app = new TestApp();
        var folders = names.Select(n => Directory.CreateDirectory(Path.Combine(app.Folder, n)).FullName).ToList();
        app.Settings.Set(nameof(AppSettings.MusicFolders), s => s.MusicFolders = folders);
        return app;
    }

    [Fact]
    public void DefaultFolder_IsTheLastChosenLibraryFolder_ElseTheFirst()
    {
        var app = WithFolders("A", "B");
        Assert.Equal(app.Settings.Current.MusicFolders[0], app.Download.DefaultFolder);
        app.Download.SetDefaultFolder(app.Settings.Current.MusicFolders[1]);
        Assert.Equal(app.Settings.Current.MusicFolders[1], app.Download.DefaultFolder);

        // A folder that is no longer in the library isn't used.
        app.Settings.Set(nameof(AppSettings.MusicFolders), s => s.MusicFolders.RemoveAt(1));
        Assert.Equal(app.Settings.Current.MusicFolders[0], app.Download.DefaultFolder);
    }

    [Fact]
    public void NoLibraryFolders_NoDefaultFolder()
    {
        var app = WithFolders();
        Assert.Null(app.Download.DefaultFolder);
        Assert.False(app.Download.IsReady);
    }

    [Theory]
    [InlineData("", "NO_URL")]
    [InlineData("not a link", "INVALID_URL")]
    public async Task Run_RejectsMissingOrInvalidLinks(string url, string code)
    {
        var app = WithFolders("A");
        var result = await app.Download.RunAsync(url, app.Settings.Current.MusicFolders[0], playlist: false, null, CancellationToken.None);
        Assert.False(result.Success);
        Assert.Equal(code, result.Code);
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc&list=PL123&index=2", true)]
    [InlineData("https://www.youtube.com/playlist?list=PL123", true)]
    [InlineData("https://www.youtube.com/watch?v=abc", false)]
    [InlineData("https://www.youtube.com/watch?v=abc&list=", false)]
    [InlineData("https://example.com/songs?playlist=1", false)]
    [InlineData("not a link&list=PL123", false)]
    public void IsPlaylistLink_LooksForTheListParameter(string url, bool expected) =>
        Assert.Equal(expected, WinMuse.Services.DownloadService.IsPlaylistLink(url));

    [Fact]
    public void DownloadArguments_PutPlaylistBeforeTheLink()
    {
        var single = WinMuse.Services.DownloadService.DownloadArguments(@"D:\Music", "https://x.test/a", playlist: false);
        var whole = WinMuse.Services.DownloadService.DownloadArguments(@"D:\Music", "https://x.test/a", playlist: true);
        Assert.Equal(new[] { "-o", @"D:\Music", "--secret", WinMuse.Services.DownloadService.SecretPath, "https://x.test/a" }, single);
        Assert.Equal(new[] { "-o", @"D:\Music", "--secret", WinMuse.Services.DownloadService.SecretPath, "--playlist", "https://x.test/a" }, whole);
    }

    [Fact]
    public void SecretAdded_StaysPut_WhenTheDownloaderRewritesTheFile()
    {
        var app = WithFolders("A");
        var source = Path.Combine(app.Folder, "cookies.txt");
        File.WriteAllText(source, "# Netscape HTTP Cookie File");
        try
        {
            app.Download.SetSecret(source);
            var added = app.Download.SecretAdded;
            Assert.NotNull(added);

            // yt-dlp saves refreshed cookies into the file after a download.
            File.AppendAllText(WinMuse.Services.DownloadService.SecretPath, "\n.example.com\tTRUE\t/\tTRUE\t0\tid\t1");
            File.SetLastWriteTime(WinMuse.Services.DownloadService.SecretPath, DateTime.Now.AddHours(1));
            Assert.Equal(added, app.Download.SecretAdded);
        }
        finally { app.Download.RemoveSecret(); }
    }

    [Fact]
    public async Task Run_WithoutTheBundledTool_SaysSo()
    {
        // The test run has no Tools\mdown.exe next to it.
        var app = WithFolders("A");
        var result = await app.Download.RunAsync("https://example.com/song", app.Settings.Current.MusicFolders[0], playlist: false, null, CancellationToken.None);
        Assert.Equal("MDOWN_NOT_FOUND", result.Code);
    }
}
