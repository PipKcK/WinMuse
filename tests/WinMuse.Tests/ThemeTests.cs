using System.IO.Compression;
using WinMuse.Models;
using WinMuse.Services;
using WinMuse.ViewModels;
using Xunit;

namespace WinMuse.Tests;

/// <summary>Themes: the built-in catalog, applying and recognizing a theme, Home, saving, sharing and deleting.</summary>
public class ThemeTests
{
    private static string NewImage(TestApp app, string name = "photo.jpg")
    {
        var path = Path.Combine(app.Folder, name);
        File.WriteAllBytes(path, new byte[] { 0xFF, 0xD8, 0xFF, 1, 2, 3 });
        return path;
    }

    [Fact]
    public void Catalog_HasThreeBaseAndTwelvePhotoThemes_HalfLightHalfDark()
    {
        Assert.Equal(new[] { "Light", "Dark", "OLED" }, BuiltInThemes.Base.Select(t => t.Name));
        Assert.Equal(12, BuiltInThemes.Photo.Count);
        Assert.Equal(6, BuiltInThemes.Photo.Count(t => t.Mode == AppTheme.Light));
        Assert.Equal(6, BuiltInThemes.Photo.Count(t => t.Mode == AppTheme.Dark));
        Assert.Equal(BuiltInThemes.All.Count(), BuiltInThemes.All.Select(t => t.Id).Distinct().Count());
    }

    [Fact]
    public void EveryPhotoTheme_HasItsImageAndAFullCredit()
    {
        foreach (var t in BuiltInThemes.Photo)
        {
            Assert.True(t.HasImage, t.Name);
            Assert.EndsWith(".jpg", t.Image);
            Assert.NotNull(t.Credit);
            Assert.False(string.IsNullOrWhiteSpace(t.Credit!.Author), t.Name);
            Assert.StartsWith("https://unsplash.com/photos/", t.Credit.Url);
            Assert.Equal("Unsplash License", t.Credit.License);
        }
        Assert.Equal(12, BuiltInThemes.PhotoCredits.Count);
    }

    [Fact]
    public void BaseTheme_SetsOnlyModeAccentAndBackground()
    {
        var app = new TestApp();
        app.Settings.Current.ShelfCardColor = ShelfCardColor.Smoke;
        app.Settings.Current.GreetingStyle = GreetingStyle.None;
        var light = BuiltInThemes.Base.Single(t => t.Id == "light");

        app.Themes.Apply(light);

        var s = app.Settings.Current;
        Assert.Equal(AppTheme.Light, s.Theme);
        Assert.Equal(AccentSource.AlbumArt, s.AccentSource);
        Assert.Equal(BackgroundMode.AlbumArt, s.BackgroundMode);
        Assert.Equal(ShelfCardColor.Smoke, s.ShelfCardColor);   // kept
        Assert.Equal(GreetingStyle.None, s.GreetingStyle);       // kept
        Assert.Same(light, app.Themes.Active);
    }

    [Fact]
    public void PhotoTheme_IsActiveUntilAnythingChanges()
    {
        var app = new TestApp();
        var tokyo = BuiltInThemes.Photo.Single(t => t.Id == "tokyo");
        var changed = new List<string>();
        app.Settings.Changed += changed.Add;

        app.Themes.Apply(tokyo);

        Assert.Same(tokyo, app.Themes.Active);
        Assert.Equal(tokyo.Image, app.Settings.Current.WallpaperPath);
        Assert.Contains(nameof(AppSettings.WallpaperPath), changed);
        Assert.Contains(nameof(AppSettings.ShelfCardColor), changed);

        app.Settings.Set(nameof(AppSettings.WallpaperDim), s => s.WallpaperDim = 80);
        Assert.Null(app.Themes.Active); // a hand-made change: no theme is in use
    }

    [Fact]
    public void Home_BuiltInShownByDefault_UserThemesHidden_BaseAlwaysShown()
    {
        var app = new TestApp();
        var paris = BuiltInThemes.Photo.Single(t => t.Id == "paris");
        var mine = app.Themes.SaveCurrent("Mine", null);

        Assert.True(app.Themes.IsOnHome(paris));
        Assert.False(app.Themes.IsOnHome(mine));
        app.Themes.SetOnHome(paris, false);
        app.Themes.SetOnHome(mine, true);
        Assert.False(app.Themes.IsOnHome(paris));
        Assert.True(app.Themes.IsOnHome(mine));

        var dark = BuiltInThemes.Base.Single(t => t.Id == "dark");
        app.Themes.SetOnHome(dark, false); // can't be hidden
        Assert.True(app.Themes.IsOnHome(dark));
    }

