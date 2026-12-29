using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

/// <summary>
/// What a trip does at its site, as the kernel decides it: how long the work lasts and what lands. It is the one answer
/// to those questions, read by the phase that starts the work, the snapshot and the shell's animation, so none of them
/// can work the numbers out a second way and disagree.
/// <para>
/// It is <b>derived, never saved</b>. A timed site keeps its authored work and lands its yields whole, for any crew,
/// because the archive's one fragment gains nothing from a second pair of hands: <see cref="Item"/> is null and
/// <see cref="Amount"/> 0. A rock field's work is its <see cref="FieldRun"/>, worked out from the trip's seed and the
/// programs the crew launched with (seeded rock field spec), and <see cref="Item"/> and <see cref="Amount"/> are what that run lands.
/// A field trip was once cut into sorties flown in even rounds of equal loads; the run replaced them, and what a bot
/// does at a rock is the run's to say, leg by leg.
/// </para>
/// <para>
/// Every member is a scalar, so two works compare by value, which the snapshot's equality relies on.
/// </para>
/// </summary>
public sealed record SiteWork(long WorkTicks, ItemId? Item, long Amount)
{
    /// <summary>No work at all: what a mission whose site the catalog has lost does there.</summary>
    public static SiteWork None { get; } = new(0, null, 0);

    /// <summary>
    /// The work of a trip to <paramref name="site"/>: its <paramref name="run"/> where it is a rock field, its authored
    /// ticks otherwise.
    /// </summary>
    public static SiteWork Of(StratumDefinition site, FieldRun? run)
    {
        ArgumentNullException.ThrowIfNull(site);
        return run is null
            ? new SiteWork(site.WorkTicks ?? 0, null, 0)
            : new SiteWork(run.WorkTicks, run.Item, run.Landed);
    }

    /// <summary>
    /// The most a trip to <paramref name="site"/> from a pad whose craft is <paramref name="dock"/> can land: the least a
    /// field holds and the scrap of its largest swarm, capped by the craft's hold (<see cref="FieldRun.MostLanded"/>), a timed site's yields whole. It is what a
    /// launch checks the pad's hold has room for and what the hold keeps back until the craft lands, whatever the
    /// crew's programs will do, because the programs are the player's and the room has to be there either way.
    /// </summary>
    public static IReadOnlyList<ItemAmount> MostYields(StratumDefinition site, FacilityArchetype? dock)
    {
        ArgumentNullException.ThrowIfNull(site);
        return site.Field is null
            ? site.Yields
            : new[] { new ItemAmount(site.Yields[0].Item, FieldRun.MostLanded(site, dock)) };
    }

    /// <summary>
    /// The most bots one trip to <paramref name="site"/> may carry from a pad whose craft is
    /// <paramref name="dock"/>: the least of the site's <c>botLimit</c> and the craft's bays, exactly
    /// one at a site that takes no bot (a second bay would carry nothing), and one for a dock that
    /// never authored bays. The launch's validation and the launch screen's open bays both ask it, so
    /// the screen can never offer a crew the kernel then refuses, or refuse one it would take.
    /// </summary>
    public static int MostBots(StratumDefinition site, FacilityArchetype? dock) =>
        site.Purpose is null ? 1 : Math.Min(site.BotLimit, Math.Max(1, dock?.CraftBays ?? 1));

    /// <summary>
    /// Whether a launch to <paramref name="site"/> takes a bot that can do <paramref name="reading"/> (bot equipment spec,
    /// Decision 6): one whose tool is for the site's work, and at a timed site one that can do it. A field takes a bot that
    /// cannot, which stays aboard and is told of in the trip's report. A timed site has no report to say it in, and the
    /// story's next plate rises when its trip is home, so a trip that did nothing must not be able to happen. The launch and
    /// the launch screen both ask it, so the screen cannot offer a bot the kernel refuses.
    /// </summary>
    public static bool Takes(StratumDefinition site, BotReading reading)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(reading);
        return site.Purpose is { } purpose && reading.Purpose == purpose && Bars(site, reading) == BotLack.None;
    }

    /// <summary>
    /// What keeps a bot from the work of <paramref name="site"/> once it is there, or <see cref="BotLack.None"/>: at a field what the trip itself
    /// asks (<see cref="BotReading.Lack(FieldRules)"/>), so a screen cannot say that a bot stays aboard which the trip sends out.
    /// </summary>
    public static BotLack LackAt(StratumDefinition site, BotReading reading)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(reading);
        return site.Field is { } field ? reading.Lack(field) : reading.Lack(atField: false);
    }

    /// <summary>
    /// What a bot lacks that has <paramref name="site"/> turn it away, or <see cref="BotLack.None"/>: at a timed site whatever keeps it from
    /// the work, and at a field only a tool, since without one it is a bot for no site at all. <see cref="Takes"/> asks it and the launch words
    /// its refusal by it, so a bot is never refused for one reason and told another.
    /// </summary>
    internal static BotLack Bars(StratumDefinition site, BotReading reading) =>
        site.Field is null || reading.Purpose is null ? reading.Lack(atField: false) : BotLack.None;
}
