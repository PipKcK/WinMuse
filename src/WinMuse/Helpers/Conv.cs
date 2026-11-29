using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using WinMuse.Models;

namespace WinMuse.Helpers;

/// <summary>Static functions for x:Bind function bindings.</summary>
public static class Conv
{
    public static string PlayGlyph(bool playing) => playing ? "" : "";
    public static string PlayLabel(bool playing) => playing ? "Pause" : "Play";
    public static string RepeatGlyph(RepeatMode m) => m == RepeatMode.One ? "" : "";
    public static bool RepeatOn(RepeatMode m) => m != RepeatMode.Off;
    public static string RepeatTip(RepeatMode m) => m switch { RepeatMode.All => "Repeat all", RepeatMode.One => "Repeat one", _ => "Repeat off" };
    public static string VolumeGlyph(double v, bool muted) => muted || v <= 0 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : "";
    public static string Time(double seconds) => Format.Time(seconds);
    public static string Remaining(double pos, double dur) => "-" + Format.Time(Math.Max(0, dur - pos));
    public static Visibility Show(bool v) => v ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility Hide(bool v) => v ? Visibility.Collapsed : Visibility.Visible;
    public static Visibility ShowIf(object? o) => o == null ? Visibility.Collapsed : Visibility.Visible;
    public static Visibility ShowText(string? s) => string.IsNullOrWhiteSpace(s) ? Visibility.Collapsed : Visibility.Visible;
    /// <summary>Shown while the list has something in it.</summary>
    public static Visibility ShowCount(int count) => count > 0 ? Visibility.Visible : Visibility.Collapsed;
    public static bool Not(bool v) => !v;
    public static double Max1(double d) => d <= 0 ? 1 : d;
    // The current song's details. x:Bind never calls a function again when its argument becomes null, so the player
    // would keep showing a song after it was cleared. Bindings also pass Player.HasTrack, which changes exactly then.
    public static string TitleOf(Track? t, bool hasTrack = true) => t?.DisplayTitle ?? "Not playing";
    public static string ArtistOf(Track? t, bool hasTrack = true) => t?.DisplayArtist ?? "Select a song to start playback";
    public static string? ArtOf(Track? t, bool hasTrack = true) => t?.ArtPath;
    public static string? SeedOf(Track? t, bool hasTrack = true) => t?.AlbumKey;
    public static string FormatOf(Track? t, bool hasTrack = true) => t?.FormatText ?? "";
    public static Visibility HiRes(Track? t, bool hasTrack = true) => t?.IsHiRes == true ? Visibility.Visible : Visibility.Collapsed;
    /// <summary>Player bar, when the song's file has gone missing: the countdown to skipping it, on the Skip button.</summary>
    public static string SkipText(int seconds) => seconds > 0 ? $"Skip ({seconds})" : "Skip";
    public static Microsoft.UI.Xaml.Media.Brush Brush(Windows.UI.Color c) => new Microsoft.UI.Xaml.Media.SolidColorBrush(c);
    public static string Prefix(string prefix, string text) => prefix + text;
    /// <summary>A theme preview's backdrop: its mode's page color (seen when it has no photo).</summary>
    public static Microsoft.UI.Xaml.Media.Brush ModeBrush(AppTheme? mode) => Brush(mode switch
    {
        AppTheme.Light => Windows.UI.Color.FromArgb(255, 245, 245, 247),
        AppTheme.Oled => Windows.UI.Color.FromArgb(255, 0, 0, 0),
        _ => Windows.UI.Color.FromArgb(255, 36, 36, 40),
    });
    /// <summary>The content lines of a theme's mini-window preview, readable on its mode's color.</summary>
    public static Microsoft.UI.Xaml.Media.Brush ModeLineBrush(AppTheme? mode) =>
        Brush(mode == AppTheme.Light ? Windows.UI.Color.FromArgb(60, 0, 0, 0) : Windows.UI.Color.FromArgb(70, 255, 255, 255));
    public static Visibility HideIfSet(object? o) => o == null ? Visibility.Visible : Visibility.Collapsed;
    /// <summary>The accent edge around the item in use; otherwise a faint edge.</summary>
    public static Microsoft.UI.Xaml.Media.Brush SelectedBorder(bool selected) =>
        ThemeRes.Brush(selected ? "AccentFillColorDefaultBrush" : "CardStrokeColorDefaultBrush");
    /// <summary>A small preview of an image file (null shows nothing).</summary>
    public static Microsoft.UI.Xaml.Media.ImageSource? Thumbnail(string? path, int width) =>
        path == null ? null : new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(new Uri(path)) { DecodePixelWidth = width };
    // Quick access tiles: artists get a round photo inset in the tile; song art fills the tile's left end, rounded like the tile.
    public static CornerRadius QuickArtCorner(bool isArtist) => isArtist ? new CornerRadius(26) : new CornerRadius(7, 0, 0, 7);
    public static Thickness QuickArtMargin(bool isArtist) => isArtist ? new Thickness(6) : new Thickness(0);
}

/// <summary>Slider tooltip showing m:ss.</summary>
public sealed class TimeTooltipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) => Format.Time(value is double d ? d : 0);
    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}

public sealed class PercentTooltipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) => $"{(value is double d ? d : 0) * 100:0}%";
    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}

public sealed class DbTooltipConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) => $"{(value is double d ? d : 0):+0.0;-0.0;0} dB";
    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}
