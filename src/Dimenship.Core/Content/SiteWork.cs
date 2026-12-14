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
/// <para>
/// <b>A crew flies the sorties in rounds</b> (launch holoscreen spec, step B). <see cref="Bots"/>
/// bots fly at once, one sortie each, so the work is <see cref="Rounds"/> rounds of the sortie's
/// ticks and the last round carries what is left (<see cref="SortiesIn"/>). The amount is the
/// site's whatever the crew: a second bot saves time and mines nothing more. A timed site keeps
/// its authored work for any crew, because the archive's one fragment gains nothing from a second
/// pair of hands. The crew defaults to one, so a one-bot work compares equal to the record every
/// trip had before crews existed, and a world that launches one bot is byte-identical to one that
/// could launch no other. The crew is read off the mission's manifest (<c>Resolver.WorkOf</c>) and
/// stored nowhere else.
/// </para>
/// </summary>
public sealed record SiteWork(long WorkTicks, int Sorties, long Load, ItemId? Item, long Amount, int Bots = 1)
{
    /// <summary>No work at all: what a mission whose site the catalog has lost does there.</summary>
    public static SiteWork None { get; } = Timed(0, 1);

    /// <summary>
    /// The most sorties a trip may be. The loader refuses a site past it, so a slip of three zeros in
    /// a load is an error naming the site and not a trip of four thousand sorties.
    /// </summary>
    public const int MaxSorties = 8;

    /// <summary>
    /// The work of a trip to <paramref name="site"/> from a pad whose craft holds
    /// <paramref name="craftHold"/>, flown by a crew of <paramref name="bots"/>. A null hold is
    /// uncapped: a test-built dock that never authored one keeps landing the whole yield, as every
    /// expedition did before holds existed. A crew below one is a crew of one, because a craft that
    /// launched flies its sorties with someone, and a round count divided by zero is no answer.
    /// </summary>
    public static SiteWork Of(StratumDefinition site, long? craftHold, int bots = 1)
    {
        var crew = Math.Max(1, bots);
        if (site.Sortie is not { } sortie)
        {
            return Timed(site.WorkTicks ?? 0, crew);
        }

        var yield = site.Yields[0];
        var amount = craftHold is { } hold ? Math.Min(yield.Quantity, hold) : yield.Quantity;
        var sorties = SortiesFor(amount, sortie.Load);
        return new SiteWork(RoundsFor(sorties, crew) * sortie.Ticks, sorties, sortie.Load, yield.Item, amount, crew);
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

    /// <summary>
    /// How many rounds the crew flies: the sorties over the bots, rounded up, so a last round with
    /// fewer sorties than bots is still a round. 0 for a timed site, which has no sorties.
    /// </summary>
    public int Rounds => RoundsFor(Sorties, Bots);

    private static int RoundsFor(int sorties, int bots) => (int)IntMath.CeilDiv(sorties, Math.Max(1, bots));

    /// <summary>
    /// How many sorties of <paramref name="load"/> carry <paramref name="amount"/>, the last carrying
    /// the remainder. The loader checks a site against <see cref="MaxSorties"/> by this same rule, so
    /// the count it refuses is the count a trip would fly.
    /// </summary>
    public static int SortiesFor(long amount, long load) => (int)IntMath.CeilDiv(amount, load);

    private static SiteWork Timed(long workTicks, int bots) => new(workTicks, 0, 0, null, 0, bots);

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
    /// The round under way, 0-based, at <paramref name="workingPermille"/> of the work. The
    /// header's count and the animation's slot both read it, from one permille, so they change on
    /// the same frame whatever the count. With one bot a round is a sortie, so this answers what the
    /// sortie under way always was. 0 for a timed site.
    /// </summary>
    public int RoundAt(int workingPermille) =>
        Rounds == 0 ? 0 : Math.Min(Rounds - 1, Math.Max(0, workingPermille) * Rounds / 1000);

    /// <summary>
    /// The least permille of the work at which <see cref="RoundAt"/> answers
    /// <paramref name="round"/>: its slot's start, rounded up so the two agree exactly. A slot laid
    /// out as <c>1000 / n</c> rounded per slot would put the animation's loop a frame away from the
    /// header's count whenever n does not divide 1000. <c>RoundStart(Rounds)</c> is 1000.
    /// </summary>
    public int RoundStart(int round) => Rounds == 0 ? 0 : (int)IntMath.CeilDiv(round * 1000L, Rounds);

    /// <summary>
    /// How many sorties fly in <paramref name="round"/>: the whole crew in every round but the
    /// last, which carries what is left, and none outside the rounds. Three sorties for two bots
    /// is a round of two and a round of one, so the second bot sits the last round out rather than
    /// flying a sortie the amount does not have.
    /// </summary>
    public int SortiesIn(int round) =>
        round < 0 || round >= Rounds ? 0 : Math.Min(Bots, Sorties - (round * Bots));
}
