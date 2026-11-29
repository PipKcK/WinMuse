using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using WinMuse.Controls;
using WinMuse.Helpers;
using WinMuse.Models;
using WinMuse.Services;

namespace WinMuse.Views;

/// <summary>One download in this session's list.</summary>
public sealed partial class DownloadEntry : ObservableObject
{
    public string Url { get; init; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "Downloading…";
    [ObservableProperty] public partial string Glyph { get; set; } = "";
    [ObservableProperty] public partial Brush Brush { get; set; } = ThemeRes.Brush("TextFillColorSecondaryBrush");

    /// <summary>What screen readers announce for the entry (WinUI names list items from ToString).</summary>
    public override string ToString() => $"{Url}, {Status}";
}

/// <summary>Downloads songs with mdown.exe, adds them to the library and runs the online checks on them.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001", Justification = "The source exists only while a download runs and is disposed when it ends (see OnDownload).")]
public sealed partial class DownloadPage : Page
{
    private static readonly ObservableCollection<DownloadEntry> s_history = new();
    private CancellationTokenSource? _cts;
    private DownloadResult? _lastError;

    public DownloadPage()
    {
        InitializeComponent();
        History.ItemsSource = s_history;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        _loadingFolders = true;
        FolderBox.ItemsSource = Svc.Download.LibraryFolders.ToList();
        FolderBox.SelectedItem = Svc.Download.DefaultFolder;
        _loadingFolders = false;
        RefreshSetup();
        RefreshButton();
        HistoryHeader.Visibility = s_history.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Effects.EntranceSlide(Root, 20);
    }

    private bool IsRunning => _cts != null;

    private bool _loadingFolders;

    /// <summary>The download tool (shipped with the app) and the secret file (the user's): each row shows whether it is there.</summary>
    private void RefreshSetup()
    {
        ToolText.Text = DownloadService.HasTool
            ? "mdown · included with the app. Update it in Settings › Debug."
            : "Missing from this copy of the app. Reinstall the app to restore it.";
        SetBadge(ToolBadge, ToolBadgeIcon, ToolBadgeText, DownloadService.HasTool);

        var secret = Svc.Download.SecretAdded;
        SecretText.Text = secret is { } d
            ? $"Added {d:d MMM yyyy, HH:mm}. Used for every download."
            : "Choose the secret file you were given.";
        SecretButtonText.Text = secret == null ? "Add" : "Replace";
        AutomationProperties.SetName(SecretButton, secret == null ? "Add secret file" : "Replace secret file");
        RemoveSecretButton.Visibility = secret == null ? Visibility.Collapsed : Visibility.Visible;
        SetBadge(SecretBadge, SecretBadgeIcon, SecretBadgeText, secret != null);

        SetupText.Text = Svc.Download.HasSecret
            ? "Ready. Your secret file is kept in the app's data folder."
            : "Add your secret file to start downloading. It is kept in the app's data folder.";
        RefreshButton();
    }

    private static void SetBadge(Border badge, FontIcon icon, TextBlock text, bool ready)
    {
        badge.Background = ThemeRes.Brush(ready ? "SystemFillColorSuccessBackgroundBrush" : "SubtleFillColorSecondaryBrush");
        icon.Glyph = ready ? "" : "";
        icon.Foreground = ThemeRes.Brush(ready ? "SystemFillColorSuccessBrush" : "SystemFillColorCautionBrush");
        text.Text = ready ? "Ready" : "Required";
        text.Foreground = ThemeRes.Brush("TextFillColorPrimaryBrush");
    }

    private void RefreshButton()
    {
        var text = UrlBox.Text.Trim();
        bool valid = DownloadService.CleanUrl(text) != null;
        DownloadButton.IsEnabled = !IsRunning && valid && Svc.Download.IsReady;
        CancelButton.Visibility = IsRunning ? Visibility.Visible : Visibility.Collapsed;
        HintText.Visibility = IsRunning ? Visibility.Collapsed : Visibility.Visible;
        ProgressPanel.Visibility = IsRunning ? Visibility.Visible : Visibility.Collapsed;

        bool warn = !Svc.Download.IsReady || (text.Length > 0 && !valid);
        HintIcon.Glyph = warn ? "" : "";
        HintIcon.Foreground = ThemeRes.Brush(warn ? "SystemFillColorCautionBrush" : "TextFillColorSecondaryBrush");
        HintLabel.Text = Svc.Download.LibraryFolders.Count == 0 ? "Songs are saved into your library. Add a library folder in Settings › Library first."
            : !DownloadService.HasTool ? "The download tool is missing from this copy of the app. Reinstall the app to restore it."
            : !Svc.Download.HasSecret ? "Add your secret file under Setup to start downloading."
            : text.Length > 0 && !valid ? "This isn't a web link. Paste a link that starts with https://."
            : DownloadService.IsPlaylistLink(text) ? "This link is part of a playlist. You'll choose whether to download the whole playlist or just this song."
            : "Downloaded songs join your library, and their details, album art and lyrics are fetched automatically.";
    }

    private void OnUrlChanged(object sender, TextChangedEventArgs e) => RefreshButton();

