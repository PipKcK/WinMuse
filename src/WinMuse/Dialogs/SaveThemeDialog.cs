using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinMuse.Controls;
using WinMuse.Services;
using WinMuse.ViewModels;

namespace WinMuse.Dialogs;

/// <summary>Saves the current look as a theme: its name and, when it shows an image, who made the image.</summary>
public sealed class SaveThemeDialog : ContentDialog
{
    private readonly TextBox _name = new() { Header = "Name", PlaceholderText = "For example, Tokyo at night", MaxLength = ThemeLibraryService.MaxNameLength };
    private readonly CreditFields _credit = new();

    private SaveThemeDialog(bool hasImage)
    {
        XamlRoot = App.MainWindow.Content.XamlRoot;
        RequestedTheme = ((FrameworkElement)App.MainWindow.Content).ActualTheme;
        Style = (Style)Application.Current.Resources["DefaultContentDialogStyle"];
        Title = "Save current look";
        PrimaryButtonText = "Save";
        CloseButtonText = "Cancel";
        DefaultButton = ContentDialogButton.Primary;
        IsPrimaryButtonEnabled = false;
        _name.TextChanged += (_, _) => IsPrimaryButtonEnabled = _name.Text.Trim().Length > 0;

        var content = new StackPanel { Spacing = 14, Width = 420 };
        content.Children.Add(new TextBlock
        {
            Text = "The theme keeps light or dark, the accent, the background and the cards as they are now. It's added to Settings; show it on Home from its details.",
            Opacity = 0.75, TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(_name);
        if (hasImage) content.Children.Add(_credit);
        Content = content;
    }

    /// <summary>Asks for a name (and the image's credit) and saves the theme; null when canceled.</summary>
    public static async Task<ThemeItem?> ShowAsync(ThemesViewModel themes)
    {
        var dialog = new SaveThemeDialog(themes.CurrentLookHasImage);
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;
        return themes.SaveCurrent(dialog._name.Text, themes.CurrentLookHasImage ? dialog._credit.Value : null);
    }
}
