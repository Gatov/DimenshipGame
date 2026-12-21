using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// What a trip does at its site, as the kernel decides it: how long the work lasts and what lands. It is the one answer
/// to those questions, read by the phase that starts the work, the snapshot and the shell's animation, so none of them
/// can work the numbers out a second way and disagree.
/// <para>
/// It is <b>derived, never saved</b>. A timed site keeps its authored work and lands its yields whole, for any crew,
/// because the archive's one fragment gains nothing from a second pair of hands: <see cref="Item"/> is null and
/// <see cref="Amount"/> 0. A rock field's work is its <see cref="SiteRun"/>, worked out from the programs the crew
/// launched with (mining bot programs spec), and <see cref="Item"/> and <see cref="Amount"/> are what that run lands.
/// A field trip was once cut into sorties flown in even rounds of equal loads; the run replaced them, and what a bot
/// does at a rock is the run's to say, leg by leg.
/// </para>
/// <para>
/// Every member is a scalar, so two works compare by value, which the snapshot's equality relies on.
/// </para>
/// </summary>
public sealed record SiteWork(long WorkTicks, ItemId? Item, long Amount, int Bots = 1)
{
    /// <summary>No work at all: what a mission whose site the catalog has lost does there.</summary>
    public static SiteWork None { get; } = new(0, null, 0);

    /// <summary>
    /// The most rocks a field may have. The loader refuses a field past it, so a pasted list of fifty rocks is an error
    /// naming the site and not a trip the screens cannot draw.
    /// </summary>
    public const int MaxRocks = 8;

    /// <summary>
    /// The farthest a rock may lie, in metres: a million kilometres, past any field a craft works, and small enough that
    /// a rock's millimetres and every flight summed from them stay far inside a <c>long</c>, so a typo in content is
    /// refused at the load and never wraps round into a rock beside the craft.
    /// </summary>
    public const long MostMetres = 1_000_000_000;

    /// <summary>
    /// The work of a trip to <paramref name="site"/>: its <paramref name="run"/> where it is a rock field, its authored
    /// ticks otherwise. A crew below one is a crew of one, because a craft that launched flies with someone.
    /// </summary>
    public static SiteWork Of(StratumDefinition site, SiteRun? run, int bots)
    {
        ArgumentNullException.ThrowIfNull(site);
        var crew = Math.Max(1, bots);
        return run is null
            ? new SiteWork(site.WorkTicks ?? 0, null, 0, crew)
            : new SiteWork(run.WorkTicks, run.Item, run.Landed, crew);
    }

    /// <summary>
    /// The most a trip to <paramref name="site"/> from a pad whose craft is <paramref name="dock"/> can land: a field's
    /// rocks capped by the craft's hold (<see cref="SiteRun.MostLanded"/>), a timed site's yields whole. It is what a
    /// launch checks the pad's hold has room for and what the hold keeps back until the craft lands, whatever the
    /// crew's programs will do, because the programs are the player's and the room has to be there either way.
    /// </summary>
    public static IReadOnlyList<ItemAmount> MostYields(StratumDefinition site, FacilityArchetype? dock)
    {
        ArgumentNullException.ThrowIfNull(site);
        return site.Field is null
            ? site.Yields
            : new[] { new ItemAmount(site.Yields[0].Item, SiteRun.MostLanded(site, dock)) };
    }

    /// <summary>
    /// The most bots one trip to <paramref name="site"/> may carry from a pad whose craft is
    /// <paramref name="dock"/>: the least of the site's <c>botLimit</c> and the craft's bays, exactly
    /// one at a site that requires no bot (a second bay would carry nothing), and one for a dock that
    /// never authored bays. The launch's validation and the launch screen's open bays both ask it, so
    /// the screen can never offer a crew the kernel then refuses, or refuse one it would take.
    /// </summary>
    public static int MostBots(StratumDefinition site, FacilityArchetype? dock) =>
        site.Requires.Count == 0 ? 1 : Math.Min(site.BotLimit, Math.Max(1, dock?.CraftBays ?? 1));
}
