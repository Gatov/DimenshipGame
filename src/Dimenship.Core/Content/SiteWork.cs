using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// What a trip to a site does at the site, as the kernel decides it: how long the work lasts, how
/// many sorties it is, what each carries and what lands (the space mining bot spec). It is the one
/// answer to those questions, read by the phase that starts the work, the launch's room check, the
/// return's room reservation and the landing, the snapshot, and the shell's animation, so none of
/// them can work the numbers out a second way and disagree.
/// <para>
/// It is <b>derived, never saved</b>: a function of the site and the craft's hold on the pad it
/// launched from, both of which the catalog answers. Storing the sortie count on the mission was
/// rejected, because a value the catalog can already answer is a value a content edit cannot reach.
/// Stepping each sortie in the kernel was rejected for now as well: nothing can change a trip in
/// flight yet, so a sortie counter would be saved state that decides nothing.
/// </para>
/// <para>
/// A timed site has no sorties (<see cref="Sorties"/> is 0) and keeps its authored work and yields.
/// For a sortie site the amount is the site's one yield capped by the hold, the sorties are as many
/// loads as carry it (the last carrying the remainder), and the work is that many sorties long.
/// Every member is a scalar, so two works compare by value, which the snapshot's equality relies on.
/// </para>
/// </summary>
public sealed record SiteWork(long WorkTicks, int Sorties, long Load, ItemId? Item, long Amount)
{
    /// <summary>No work at all: what a mission whose site the catalog has lost does there.</summary>
    public static SiteWork None { get; } = Timed(0);

    /// <summary>
    /// The most sorties a trip may be. The loader refuses a site past it, so a slip of three zeros in
    /// a load is an error naming the site and not a trip of four thousand sorties.
    /// </summary>
    public const int MaxSorties = 8;

    /// <summary>
    /// The work of a trip to <paramref name="site"/> from a pad whose craft holds
    /// <paramref name="craftHold"/>. A null hold is uncapped: a test-built dock that never authored
    /// one keeps landing the whole yield, as every expedition did before holds existed.
    /// </summary>
    public static SiteWork Of(StratumDefinition site, long? craftHold)
    {
        if (site.Sortie is not { } sortie)
        {
            return Timed(site.WorkTicks ?? 0);
        }

        var yield = site.Yields[0];
        var amount = craftHold is { } hold ? Math.Min(yield.Quantity, hold) : yield.Quantity;
        var sorties = SortiesFor(amount, sortie.Load);
        return new SiteWork(sorties * sortie.Ticks, sorties, sortie.Load, yield.Item, amount);
    }

    /// <summary>
    /// How many sorties of <paramref name="load"/> carry <paramref name="amount"/>, the last carrying
    /// the remainder. The loader checks a site against <see cref="MaxSorties"/> by this same rule, so
    /// the count it refuses is the count a trip would fly.
    /// </summary>
    public static int SortiesFor(long amount, long load) => (int)IntMath.CeilDiv(amount, load);

    private static SiteWork Timed(long workTicks) => new(workTicks, 0, 0, null, 0);

    /// <summary>
    /// What lands from a trip to <paramref name="site"/>, beside what went out: a timed site's
    /// yields as authored, and a sortie site's one item at the amount <see cref="Of"/> carries.
    /// </summary>
    public static IReadOnlyList<ItemAmount> YieldsOf(StratumDefinition site, long? craftHold)
    {
        if (site.Sortie is null)
        {
            return site.Yields;
        }

        var work = Of(site, craftHold);
        return new[] { new ItemAmount(work.Item!.Value, work.Amount) };
    }

    /// <summary>
    /// The sortie under way, 0-based, at <paramref name="workingPermille"/> of the work. The
    /// header's count and the animation's slot both read it, from one permille, so they change on
    /// the same frame whatever the count. 0 for a timed site.
    /// </summary>
    public int SortieAt(int workingPermille) =>
        Sorties == 0 ? 0 : Math.Min(Sorties - 1, Math.Max(0, workingPermille) * Sorties / 1000);

    /// <summary>
    /// The least permille of the work at which <see cref="SortieAt"/> answers
    /// <paramref name="sortie"/>: its slot's start, rounded up so the two agree exactly. A slot laid
    /// out as <c>1000 / n</c> rounded per slot would put the animation's loop a frame away from the
    /// header's count whenever n does not divide 1000. <c>SlotStart(Sorties)</c> is 1000.
    /// </summary>
    public int SlotStart(int sortie) => Sorties == 0 ? 0 : (int)IntMath.CeilDiv(sortie * 1000L, Sorties);
}
