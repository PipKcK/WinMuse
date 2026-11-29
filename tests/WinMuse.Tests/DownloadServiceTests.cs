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
        var result = await app.Download.RunAsync(url, app.Settings.Current.MusicFolders[0], null, CancellationToken.None);
        Assert.False(result.Success);
        Assert.Equal(code, result.Code);
    }

    [Fact]
    public async Task Run_WithoutTheBundledTool_SaysSo()
    {
        // The test run has no Tools\mdown.exe next to it.
        var app = WithFolders("A");
        var result = await app.Download.RunAsync("https://example.com/song", app.Settings.Current.MusicFolders[0], null, CancellationToken.None);
        Assert.Equal("MDOWN_NOT_FOUND", result.Code);
    }
}
