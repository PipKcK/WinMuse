using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WinMuse.Controls;
using WinMuse.Helpers;
using WinMuse.Models;
using WinMuse.Services;
using WinMuse.ViewModels;

namespace WinMuse.Dialogs;

/// <summary>
/// A theme, opened from Settings: its preview, who took its photo (with a link and the license), and Show on Home.
/// The user's own themes can also be renamed, credited, shared as a file and deleted. Apply uses the theme.
/// </summary>
public sealed class ThemeDialog : ContentDialog
{
    private readonly ThemesViewModel _themes;
    private readonly ThemeItem _item;
    private readonly TextBox _name = new() { Header = "Name", MaxLength = ThemeLibraryService.MaxNameLength };
    private readonly CreditFields _credit = new();

    private ThemeDialog(ThemesViewModel themes, ThemeItem item)
    {
        _themes = themes;
        _item = item;
        XamlRoot = App.MainWindow.Content.XamlRoot;
        RequestedTheme = ((FrameworkElement)App.MainWindow.Content).ActualTheme;
        Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"];
        Title = item.Name;
        PrimaryButtonText = "Apply";
        CloseButtonText = item.IsUserTheme ? "Cancel" : "Close";
        DefaultButton = ContentDialogButton.Primary;
        if (item.IsUserTheme) SecondaryButtonText = "Save";

        var content = new StackPanel { Spacing = 14, Width = 460 };
        content.Children.Add(Preview(item));
        content.Children.Add(new TextBlock { Text = $"{item.ModeName} theme", Opacity = 0.75 });
        if (item.HasCredit && !item.IsUserTheme) content.Children.Add(CreditLine(item));

        if (item.CanChangeShowOnHome)
        {
            var onHome = new ToggleSwitch { Header = "Show on Home", IsOn = item.ShowOnHome };
            onHome.Toggled += (_, _) => item.ShowOnHome = onHome.IsOn;
            content.Children.Add(onHome);
        }
        else content.Children.Add(new TextBlock { Text = "Always shown in Home's Themes.", Opacity = 0.75, FontSize = 12 });

        if (item.IsUserTheme)
        {
            _name.Text = item.Name;
            content.Children.Add(_name);
            if (item.ImagePath != null)
            {
                _credit.Load(item.Theme.Credit);
                content.Children.Add(_credit);
            }
            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            var export = new Button { Content = "Share as a file…" };
            export.Click += async (_, _) => await ExportAsync();
            var delete = new Button { Content = "Delete theme" };
            delete.Click += async (_, _) => await DeleteAsync();
            actions.Children.Add(export);
            actions.Children.Add(delete);
            content.Children.Add(actions);
        }
        Content = new ScrollViewer { Content = content, MaxHeight = 560 };
    }

    /// <summary>Opens <paramref name="item"/>; applies it when the user picks Apply, saves edits on Save.</summary>
    public static async Task ShowAsync(ThemesViewModel themes, ThemeItem item)
    {
        var dialog = new ThemeDialog(themes, item);
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.None) return;
        if (item.IsUserTheme) dialog.SaveEdits();
        if (result == ContentDialogResult.Primary) themes.Apply(item);
    }

    private void SaveEdits()
    {
        if (_name.Text.Trim() != _item.Name) _themes.Rename(_item, _name.Text);
        if (_item.ImagePath != null) _themes.SetCredit(_item, _credit.Value);
    }

    private async Task ExportAsync()
    {
        if (await Pickers.PickSaveAsync(_item.Name, "Theme", ThemeLibraryService.FileExtension) is not { } file) return;
        try
        {
            SaveEdits(); // share what the dialog shows
            _themes.Export(_item, file);
            Notifier.Success("Theme saved as a file", $"Send {Path.GetFileName(file)} to share {_item.Name}. Others add it with Import in Settings › Appearance › Themes.");
        }
        catch (Exception ex) { Notifier.Error("Unable to save the theme as a file", ex); }
    }

    private async Task DeleteAsync()
    {
        Hide();
        if (!await TrackActions.Confirm($"Delete {_item.Name}?", "The theme is removed from Settings and Home. The look you're using now stays.", "Delete")) return;
        _themes.Delete(_item);
    }

    private static FrameworkElement Preview(ThemeItem item) => new Border
    {
        Height = 220, CornerRadius = new CornerRadius(10), Background = Conv.ModeBrush(item.Theme.Mode),
        Child = new Image { Source = Conv.Thumbnail(item.ImagePath, 920), Stretch = Stretch.UniformToFill },
    };

    /// <summary>"Photo by …" linking to the photo, and its license.</summary>
    private static FrameworkElement CreditLine(ThemeItem item)
    {
        var panel = new StackPanel { Spacing = 2 };
        if (item.CreditUrl is { } url)
            panel.Children.Add(new HyperlinkButton { Content = item.CreditText, NavigateUri = new Uri(url), Padding = new Thickness(0) });
        else
            panel.Children.Add(new TextBlock { Text = item.CreditText });
        if (item.LicenseText.Length > 0) panel.Children.Add(new TextBlock { Text = item.LicenseText, Opacity = 0.7, FontSize = 12 });
        return panel;
    }
}
