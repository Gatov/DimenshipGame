using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// One bay of the launch holoscreen, numbered from 1. <paramref name="Open"/> false is a bay the
/// trip cannot use, and <paramref name="Note"/> says why; an open bay's note says why it is empty
/// when it is, and is null when it holds <paramref name="Bot"/>.
/// </summary>
public sealed record LaunchBay(int Number, bool Open, ItemId? Bot, string? Note);

/// <summary>
/// One bot type as the pad's hangar holds it. <paramref name="Free"/> is whole bots of free stock,
/// held stock excluded, because a launch takes free stock only and a count that included a bot held
/// for a plan would offer one the kernel then refuses. <paramref name="Taken"/> says the chosen site
/// takes this bot, and a row it does not take carries <paramref name="Note"/> instead.
/// </summary>
public sealed record HangarBot(ItemId Item, int Free, bool Taken, string? Note);

/// <summary>
/// The trip a launch would fly, phase by phase, in ticks: the same numbers the kernel will step, so
/// the screen never promises a trip the craft does not fly. <see cref="Rounds"/> is the sorties at
/// a mining site and 1 at a timed one.
/// </summary>
public readonly record struct TripEstimate(long Prep, long Out, long Work, long Back, int Rounds)
{
    /// <summary>Launch to landing, which is <see cref="TripClock.TripLength"/>.</summary>
    public long Total => Prep + Out + Work + Back;
}

/// <summary>
/// The launch holoscreen's model (launch holoscreen spec, Decisions 3, 4, 5, 9 and 14 at part A's
/// scope): the mission type, the site, the bays, the hangar's bots, the trip estimate, and the
/// <see cref="LaunchExpedition"/> a LAUNCH press would issue. The screen renders it as
/// <c>OperationsFocus</c> renders <see cref="ComposerModel"/>: a choice sets state here, then a
/// <see cref="Refresh"/> against the latest snapshot, and the view draws what the model says.
/// <para>
/// It is <b>built afresh on each opening</b> and nothing about it is parked or saved. The bay's
/// bot is derived (Decision 9: one bot if one is free), so a composer rebuilt from the snapshot
/// shows what one kept across a view change would, and parking it would only be a second copy of
/// the hangar that could go stale. It holds no float and no clock.
/// </para>
/// <para>
/// It adds no launch rule of its own. <see cref="Command"/> is formed whenever the bay holds the
/// site's bot, and a refusal is the kernel's, worded by the kernel (the spec's anti-goal): a
/// composer that re-derived the launch's checks would one day disagree with them, and the screen
/// would then hide a launch the kernel takes or offer one it refuses.
/// </para>
/// <para>
/// The bay keeps two kinds of empty apart (ruling P10). A bay the player emptied with LEAVE EMPTY
/// stays empty across refreshes until the player fills it, because refilling it would undo a choice
/// behind the player's back. A bay that is empty because no bot of the site's type was free (none
/// yet, or its bot left: another launch took it, or a refresh found it gone) fills again on a later
/// refresh once one is free, because nobody chose that emptiness, and a screen open while ASSEMBLE
/// finishes should not need the player to put the new bot in by hand.
/// </para>
/// <para>
/// Every trip takes one bot in part A, so the second bay is drawn closed. Part B adds the count:
/// a site's limit, more open bays, and <c>CLOSED · SITE LIMIT n</c> where the limit closes one.
/// </para>
/// </summary>
public sealed class LaunchComposer
{
    /// <summary>The bays the screen draws, open or not.</summary>
    public const int DrawnBays = 2;

    /// <summary>The second bay's note: true in part A, where every trip takes one bot.</summary>
    public const string ClosedOneBotPerTrip = "CLOSED · ONE BOT PER TRIP";

    /// <summary>An open bay's note when no bot of the site's type is free.</summary>
    public const string AssembleOne = "ASSEMBLE ONE IN ROBOTICS";

    /// <summary>The first bay's note at a site that takes no bot, where the launch still goes.</summary>
    public const string NoBotNeeded = "NO BOT NEEDED";

    private const long WholeBot = 1_000;

    private readonly ContentCatalog _catalog;
    private readonly long? _craftHold;
    private readonly IReadOnlyList<ItemId> _bots;

    private WorldSnapshot? _snapshot;
    private ItemId? _bay;
    private bool _leftEmpty;

    public LaunchComposer(ContentCatalog catalog, Scenario scenario, ExecutorId pad)
    {
        _catalog = catalog;

        var pads = MissionMonitorModel.PadsOf(catalog, scenario);
        var index = pads.ToList().IndexOf(pad);
        if (index < 0)
        {
            throw new ArgumentException($"{pad} is not a Launch Pad of this scenario.", nameof(pad));
        }

        var facility = scenario.Facilities.Single(f => f.Id == pad);
        Pad = pad;
        Hangar = facility.Hangar
                 ?? throw new ArgumentException($"{pad} names no hangar.", nameof(pad));
        Title = $"LAUNCH · PAD {index + 1}";
        _craftHold = catalog.Facility(facility.Archetype)?.CraftHold;
        _bots = catalog.Items.Where(i => i.Bot).Select(i => i.Id).ToList();

        Kinds = Enum.GetValues<MissionKind>().Where(k => catalog.Strata.Any(s => s.Kind == k)).ToList();
        if (Kinds.Count == 0)
        {
            throw new ArgumentException("The catalog has no site to launch to.", nameof(catalog));
        }

        Kind = Kinds[0];
        Site = Sites[0];
    }

