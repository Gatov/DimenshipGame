using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>What an unbuilt slot's build would meet now, in one word; see <see cref="BuildVerdict"/>.</summary>
public enum BuildVerdictKind
{
    /// <summary>BUILD would be accepted, and nothing it takes is missing.</summary>
    Ready,

    /// <summary>BUILD would be accepted, and the order would wait for an item storage lacks.</summary>
    Short,

    /// <summary>BUILD would be accepted, and a raw material only mining brings (or the slow gathering) is missing.</summary>
    NeedsMining,

    /// <summary>BUILD would be refused.</summary>
    Refused,
}

/// <summary>
/// A <see cref="BuildQuote"/> boiled down to what an unbuilt card has room for (issue #80, UX-07): whether BUILD would
/// be accepted now, and if it would wait, for which item. Choosing the next build is the unfinished vessel's main
/// decision, and until this the answer was in the inspector alone, so comparing three slots took three selections.
/// <para>
/// The first that holds wins. A refusal, because it is all that blocks: a refused build that is also short reads
/// refused, never short. Then a shortage, before mining, because a shortage is what the order waits on while mining
/// is only how the rest arrives. A raw material the reactors simply make is no shortage (<see cref="RawNeed.NeedsMining"/>),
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

        if (quote.Short.Count > 0)
        {
            return new BuildVerdict(BuildVerdictKind.Short, quote.Short[0].Item);
        }

        return quote.Raws.FirstOrDefault(r => r.NeedsMining) is { } mined
            ? new BuildVerdict(BuildVerdictKind.NeedsMining, mined.Item)
            : new BuildVerdict(BuildVerdictKind.Ready, null);
    }
}
