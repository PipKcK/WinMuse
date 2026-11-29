using System.Diagnostics;
using System.Text;
using WinMuse.Helpers;
using WinMuse.Models;

namespace WinMuse.Services;

/// <summary>Outcome of one run of the downloader. <see cref="Code"/> is its exit code ("Exit code 3") or an app error code.</summary>
public sealed record DownloadResult(bool Success, string Code, string Message, List<string> Files, string Output)
{
    /// <summary>Everything a user needs to report the problem, as copied from the error box.</summary>
    public string Report => $"Error: {Code}\r\n{Message}" + (string.IsNullOrWhiteSpace(Output) ? "" : $"\r\n\r\nOutput:\r\n{Output.TrimEnd()}");

    public static DownloadResult Fail(string code, string message) => new(false, code, message, new List<string>(), "");
}

/// <summary>
/// Downloads songs into the library with mdown (github.com/PipKcK/mdown), which ships with the app as Tools\mdown.exe
/// and brings its own yt-dlp, FFmpeg and Deno: <c>mdown -o &lt;library folder&gt; --secret &lt;secret file&gt; [--playlist] &lt;url&gt;</c>.
/// Songs only go into a library folder, so they join the library at once; the audio files that appear there are then
/// checked online. The secret file (a cookies file) is the user's own and is kept in the app's data folder.
/// </summary>
public sealed class DownloadService
{
    private readonly SettingsService _settings;
    private readonly LibraryService _library;
    private readonly AutoFixService _autoFix;

    public DownloadService(SettingsService settings, LibraryService library, AutoFixService autoFix)
    {
        _settings = settings; _library = library; _autoFix = autoFix;
    }

    /// <summary>The downloader shipped with the app.</summary>
    public static string ToolPath => Path.Combine(AppContext.BaseDirectory, "Tools", "mdown.exe");
    public static bool HasTool => File.Exists(ToolPath);

    // ---------------- Secret file ----------------

    public static string SecretPath => Path.Combine(AppPaths.DataDir, "download-secret.txt");
    public bool HasSecret => File.Exists(SecretPath);
    /// <summary>
    /// When the secret file was added. Its creation time, because yt-dlp writes refreshed cookies back into the file
    /// on every download, which moves its last-write time.
    /// </summary>
    public DateTime? SecretAdded => HasSecret ? File.GetCreationTime(SecretPath) : null;

    /// <summary>Copies the user's secret file into the app's data folder; it replaces the previous one.</summary>
    public void SetSecret(string sourceFile)
    {
        File.Copy(sourceFile, SecretPath, overwrite: true);
        File.SetCreationTime(SecretPath, DateTime.Now);
    }

    public void RemoveSecret()
    {
        if (File.Exists(SecretPath)) File.Delete(SecretPath);
    }

    /// <summary>The tool, the secret file and a library folder are all there, so downloads can run.</summary>
    public bool IsReady => HasTool && HasSecret && LibraryFolders.Count > 0;

    // ---------------- Where songs go ----------------

    /// <summary>The folders songs can be downloaded into: the library's folders.</summary>
    public IReadOnlyList<string> LibraryFolders => _settings.Current.MusicFolders;

    /// <summary>The library folder last chosen on the Download page, else the first one; null with no library folders.</summary>
    public string? DefaultFolder => LibraryFolders.FirstOrDefault(f => string.Equals(f, _settings.Current.DownloadFolder, StringComparison.OrdinalIgnoreCase))
                                    ?? LibraryFolders.FirstOrDefault();

    public void SetDefaultFolder(string folder) => _settings.Set(nameof(AppSettings.DownloadFolder), s => s.DownloadFolder = folder);

    /// <summary>The link as it can be passed to the downloader (http or https only), or null.</summary>
    public static string? CleanUrl(string text) => WebLink.Clean(text);

    /// <summary>The link points into a playlist: its address has a <c>list</c> parameter (YouTube's <c>&amp;list=…</c>).</summary>
    public static bool IsPlaylistLink(string text) =>
        CleanUrl(text) is { } link && Uri.TryCreate(link, UriKind.Absolute, out var uri)
        && uri.Query.TrimStart('?').Split('&').Any(p => p.StartsWith("list=", StringComparison.OrdinalIgnoreCase) && p.Length > "list=".Length);

    /// <summary>mdown's arguments: save into <paramref name="folder"/> with the secret file; <c>--playlist</c> downloads the whole playlist.</summary>
    public static IReadOnlyList<string> DownloadArguments(string folder, string link, bool playlist) =>
        playlist
            ? new[] { "-o", folder, "--secret", SecretPath, "--playlist", link }
            : new[] { "-o", folder, "--secret", SecretPath, link };

    // ---------------- Running mdown ----------------