    private void OnUrlKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter && DownloadButton.IsEnabled) { e.Handled = true; OnDownload(sender, e); }
    }

    private void OnFolderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loadingFolders && FolderBox.SelectedItem is string folder) Svc.Download.SetDefaultFolder(folder);
    }

    private async void OnUploadSecret(object sender, RoutedEventArgs e)
    {
        if (await Pickers.PickFileAsync("*") is not { } file) return;
        try
        {
            Svc.Download.SetSecret(file);
            Notifier.Success("Secret file added", "You can download songs now.");
        }
        catch (Exception ex) { Notifier.Error("Unable to add the secret file", ex); }
        RefreshSetup();
    }

    private async void OnRemoveSecret(object sender, RoutedEventArgs e)
    {
        if (!await TrackActions.Confirm("Remove the secret file?", "Downloads won't work until you add it again.", "Remove")) return;
        try { Svc.Download.RemoveSecret(); } catch (Exception ex) { Notifier.Error("Unable to remove the secret file", ex); }
        RefreshSetup();
    }

    private async void OnDownload(object sender, RoutedEventArgs e)
    {
        if (IsRunning) return;
        RefreshSetup();
        if (!DownloadButton.IsEnabled) return;
        var url = UrlBox.Text.Trim();
        if (FolderBox.SelectedItem is not string folder) return;
        bool playlist = false;
        if (DownloadService.IsPlaylistLink(url))
        {
            if (await AskPlaylistAsync() is not { } whole) return;
            playlist = whole;
        }
        HideError();

        var entry = new DownloadEntry { Url = url, Status = playlist ? "Downloading the playlist…" : "Downloading…" };
        s_history.Insert(0, entry);
        HistoryHeader.Visibility = Visibility.Visible;

        _cts = new CancellationTokenSource();
        ProgressText.Text = "Starting…";
        RefreshButton();
        try
        {
            var progress = new Progress<string>(line => ProgressText.Text = line);
            var result = await Svc.Download.RunAsync(url, folder, playlist, progress, _cts.Token);
            if (!result.Success)
            {
                Mark(entry, "", "SystemFillColorCriticalBrush", "Failed · " + FirstLine(result.Message));
                ShowError(result);
                // A failed run can still leave complete files behind; add them.
                if (result.Files.Count > 0) await Svc.Download.ImportAsync(result.Files);
                return;
            }

            ProgressText.Text = "Adding to your library…";
            var tracks = await Svc.Download.ImportAsync(result.Files);
            var name = tracks.Count == 1 ? $"{tracks[0].DisplayTitle} · {tracks[0].DisplayArtist}" : result.Message;
            Mark(entry, "", "SystemFillColorSuccessBrush", $"Downloaded · {name}");
            Notifier.Show("Download complete", tracks.Count == 1 ? $"{tracks[0].DisplayTitle} was added to your library." : $"{tracks.Count} songs were added to your library.");
            UrlBox.Text = "";
        }
        catch (OperationCanceledException)
        {
            Mark(entry, "", "TextFillColorSecondaryBrush", "Canceled");
        }
        catch (Exception ex)
        {
            AppPaths.Log("Download failed: " + ex);
            var result = new DownloadResult(false, "UNEXPECTED_ERROR", ErrorText.Describe(ex), new(), ex.ToString());
            Mark(entry, "", "SystemFillColorCriticalBrush", "Failed · " + FirstLine(result.Message));
            ShowError(result);
        }
        finally
        {
            _cts?.Dispose();
            _cts = null;
            RefreshButton();
        }
    }

    /// <summary>The link is in a playlist: true downloads the whole playlist, false just the song, null cancels.</summary>
    private static async Task<bool?> AskPlaylistAsync()
    {
        var dlg = new ContentDialog
        {
            Title = "Download the whole playlist?",
            Content = new TextBlock
            {
                Text = "This link is part of a playlist. You can download every song in it, or just this one.",
                TextWrapping = TextWrapping.Wrap,
                Width = 420,
            },
            PrimaryButtonText = "Whole playlist",
            SecondaryButtonText = "Just this song",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = App.MainWindow.Content.XamlRoot,
            RequestedTheme = ((FrameworkElement)App.MainWindow.Content).ActualTheme,
        };
        DialogChrome.AddCloseButton(dlg);
        return await dlg.ShowAsync() switch
        {
            ContentDialogResult.Primary => true,
            ContentDialogResult.Secondary => false,
            _ => null,
        };
    }

    private void OnCancel(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private static string FirstLine(string text) => text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";

    private static void Mark(DownloadEntry entry, string glyph, string brush, string status)
    {
        entry.Glyph = glyph;
        entry.Brush = ThemeRes.Brush(brush);
        entry.Status = status;
    }

    // ---------------- Error box ----------------

    private void ShowError(DownloadResult result)
    {
        _lastError = result;
        ErrorBox.Text = result.Report;
        CopyText.Text = "Copy";
        ErrorCard.Visibility = Visibility.Visible;
    }

    private void HideError()
    {
        _lastError = null;
        ErrorCard.Visibility = Visibility.Collapsed;
    }

    private void OnDismissError(object sender, RoutedEventArgs e) => HideError();

    private void OnCopyError(object sender, RoutedEventArgs e)
    {
        if (_lastError == null) return;
        var data = new DataPackage();
        data.SetText(_lastError.Report);
        Clipboard.SetContent(data);
        CopyText.Text = "Copied";
    }
}
