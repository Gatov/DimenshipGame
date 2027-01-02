namespace Dimenship.Shell;

/// <summary>
/// The size of a directive's glass: one for every directive, whatever it says and whichever way its drawing lies.
/// <para>
/// It is a function of the window and of nothing else. Sized from the centre view, the glass shrank and moved each time the console rose or the
/// inspector opened, and sized from its words it stood taller for a long directive than for the one before it, so no two came up in the same place.
/// What does not fit is scrolled inside it.
/// </para>
/// </summary>
public static class BriefingGlass
{
    /// <summary>The widest it grows, in pixels: past it, the orders' lines run longer than reads at a glance.</summary>
    public const float MaxWidth = 1200f;

    /// <summary>Sixteen to nine at <see cref="MaxWidth"/>, and smaller in that shape where the window less <paramref name="inset"/> a side and the emitter's <paramref name="reach"/> under it is smaller.</summary>
    public static (float Width, float Height) Size((float Width, float Height) window, float inset, float reach)
    {
        var width = Math.Min(window.Width - (2 * inset), MaxWidth);
        width = Math.Max(0, Math.Min(width, (window.Height - (2 * inset) - reach) * 16f / 9f));
        return (MathF.Floor(width), MathF.Floor(width * 9f / 16f));
    }
}