    /// <summary>
    /// Downloads <paramref name="url"/> into <paramref name="folder"/> (a library folder): the one song, or with
    /// <paramref name="playlist"/> the whole playlist it is in. Lines mdown prints go to <paramref name="progress"/>.
    /// </summary>
    public async Task<DownloadResult> RunAsync(string url, string folder, bool playlist, IProgress<string>? progress, CancellationToken ct)
    {
        if (url.Trim().Length == 0) return DownloadResult.Fail("NO_URL", "Paste the link of the song to download.");
        if (CleanUrl(url) is not { } link) return DownloadResult.Fail("INVALID_URL", "The link isn't a web address. Paste a link that starts with https://.");
        if (!HasTool) return DownloadResult.Fail("MDOWN_NOT_FOUND", "The download tool is missing from this copy of the app. Reinstall the app to restore it.");
        if (!HasSecret) return DownloadResult.Fail("NO_SECRET_FILE", "The secret file isn't added. Add it on the Download page.");
        if (!LibraryFolders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            return DownloadResult.Fail("NOT_A_LIBRARY_FOLDER", $"{folder} isn't one of your library folders. Choose a library folder, or add this one in Settings > Library.");
        if (!Directory.Exists(folder)) return DownloadResult.Fail("FOLDER_UNAVAILABLE", $"The folder {folder} can't be found. Check that its drive is connected.");

        var before = Snapshot(folder);
        var run = await RunToolAsync(DownloadArguments(folder, link, playlist), progress, ct);
        if (run.StartError is { } startError) return DownloadResult.Fail("MDOWN_START_FAILED", $"The download tool couldn't be started. {startError}");
        var files = NewFiles(before, Snapshot(folder));
        AppPaths.Log($"mdown exited with {run.ExitCode} for {link}; {files.Count} new file(s)");

        if (run.ExitCode != 0) return new DownloadResult(false, $"Exit code {run.ExitCode}", run.Reason, files, run.Output);
        if (files.Count == 0) return new DownloadResult(false, "NO_NEW_FILES", $"The download finished, but no new audio file appeared in {folder}.", files, run.Output);
        return new DownloadResult(true, "OK", files.Count == 1 ? Path.GetFileName(files[0]) : $"{files.Count} songs", files, run.Output);
    }

    /// <summary>Updates the yt-dlp inside the download tool to its latest release (<c>mdown --update</c>).</summary>
    public async Task<DownloadResult> UpdateToolAsync(IProgress<string>? progress, CancellationToken ct)
    {
        if (!HasTool) return DownloadResult.Fail("MDOWN_NOT_FOUND", "The download tool is missing from this copy of the app.");
        var run = await RunToolAsync(new[] { "--update" }, progress, ct);
        if (run.StartError is { } startError) return DownloadResult.Fail("MDOWN_START_FAILED", $"The download tool couldn't be started. {startError}");
        AppPaths.Log($"mdown --update exited with {run.ExitCode}");
        return run.ExitCode == 0
            ? new DownloadResult(true, "OK", LastLines(run.Output, 1), new List<string>(), run.Output)
            : new DownloadResult(false, $"Exit code {run.ExitCode}", run.Reason, new List<string>(), run.Output);
    }

    /// <summary>What a run of mdown printed and how it ended. <see cref="StartError"/> is set when it couldn't start.</summary>
    private sealed record ToolRun(int ExitCode, string Output, string Reason, string? StartError);

    private static async Task<ToolRun> RunToolAsync(IEnumerable<string> args, IProgress<string>? progress, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(ToolPath)
        {
            WorkingDirectory = Path.GetDirectoryName(ToolPath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        var output = new StringBuilder();
        var errors = new StringBuilder();
        using var p = new Process { StartInfo = psi };
        p.OutputDataReceived += (_, e) => { if (e.Data == null) return; lock (output) output.AppendLine(e.Data); if (e.Data.Length > 0) progress?.Report(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data == null) return; lock (output) { output.AppendLine(e.Data); errors.AppendLine(e.Data); } };
        try { p.Start(); }
        catch (Exception ex) { return new ToolRun(-1, "", "", ErrorText.Logged(ex)); }
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        try { await p.WaitForExitAsync(ct); }
        catch (OperationCanceledException)
        {
            try { p.Kill(entireProcessTree: true); } catch { }
            throw;
        }

        string log;
        lock (output) log = output.ToString();
        var reason = errors.ToString().Trim() is { Length: > 0 } err ? LastLines(err, 3) : LastLines(log, 3);
        return new ToolRun(p.ExitCode, log, reason.Length > 0 ? reason : "The download tool reported an error.", null);
    }

    /// <summary>Adds downloaded files to the library (their folder is a library folder) and checks them online right away.</summary>
    public async Task<List<Track>> ImportAsync(IReadOnlyCollection<string> files)
    {
        while (_library.IsScanning) await Task.Delay(200);
        await _library.ScanAsync();
        var tracks = files.Select(_library.GetByPath).OfType<Track>().ToList();
        if (tracks.Count > 0) _ = _autoFix.SyncTracksAsync(tracks, replaceArt: true);
        return tracks;
    }

    private static Dictionary<string, DateTime> Snapshot(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                .Where(AppPaths.IsAudio)
                .ToDictionary(f => f, File.GetLastWriteTimeUtc, StringComparer.OrdinalIgnoreCase);
        }
        catch { return new(StringComparer.OrdinalIgnoreCase); }
    }

    private static List<string> NewFiles(Dictionary<string, DateTime> before, Dictionary<string, DateTime> after) =>
        after.Where(kv => !before.TryGetValue(kv.Key, out var old) || old != kv.Value).Select(kv => kv.Key).ToList();

    private static string LastLines(string text, int count) =>
        string.Join("\r\n", text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).TakeLast(count));
}
