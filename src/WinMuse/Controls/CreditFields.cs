using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinMuse.Models;

namespace WinMuse.Controls;

/// <summary>Who took a theme's photo, as the user types it: name, and optionally where it's from.</summary>
public sealed class CreditFields : StackPanel
{
    private readonly TextBox _author = new() { Header = "Photo by", PlaceholderText = "The photographer or artist" };
    private readonly TextBox _link = new() { Header = "Link (optional)", PlaceholderText = "https://…" };

    public CreditFields()
    {
        Spacing = 10;
        Children.Add(new TextBlock { Text = "Credit the image so others know who made it. It's shown when the theme is opened and travels with the theme when shared.", Opacity = 0.75, FontSize = 12, TextWrapping = TextWrapping.Wrap });
        Children.Add(_author);
        Children.Add(_link);
    }

    public void Load(ImageCredit? credit)
    {
        _author.Text = credit?.Author ?? "";
        _link.Text = credit?.Url ?? "";
    }

    /// <summary>The credit typed in; null when no name is given.</summary>
    public ImageCredit? Value => string.IsNullOrWhiteSpace(_author.Text) ? null : new ImageCredit(_author.Text.Trim(), string.IsNullOrWhiteSpace(_link.Text) ? null : _link.Text.Trim());
}