    public ExecutorId Pad { get; }

    /// <summary>The storage this pad crews from, where every bot it could send is.</summary>
    public StorageId Hangar { get; }

    /// <summary>"LAUNCH · PAD 1": the pad by its place among the pads, as its Missions feed names it.</summary>
    public string Title { get; }

    /// <summary>The mission kinds some site in the catalog has, in enum order. In part A none is locked.</summary>
    public IReadOnlyList<MissionKind> Kinds { get; }

    public MissionKind Kind { get; private set; }

    /// <summary>The chosen kind's sites, in catalog order.</summary>
    public IReadOnlyList<StratumDefinition> Sites => _catalog.Strata.Where(s => s.Kind == Kind).ToList();

    public StratumDefinition Site { get; private set; }

    public IReadOnlyList<LaunchBay> Bays
    {
        get
        {
            var first = SiteBot is null
                ? new LaunchBay(1, false, null, NoBotNeeded)
                : new LaunchBay(1, true, _bay, _bay is null && !_leftEmpty ? AssembleOne : null);
            return new[] { first, new LaunchBay(2, false, null, ClosedOneBotPerTrip) };
        }
    }

    /// <summary>Every bot the catalog has, in declaration order, with its free count in the hangar.</summary>
    public IReadOnlyList<HangarBot> Stock =>
        _bots.Select(bot =>
        {
            var taken = Site.Requires.Any(r => r.Item == bot);
            return new HangarBot(bot, FreeOf(bot), taken, taken ? null : NotFor(Site.Kind));
        }).ToList();

    public TripEstimate Estimate
    {
        get
        {
            var work = SiteWork.Of(Site, _craftHold);
            var rounds = Site.Sortie is null ? 1 : work.Sorties;
            return new TripEstimate(
                SimulationEngine.LaunchPreparationTicks, Site.TransitTicks, work.WorkTicks, Site.TransitTicks, rounds);
        }
    }

    /// <summary>
    /// The launch a LAUNCH press issues: while the bay holds the site's bot, or the site takes none.
    /// Null otherwise, and the screen's LAUNCH stands disabled.
    /// </summary>
    public LaunchExpedition? Command =>
        SiteBot is null || _bay == SiteBot ? new LaunchExpedition(Pad, Site.Id) : null;

    /// <summary>"NOT FOR MINING": a hangar row's note for a bot the chosen site does not take.</summary>
    public static string NotFor(MissionKind kind) => $"NOT FOR {kind.ToString().ToUpperInvariant()}";

    public void ChooseKind(MissionKind kind)
    {
        if (!Kinds.Contains(kind))
        {
            throw new ArgumentException($"No site of kind {kind} to choose.", nameof(kind));
        }

        Kind = kind;
        Site = Sites[0];
        Reselect();
    }

    public void ChooseSite(StratumId site)
    {
        Site = Sites.FirstOrDefault(s => s.Id == site)
               ?? throw new ArgumentException($"{site} is not a {Kind} site.", nameof(site));
        Reselect();
    }

    /// <summary>
    /// Puts <paramref name="bot"/> in the first bay, or empties it when null (LEAVE EMPTY). A bot
    /// the site does not take, or one the hangar has none free of, is refused: false, and nothing
    /// changes, so the screen can never show a bay the launch would not fly.
    /// </summary>
    public bool Fill(ItemId? bot)
    {
        if (bot is null)
        {
            _bay = null;
            _leftEmpty = true;
            return true;
        }

        if (bot != SiteBot || FreeOf(bot.Value) < 1)
        {
            return false;
        }

        _bay = bot;
        _leftEmpty = false;
        return true;
    }

    /// <summary>
    /// Reads the hangar off <paramref name="snapshot"/>. A bay whose bot is no longer free empties
    /// (another launch took it, or it is gone), and a bay nobody emptied fills once a bot of the
    /// site's type is free; a bay the player emptied is left as it is.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        if (!_leftEmpty)
        {
            _bay = SiteBot is { } bot && FreeOf(bot) >= 1 ? bot : null;
        }
    }

    /// <summary>A new site forgets LEAVE EMPTY, which was a choice about the old one.</summary>
    private void Reselect()
    {
        _leftEmpty = false;
        _bay = null;
        if (_snapshot is not null)
        {
            Refresh(_snapshot);
        }
    }

    /// <summary>The bot the chosen site takes, or null when it takes none.</summary>
    private ItemId? SiteBot =>
        Site.Requires.Select(r => (ItemId?)r.Item).FirstOrDefault(item => _catalog.Item(item!.Value)?.Bot == true);

    private int FreeOf(ItemId bot)
    {
        var stock = _snapshot?.Storages.FirstOrDefault(s => s.Id == Hangar)?.Items.FirstOrDefault(i => i.Id == bot);
        return stock is null ? 0 : (int)((stock.Amount - stock.Held) / WholeBot);
    }
}
