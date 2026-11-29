namespace WinMuse.Models;

/// <summary>The card styles offered for Home's rows, in the order they're shown, with their names.</summary>
public static class CardStyles
{
    public sealed record Choice(ShelfCardColor Style, string Name, string Description);

    public static readonly IReadOnlyList<Choice> All = new Choice[]
    {
        new(ShelfCardColor.Neutral, "Classic", "Plain gray cards, a shade off the page."),
        new(ShelfCardColor.Tinted, "Tinted", "Frosted glass tinted with the accent color."),
        new(ShelfCardColor.Glass, "Glass", "Frosted and see-through."),
        new(ShelfCardColor.Smoke, "Smoke", "Deep, half-transparent black."),
        new(ShelfCardColor.Slate, "Slate", "Cool blue-gray."),
        new(ShelfCardColor.Elevated, "Elevated", "Lighter, so cards seem to float."),
        new(ShelfCardColor.Outline, "Outline", "No fill, just an edge."),
        new(ShelfCardColor.None, "None", "No card: art and text sit on the page."),
    };

    /// <summary>Where a style is in <see cref="All"/>; retired styles (Accent, Opposite) read as Classic.</summary>
    public static int IndexOf(ShelfCardColor style) => Math.Max(0, All.ToList().FindIndex(c => c.Style == style));
}
