using System.Collections.Specialized;
using System.Numerics;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;
using WinMuse.Helpers;
using WinMuse.Models;
using WinMuse.Services;
using WinMuse.ViewModels;

namespace WinMuse.Controls;

/// <summary>
/// Home's Themes panel: the themes chosen for Home (Settings &gt; Appearance &gt; Themes) as tiles with previews, and
/// under More options the Card style and Greeting. A pick applies (and blends in) at once; the one in use is
/// highlighted with the accent.
/// </summary>
public sealed class ThemesPanel : UserControl
{
    private sealed record Choice(int Value, string Label, FrameworkElement Preview);

    private const int Columns = 4;
    private readonly ThemesViewModel _themes = new(Svc.Themes, Svc.Settings);
    private readonly Grid _themeGrid = new() { ColumnSpacing = 8, RowSpacing = 8 };
    private readonly List<(Border tile, ThemeItem item)> _themeTiles = new();
    private readonly List<(Border tile, int value, Func<int> current)> _optionTiles = new();
    private readonly List<(Border card, ShelfCardColor style)> _cardPreviews = new();

    public ThemesPanel()
    {
        var root = new StackPanel { Spacing = 14, Width = 452, Padding = new Thickness(4, 2, 4, 4) };
        var header = new Grid();
        header.Children.Add(new TextBlock { Text = "Themes", Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        var manage = new HyperlinkButton { Content = "Manage themes", HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(4, 2, 4, 2) };
        manage.Click += (_, _) => App.MainWindow.Navigate(typeof(Views.SettingsPage));
        header.Children.Add(manage);
        root.Children.Add(header);
        for (int i = 0; i < Columns; i++) _themeGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.Children.Add(_themeGrid);

        var more = new StackPanel { Spacing = 16, Padding = new Thickness(0, 4, 0, 0) };
        more.Children.Add(Section("Card style",
            CardStyles.All.Select(c => new Choice((int)c.Style, c.Name, CardSwatch(c.Style))).ToArray(),
            () => (int)CardStyles.All[CardStyles.IndexOf(Svc.Settings.Current.ShelfCardColor)].Style,
            v => Svc.Settings.Set(nameof(AppSettings.ShelfCardColor), s => s.ShelfCardColor = (ShelfCardColor)v),
            columns: 4));
        more.Children.Add(Section("Greeting",
            new[]
            {
                new Choice((int)GreetingStyle.Banner, "Banner", GreetingSwatch(banner: true)),
                new Choice((int)GreetingStyle.Gradient, "Gradient", GreetingSwatch(banner: false)),
                new Choice((int)GreetingStyle.None, "None", GreetingSwatch(banner: false, plain: true)),
            },
            () => (int)Svc.Settings.Current.GreetingStyle,
            v => Svc.Settings.Set(nameof(AppSettings.GreetingStyle), s => s.GreetingStyle = (GreetingStyle)v),
            columns: 3));
        root.Children.Add(new Expander
        {
            Header = "More options", Content = more, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        });

        // Its own scroller, kept within the window: with More options open the panel is taller than most windows.
        var scroller = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 12, 0) };
        Content = scroller;
        Loaded += (_, _) => scroller.MaxHeight = Math.Max(320, XamlRoot.Size.Height - 220);
        NotifyCollectionChangedEventHandler rebuild = (_, _) => BuildThemeTiles();
        Action<string> settingChanged = _ => Refresh();
        Loaded += (_, _) =>
        {
            _themes.Attach();
            _themes.OnHome.CollectionChanged += rebuild;
            Svc.Settings.Changed += settingChanged;
            BuildThemeTiles();
        };
        Unloaded += (_, _) =>
        {
            _themes.Detach();
            _themes.OnHome.CollectionChanged -= rebuild;
            Svc.Settings.Changed -= settingChanged;
        };
        // Previews and highlight follow the theme and accent.
        Svc.Theme.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(ThemeService.Accent)) DispatcherQueue.TryEnqueue(Refresh); };
        ActualThemeChanged += (_, _) => Refresh();
    }

    // ---------------- Themes ----------------

    private void BuildThemeTiles()
    {
        _themeGrid.Children.Clear();
        _themeGrid.RowDefinitions.Clear();
        _themeTiles.Clear();
        var items = _themes.OnHome.ToList();
        for (int r = 0; r < (items.Count + Columns - 1) / Columns; r++) _themeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var tile = Tile(item.Name, ThemePreview(item), () => { _themes.Apply(item); Refresh(); });
            Grid.SetColumn(tile, i % Columns);
            Grid.SetRow(tile, i / Columns);
            _themeGrid.Children.Add(tile);
            _themeTiles.Add((tile, item));
        }
        Refresh();
    }

    /// <summary>The theme's photo, or a tiny window in its mode's colors.</summary>
    private static FrameworkElement ThemePreview(ThemeItem item)
    {
        if (item.ImagePath is { } path)
            return new Border
            {
                Width = 92, Height = 52, CornerRadius = new CornerRadius(6),
                Child = new Image { Source = new BitmapImage(new Uri(path)) { DecodePixelWidth = 184 }, Stretch = Stretch.UniformToFill },
            };
        return item.Theme.Mode switch
        {
            AppTheme.Light => WindowSwatch(Color.FromArgb(255, 245, 245, 247)),
            AppTheme.Oled => WindowSwatch(Colors.Black),
            _ => WindowSwatch(Color.FromArgb(255, 36, 36, 40)),
        };
    }

    // ---------------- Card style and Greeting ----------------

    private FrameworkElement Section(string title, Choice[] choices, Func<int> current, Action<int> set, int columns)
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Opacity = 0.75 });
        var grid = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        for (int i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < (choices.Length + columns - 1) / columns; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < choices.Length; i++)
        {
            var c = choices[i];
            var tile = Tile(c.Label, c.Preview, () => { set(c.Value); Refresh(); });
            Grid.SetColumn(tile, i % columns);
            Grid.SetRow(tile, i / columns);
            grid.Children.Add(tile);
            _optionTiles.Add((tile, c.Value, current));
        }
        panel.Children.Add(grid);
        return panel;
    }

    private static Border Tile(string label, FrameworkElement preview, Action pick)
    {
        var content = new StackPanel { Spacing = 6, HorizontalAlignment = HorizontalAlignment.Center };
        content.Children.Add(preview);
        content.Children.Add(new TextBlock { Text = label, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        var tile = new Border
        {
            Child = content, Padding = new Thickness(6, 10, 6, 8), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1.5),
            Background = new SolidColorBrush(Colors.Transparent), BorderBrush = new SolidColorBrush(Colors.Transparent),
            // Selection and hover ease in.
            BackgroundTransition = new BrushTransition { Duration = TimeSpan.FromMilliseconds(220) },
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(tile, label);
        tile.Tapped += (_, _) => pick();
        tile.PointerEntered += (_, _) => { tile.CenterPoint = new Vector3((float)tile.ActualWidth / 2, (float)tile.ActualHeight / 2, 0); tile.Scale = new Vector3(1.04f, 1.04f, 1); };
        tile.PointerExited += (_, _) => tile.Scale = Vector3.One;
        tile.ScaleTransition = new Vector3Transition { Duration = TimeSpan.FromMilliseconds(180) };
        return tile;
    }

    private void Refresh()
    {
        var accent = Svc.Theme.Accent;
        foreach (var (card, style) in _cardPreviews)
        {
            var (fill, stroke) = ShelfCardColors.For(style, Svc.Theme.IsDark, accent);
            ((SolidColorBrush)card.Background).Color = fill;
            ((SolidColorBrush)card.BorderBrush).Color = stroke;
        }
        foreach (var (tile, item) in _themeTiles) Highlight(tile, item.IsActive, accent);
        foreach (var (tile, value, current) in _optionTiles) Highlight(tile, current() == value, accent);
    }

    private static void Highlight(Border tile, bool on, Color accent)
    {
        ((SolidColorBrush)tile.Background).Color = on ? ColorKit.WithAlpha(accent, 46) : (Svc.Theme.IsDark ? Color.FromArgb(14, 255, 255, 255) : Color.FromArgb(10, 0, 0, 0));
        ((SolidColorBrush)tile.BorderBrush).Color = on ? accent : Colors.Transparent;
    }

    // ---------------- Previews ----------------

    /// <summary>A tiny window: an accent line and two content lines.</summary>
    private static FrameworkElement WindowSwatch(Color background)
    {
        var line = new SolidColorBrush(background.R < 128 ? Color.FromArgb(70, 255, 255, 255) : Color.FromArgb(60, 0, 0, 0));
        var g = new Grid { Width = 92, Height = 52, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)), Background = new SolidColorBrush(background) };
        var lines = new StackPanel { Spacing = 5, Margin = new Thickness(10, 11, 10, 0) };
        lines.Children.Add(new Border { Height = 5, Width = 44, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Background = Accentish() });
        lines.Children.Add(new Border { Height = 4, Width = 64, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Background = line });
        lines.Children.Add(new Border { Height = 4, Width = 36, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Background = line });
        g.Children.Add(lines);
        return g;
    }

    /// <summary>A tiny card in the style itself, on a backdrop like Home's.</summary>
    private FrameworkElement CardSwatch(ShelfCardColor style)
    {
        var (fill, stroke) = ShelfCardColors.For(style, Svc.Theme.IsDark, Svc.Theme.Accent);
        var backdrop = new Grid { Width = 50, Height = 56, CornerRadius = new CornerRadius(6), Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"] };
        var card = new Border
        {
            Width = 32, Height = 42, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1.5),
            Background = new SolidColorBrush(fill), BorderBrush = new SolidColorBrush(stroke),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Child = new Border { Height = 24, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(4, 4, 0, 0), Background = Accentish() },
        };
        backdrop.Children.Add(card);
        _cardPreviews.Add((card, style));
        return backdrop;
    }

    /// <summary>Banner: a colored card with text. Gradient: color fading down behind text.</summary>
    private static FrameworkElement GreetingSwatch(bool banner, bool plain = false)
    {
        var g = new Grid { Width = 120, Height = 52, CornerRadius = new CornerRadius(6), Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"] };
        var a = Svc.Theme.Accent;
        var (h, s, _) = ColorKit.ToHsl(a);
        var c1 = ColorKit.FromHsl(h - 30, Math.Max(0.55, s), 0.5);
        var c2 = ColorKit.FromHsl(h + 50, Math.Max(0.6, s), 0.58);
        if (banner)
            g.Children.Add(new Border
            {
                Margin = new Thickness(7, 7, 7, 17), CornerRadius = new CornerRadius(4),
                Background = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(1, 1), GradientStops = { new GradientStop { Color = c1, Offset = 0 }, new GradientStop { Color = c2, Offset = 1 } } },
            });
        else if (!plain)
            g.Children.Add(new Border
            {
                Background = new LinearGradientBrush { StartPoint = new(0, 0), EndPoint = new(0, 1), GradientStops = { new GradientStop { Color = ColorKit.WithAlpha(c1, 200), Offset = 0 }, new GradientStop { Color = ColorKit.WithAlpha(c1, 0), Offset = 1 } } },
            });
        var text = new StackPanel { Spacing = 3, Margin = new Thickness(13, 13, 0, 0) };
        var ink = plain ? (Brush)Application.Current.Resources["TextFillColorPrimaryBrush"] : new SolidColorBrush(Colors.White);
        var ink2 = plain ? (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] : new SolidColorBrush(Color.FromArgb(170, 255, 255, 255));
        text.Children.Add(new Border { Height = 5, Width = 40, CornerRadius = new CornerRadius(2.5), HorizontalAlignment = HorizontalAlignment.Left, Background = ink });
        text.Children.Add(new Border { Height = 3, Width = 28, CornerRadius = new CornerRadius(1.5), HorizontalAlignment = HorizontalAlignment.Left, Background = ink2 });
        g.Children.Add(text);
        g.Children.Add(new Border { Height = 6, Margin = new Thickness(7, 0, 7, 5), VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(2), Background = (Brush)Application.Current.Resources["SubtleFillColorTertiaryBrush"] });
        return g;
    }

    private static Brush Accentish() => (Brush)Application.Current.Resources["AccentGradientBrush"];
}
