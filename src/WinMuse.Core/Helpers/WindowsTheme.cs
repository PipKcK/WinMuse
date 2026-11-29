using Windows.UI.ViewManagement;

namespace WinMuse.Helpers;

/// <summary>Whether Windows is set to dark mode for apps.</summary>
public static class WindowsTheme
{
    public static bool IsDark()
    {
        try
        {
            var background = new UISettings().GetColorValue(UIColorType.Background);
            return background.R + background.G + background.B < 3 * 128;
        }
        catch (Exception ex)
        {
            AppPaths.Log("Windows theme: " + ex.Message);
            return true;
        }
    }
}