    [Fact]
    public void SaveCurrent_CopiesTheImage_AndKeepsOnlyWhatShows()
    {
        var app = new TestApp();
        var image = NewImage(app);
        app.Settings.Set(AppearanceTheme.SettingNames, s =>
        {
            s.Theme = AppTheme.Dark; s.BackgroundMode = BackgroundMode.Wallpaper; s.WallpaperPath = image;
            s.WallpaperBlur = 30; s.AccentSource = AccentSource.Windows;
        });

        var theme = app.Themes.SaveCurrent("  Night drive  ", new ImageCredit(" Me ", "not a link"));

        Assert.Equal("Night drive", theme.Name);
        Assert.NotEqual(image, theme.Image);
        Assert.True(File.Exists(theme.Image));
        Assert.Equal("Me", theme.Credit!.Author);
        Assert.Null(theme.Credit.Url);               // only web links are kept
        Assert.Null(theme.CustomAccent);             // the accent comes from Windows
        Assert.Null(theme.GradientColor1);           // no gradient in this look
        Assert.Contains(theme, app.Settings.Current.UserThemes);
    }

    [Fact]
    public void ExportThenImport_GivesTheSameLookAsANewTheme()
    {
        var app = new TestApp();
        app.Settings.Set(AppearanceTheme.SettingNames, s =>
        {
            s.Theme = AppTheme.Light; s.BackgroundMode = BackgroundMode.Wallpaper; s.WallpaperPath = NewImage(app);
            s.WallpaperBlurStyle = BlurStyle.Lens; s.ShelfCardColor = ShelfCardColor.Tinted;
        });
        var theme = app.Themes.SaveCurrent("Shared", new ImageCredit("Ana", "https://example.com/photo"));
        var file = Path.Combine(app.Folder, "shared" + ThemeLibraryService.FileExtension);

        app.Themes.Export(theme, file);
        var other = new TestApp();
        var imported = other.Themes.Import(file);

        Assert.NotEqual(theme.Id, imported.Id);
        Assert.Equal("Shared", imported.Name);
        Assert.Equal(BlurStyle.Lens, imported.BlurStyle);
        Assert.Equal(ShelfCardColor.Tinted, imported.CardStyle);
        Assert.Equal("Ana", imported.Credit!.Author);
        Assert.True(File.Exists(imported.Image));
        Assert.StartsWith(other.Folder, imported.Image);
        Assert.False(other.Themes.IsOnHome(imported));
    }

    [Fact]
    public void Import_FileThatIsNotATheme_IsRefused()
    {
        var app = new TestApp();
        var file = Path.Combine(app.Folder, "not-a-theme.musictheme");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create)) zip.CreateEntry("readme.txt");
        Assert.Throws<InvalidDataException>(() => app.Themes.Import(file));
        Assert.Empty(app.Settings.Current.UserThemes);
    }

    [Fact]
    public void Import_WithoutItsImage_KeepsTheRestOverTheAlbumArt()
    {
        var app = new TestApp();
        var file = Path.Combine(app.Folder, "no-image.musictheme");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        using (var w = new StreamWriter(zip.CreateEntry("theme.json").Open()))
            w.Write("""{ "Name": "Lost photo", "Mode": "Dark", "Background": "Wallpaper", "Image": "..\\..\\evil.jpg", "CardStyle": "Glass" }""");

        var theme = app.Themes.Import(file);

        Assert.Null(theme.Image);
        Assert.Equal(BackgroundMode.AlbumArt, theme.Background);
        Assert.Equal(ShelfCardColor.Glass, theme.CardStyle);
    }

    [Fact]
    public void Delete_RemovesTheThemeAndItsImage()
    {
        var app = new TestApp();
        app.Settings.Set(AppearanceTheme.SettingNames, s => { s.BackgroundMode = BackgroundMode.Wallpaper; s.WallpaperPath = NewImage(app); });
        var theme = app.Themes.SaveCurrent("Temp", null);
        app.Themes.SetOnHome(theme, true);

        app.Themes.Delete(theme);

        Assert.DoesNotContain(theme, app.Settings.Current.UserThemes);
        Assert.False(File.Exists(theme.Image));
        Assert.False(app.Settings.Current.ThemesOnHome.ContainsKey(theme.Id));
        Assert.Throws<InvalidOperationException>(() => app.Themes.Delete(BuiltInThemes.Photo[0]));
    }

    [Fact]
    public void ViewModel_ListsAll_MarksTheOneInUse_AndFollowsHome()
    {
        var app = new TestApp();
        var vm = new ThemesViewModel(app.Themes, app.Settings);
        vm.Attach();
        Assert.Equal(15, vm.All.Count);
        Assert.Equal(15, vm.OnHome.Count);

        var ocean = vm.All.Single(i => i.Id == "ocean");
        vm.Apply(ocean);
        Assert.True(ocean.IsActive);
        Assert.Single(vm.All, i => i.IsActive);

        ocean.ShowOnHome = false;
        Assert.DoesNotContain(ocean, vm.OnHome);
        Assert.Equal("Photo by dharmendra sahu on Unsplash", ocean.CreditText);
        vm.Detach();
    }

    [Fact]
    public void CardStyles_ClassicFirst_RetiredStylesReadAsClassic()
    {
        Assert.Equal("Classic", CardStyles.All[0].Name);
        Assert.Contains(CardStyles.All, c => c.Style == ShelfCardColor.Tinted);
        Assert.Equal(0, CardStyles.IndexOf(ShelfCardColor.Accent));
    }
}
