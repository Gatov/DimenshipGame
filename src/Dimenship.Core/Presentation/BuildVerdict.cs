using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>What an unbuilt slot's build would meet now, in one word; see <see cref="BuildVerdict"/>.</summary>
public enum BuildVerdictKind
{
    /// <summary>BUILD would be accepted, and everything it takes is in storage or being made.</summary>
    Ready,

    /// <summary>BUILD would be accepted, and the order would wait for an item nobody is making.</summary>
    Short,

    /// <summary>BUILD would be refused.</summary>
    Refused,
}

/// <summary>
/// A <see cref="BuildQuote"/> boiled down to what an unbuilt card has room for (issue #80, UX-07): whether BUILD would
/// be accepted now, and if it would wait, for which item. Choosing the next build is the unfinished vessel's main
/// decision, and until this the answer was in the inspector alone, so comparing three slots took three selections.
/// <para>
/// The first that holds wins. A refusal, because it is all that blocks: a refused build that is also short reads
/// refused, never short. Then the first ingredient lacked that nobody is making, because that is what the player has to
/// see to. One lacked and being made is no shortage: the order gets it by itself,
/// and the quote's <see cref="BuildQuote.Notes"/> do not move the verdict: they are warnings the inspector shows, and a
/// card that turned amber for <c>WILL OVERFILL STORAGE</c> would cry wolf on a build that goes ahead.
/// </para>
/// </summary>
public sealed record BuildVerdict(BuildVerdictKind Kind, ItemId? Item)
{
    /// <summary>The verdict on <paramref name="quote"/>.</summary>
    public static BuildVerdict Of(BuildQuote quote)
    {
        ArgumentNullException.ThrowIfNull(quote);
        if (quote.Refusal is not null)
        {
            return new BuildVerdict(BuildVerdictKind.Refused, null);
        }

        return quote.Takes.FirstOrDefault(t => t is { Lacked: > 0, BeingMade: false }) is { } lacked
            ? new BuildVerdict(BuildVerdictKind.Short, lacked.Item)
            : new BuildVerdict(BuildVerdictKind.Ready, null);
    }
}
