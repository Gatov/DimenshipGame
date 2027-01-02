namespace Dimenship.Shell;

/// <summary>
/// The one size of the glass a mission is shown on: a directive's briefing, a launch and a simulation's setup. They are
/// one projector's glass, so the pane keeps its size and its place whichever mission is on it, and what it holds is
/// fitted to it and never the other way about. Sized by its content, it stood taller for a directive with more orders,
/// grew again as the hint came out, and grew under the player's hand when a site's location went out of date.
/// <para>
/// It answers from the room alone. A parameter for what is shown would be a way back to a glass for each mission.
/// </para>
/// </summary>
public static class MissionGlass
{
    /// <summary>The widest, in pixels: past it a flight plan's parts drift apart and a briefing's lines are too long to read.</summary>
    public const float Width = 1280f;

    /// <summary>
    /// The width over the height, at most. A little squarer than 16:9, for the flight plan, which is a row of craft, route
    /// and site under a header and over a readout: at 16:9 on a short window the boxes of its two bays no longer cleared
    /// each other.
    /// </summary>
    public const float Aspect = 1.6f;

    /// <summary>The glass within a room of <paramref name="roomW"/> by <paramref name="roomH"/> pixels: whole where there is room for it, else what fits.</summary>
    public static (float W, float H) Size(float roomW, float roomH)
    {
        var width = Math.Min(roomW, Width);
        return (width, Math.Min(roomH, width / Aspect));
    }

    /// <summary>
    /// How tall a list on the glass stands so that the glass need not grow: <paramref name="full"/> while there is room,
    /// else what the rest leaves it, and never less than <paramref name="least"/>, under which a list shows nothing worth
    /// scrolling.
    /// </summary>
    /// <param name="glass">The glass's height.</param>
    /// <param name="rest">What everything on the glass but the list needs of it, its margins included.</param>
    public static float ListHeight(float glass, float rest, float full, float least) =>
        Math.Min(full, Math.Max(least, glass - rest));
}
