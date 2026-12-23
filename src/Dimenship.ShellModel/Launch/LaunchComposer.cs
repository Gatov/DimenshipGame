using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// One bay of the launch holoscreen, numbered from 1. <paramref name="Open"/> false is a bay the
/// trip cannot use, and <paramref name="Note"/> says why; an open bay's note says why it is empty
/// when it is, and is null when it holds <paramref name="Bot"/>. <paramref name="Program"/> is what the bot aboard
/// flies (mining bot programs spec, Decision 7): the one chosen for the bay, else its type's launch program; null for
/// an empty bay and for a bot no program is for.
/// </summary>
public sealed record LaunchBay(int Number, bool Open, ItemId? Bot, string? Note, ProgramId? Program = null);

/// <summary>
/// One bot type as the pad's hangar holds it. <paramref name="Free"/> is whole bots of free stock,
/// held stock excluded, because a launch takes free stock only and a count that included a bot held
/// for a plan would offer one the kernel then refuses. <paramref name="Taken"/> says the chosen site
/// takes this bot, and a row it does not take carries <paramref name="Note"/> instead.
/// </summary>
public sealed record HangarBot(ItemId Item, int Free, bool Taken, string? Note);

/// <summary>
/// The trip a launch would fly, phase by phase, in ticks. At a timed site they are the numbers the kernel will step. At a
/// rock field nobody can say how long the work is before the craft has seen the field, so <see cref="Typical"/> is the
/// range the bays' crew makes over the sample fields (<see cref="TripSamples"/>), and <see cref="Work"/>,
/// <see cref="Total"/>, <see cref="OneBotTotal"/> and <see cref="Saving"/> are the middles of their ranges.
/// <see cref="OneBotTotal"/> is the same trip flown by one bot on the first bay's program, the ghost a bigger crew is
/// measured against, so <see cref="Saving"/> is what the crew in the bays buys and is 0 for one bot.
/// </summary>
public readonly record struct TripEstimate(long Prep, long Out, long Work, long Back, long OneBotTotal, TripRange Typical)
{
    /// <summary>Launch to landing, which is <see cref="TripClock.TripLength"/> of the middle sample.</summary>
    public long Total => Prep + Out + Work + Back;

    /// <summary>The ticks the crew saves against one bot.</summary>
    public long Saving => OneBotTotal - Total;
}

/// <summary>
/// The launch holoscreen's model (launch holoscreen spec, Decisions 3, 4, 5, 9 and 14): the mission
/// type, the site, the bays, the hangar's bots, the trip estimate, and the
/// <see cref="LaunchExpedition"/> a LAUNCH press would issue. The screen only renders
/// it, as the inspector renders <see cref="MakeHereModel"/>: a choice sets state here, then a
/// <see cref="Refresh"/> against the latest snapshot, and the view draws what the model says.
/// <para>
/// It is <b>built afresh on each opening</b> and nothing about it is parked or saved. The bays'
/// bots are derived (Decision 9: the crew last sent on a trip of this kind, clipped to the free bots
/// and both limits), so a composer rebuilt from the snapshot shows what one kept across a view
/// change would, and parking it would only be a second copy of the hangar that could go stale. The
/// remembered crew is read off the snapshot's missions, the manifest of the latest of the kind, and
/// stored nowhere: a count kept here would be lost on every opening, and one kept in the world would
/// be the count stored a second way. It holds no float and no clock.
/// </para>
/// <para>
/// It adds no launch rule of its own beyond the limits the content states: a bay past the least of
/// the site's <c>botLimit</c> and the pad's <c>craftBays</c> is closed, because a bay the content
/// forbids is not a choice to offer. <see cref="Command"/> is formed whenever a bay holds the site's
/// bot, and a refusal is the kernel's, worded by the kernel (the spec's anti-goal): a composer that
/// re-derived the launch's checks would one day disagree with them, and the screen would then hide a
/// launch the kernel takes or offer one it refuses.
/// </para>
/// <para>
/// A site the story still holds back (step C) is shown and refused, never hidden: <see cref="KindLock"/>
/// and <see cref="SiteLock"/> say why, and <see cref="ChooseKind"/> and <see cref="ChooseSite"/> will not
/// take it. Locked or not is <see cref="StoryLock.ClosedBy"/> over the latest snapshot's
/// <see cref="WorldSnapshot.StoryLocks"/> and <see cref="WorldSnapshot.StoryFlags"/>, the very test the
/// kernel's launch makes, so the screen cannot offer a site the kernel refuses as closed. Before the
/// first <see cref="Refresh"/> there is no snapshot and nothing reads as locked; the opening kind and
/// site are then the first in declaration order, and the first refresh that finds the chosen one
/// locked moves to the first open kind and its first open site. Flags are only ever added, so a
/// later refresh can open a site and never close one.
/// </para>
/// <para>
/// Each bay keeps two kinds of empty apart (ruling P10, per bay). A bay the player emptied with
/// LEAVE EMPTY stays empty across refreshes until the player fills it, because refilling it would
/// undo a choice behind the player's back. A bay that is empty because no bot of the site's type was
/// free (none yet, or its bot left: another launch took it, or a refresh found it gone) fills again
/// on a later refresh once one is free, because nobody chose that emptiness, and a screen open while
/// ASSEMBLE finishes should not need the player to put the new bot in by hand. Bots go to the bays
/// in bay order, so a bot that leaves empties the last bay that held one and never the first.
/// </para>
/// </summary>
public sealed class LaunchComposer
{
    /// <summary>An open bay's note when no bot of the site's type is free for it.</summary>
    public const string AssembleOne = "ASSEMBLE ONE IN ROBOTICS";

    /// <summary>The first bay's note at a site that takes no bot, where the launch still goes.</summary>
    public const string NoBotNeeded = "NO BOT NEEDED";

    /// <summary>
    /// A filled bay's note when the trip with its bot is no shorter, on the middle sample, than the trip without it, as
    /// a bot whose program finds it nothing to do, so the screen says so rather than let the player spend a bot on a
    /// trip it does not shorten.
    /// </summary>
    public const string SavesNoTime = "SAVES NO TIME";

    private readonly ContentCatalog _catalog;
    private readonly int _craftBays;
    private readonly IReadOnlyList<ItemId> _bots;

    private readonly ItemId?[] _aboard;
    private readonly BayChoice[] _choices;

    /// <summary>The program chosen for each bay, or null where the player chose none and its launch program flies.</summary>
    private readonly ProgramId?[] _programs;

    /// <summary>
    /// The crews already flown over the samples, by what decides a flight (<see cref="Typical"/>). The screen reads the
    /// estimate and the bays on every snapshot, and twenty runs for each of them would be flown again on every tick.
    /// </summary>
    private readonly Dictionary<string, TripRange> _flown = new();
    private WorldSnapshot? _snapshot;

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
        PadName = $"PAD {index + 1}";
        Dock = catalog.Facility(facility.Archetype);

        // A dock that never authored bays has one, as the kernel reads it (Ruling TB1-2).
        _craftBays = Math.Max(1, Dock?.CraftBays ?? 1);
        _aboard = new ItemId?[_craftBays];
        _choices = new BayChoice[_craftBays];
        _programs = new ProgramId?[_craftBays];
        _bots = catalog.Items.Where(i => i.Bot).Select(i => i.Id).ToList();

        Kinds = Enum.GetValues<MissionKind>().Where(k => catalog.Strata.Any(s => s.Kind == k)).ToList();
        if (Kinds.Count == 0)
        {
            throw new ArgumentException("The catalog has no site to launch to.", nameof(catalog));
        }

        Kind = Kinds[0];
        Site = Sites[0];
    }

    /// <summary>
    /// What the player last did to a bay. <see cref="Auto"/> is nothing, and the pre-fill decides;
    /// <see cref="Filled"/> and <see cref="Emptied"/> are choices a refresh keeps.
    /// </summary>
    private enum BayChoice
    {
        Auto,
        Filled,
        Emptied,
    }

    public ExecutorId Pad { get; }

    /// <summary>The storage this pad crews from, where every bot it could send is.</summary>
    public StorageId Hangar { get; }

    /// <summary>"LAUNCH · PAD 1": the pad by its place among the pads, as its Missions feed names it.</summary>
    public string Title => $"LAUNCH · {PadName}";

    /// <summary>"PAD 1", numbered once here, so the screen's title and its lines cannot number one pad two ways.</summary>
    public string PadName { get; }

    /// <summary>What the pad is, for what its craft carries and how many bays it has; null for one the catalog lost.</summary>
    public FacilityArchetype? Dock { get; }

    /// <summary>
    /// The mission kinds some site in the catalog has, in enum order, a locked one included: the
    /// screen draws it with its <see cref="KindLock"/> rather than leaving a gap the player cannot read.
    /// </summary>
    public IReadOnlyList<MissionKind> Kinds { get; }

    public MissionKind Kind { get; private set; }

    /// <summary>The chosen kind's sites, in catalog order, a locked one included (<see cref="SiteLock"/>).</summary>
    public IReadOnlyList<StratumDefinition> Sites => _catalog.Strata.Where(s => s.Kind == Kind).ToList();

    public StratumDefinition Site { get; private set; }

    /// <summary>
    /// The bays a trip to the chosen site may fill: <see cref="SiteWork.MostBots"/>, the very number
    /// the kernel checks a launch against (the least of the site's <c>botLimit</c> and the pad's
    /// <c>craftBays</c>, and one where the site takes no bot), so the screen and the kernel cannot
    /// count the most one launch may carry two ways.
    /// </summary>
    public int OpenBays => SiteWork.MostBots(Site, Dock);

    /// <summary>"CLOSED · SITE LIMIT 1": a bay the site's limit closes.</summary>
    public static string ClosedSiteLimit(int n) => $"CLOSED · SITE LIMIT {n}";

    /// <summary>
    /// One bay per bay of the pad's craft, in bay order. A bay past <see cref="OpenBays"/> is closed
    /// with the limit. At a site that takes no bot every bay is closed and the first says why the
    /// launch still goes.
    /// </summary>
    public IReadOnlyList<LaunchBay> Bays
    {
        get
        {
            var limit = OpenBays;
            var spare = SiteBot is { } bot ? FreeOf(bot) - Crew : 0;
            var bays = new List<LaunchBay>(_craftBays);
            var ordinal = 0;
            for (var i = 0; i < _craftBays; i++)
            {
                var number = i + 1;
                if (SiteBot is null)
                {
                    bays.Add(new LaunchBay(number, false, null, number == 1 ? NoBotNeeded : ClosedSiteLimit(limit)));
                }
                else if (number > OpenBays)
                {
                    bays.Add(new LaunchBay(number, false, null, ClosedSiteLimit(limit)));
                }
                else if (_aboard[i] is not { } aboard)
                {
                    var missing = _choices[i] != BayChoice.Emptied && spare < 1;
                    bays.Add(new LaunchBay(number, true, null, missing ? AssembleOne : null));
                }
                else
                {
                    ordinal++;
                    bays.Add(new LaunchBay(
                        number, true, aboard, ordinal >= 2 && AddsNoRound(ordinal) ? SavesNoTime : null, ProgramOf(i)?.Id));
                }
            }

            return bays;
        }
    }

    /// <summary>How many bays hold a bot: the crew a LAUNCH press sends.</summary>
    public int Crew => _aboard.Count(bot => bot is not null);

    /// <summary>Every bot the catalog has, in declaration order, with its free count in the hangar.</summary>
    public IReadOnlyList<HangarBot> Stock =>
        _bots.Select(bot =>
        {
            var taken = Site.Requires.Any(r => r.Item == bot);
            return new HangarBot(bot, FreeOf(bot), taken, taken ? null : NotFor(Site.Kind));
        }).ToList();

    /// <summary>
    /// The trip the crew in the bays would fly, over the sample fields at a rock field, beside the one-bot trip. An
    /// empty craft is estimated as one bot, which is what a site taking no bot flies and what filling one bay would.
    /// </summary>
    public TripEstimate Estimate
    {
        get
        {
            var crew = Flown();
            var typical = Typical(crew);
            var legs = SimulationEngine.LaunchPreparationTicks + (2 * Site.TransitTicks);
            return new TripEstimate(
                SimulationEngine.LaunchPreparationTicks, Site.TransitTicks, typical.Middle - legs, Site.TransitTicks,
                Typical(crew.Take(1).ToList()).Middle, typical);
        }
    }

    /// <summary>
    /// How many sample fields this composer has flown, which only a change of site, of a bay's bot or of the text of a
    /// bay's program may raise. Read by the tests, which could not otherwise tell a kept range from one flown again.
    /// </summary>
    public int SamplesFlown { get; private set; }

    /// <summary>
    /// That the bot aboard carries its mission, at an investigation, where the player might look for a program to
    /// choose; null with nobody aboard and at every other kind. It is words only, and <see cref="Command"/> does not
    /// read it.
    /// </summary>
    public string? MissionNote => Kind == MissionKind.Investigation && Crew > 0 ? EvidenceMission.Uploaded : null;

    /// <summary>
    /// The launch a LAUNCH press issues: the crew in the bays, or one at a site that takes no bot,
    /// as the kernel counts it. Null while a site that needs a bot has none aboard, and the screen's
    /// LAUNCH stands disabled.
    /// </summary>
    public LaunchExpedition? Command
    {
        get
        {
            if (SiteBot is null)
            {
                return new LaunchExpedition(Pad, Site.Id, 1);
            }

            if (Crew == 0)
            {
                return null;
            }

            // Each bay's program in bay order, so the kernel flies exactly the run estimated; none at a site whose bots
            // run no program, which the kernel would refuse. The bays are the ones that hold a bot, so a craft whose bay 1
            // the player left empty sends its bot from bay 2, and the report numbers it as this screen does.
            var filled = Enumerable.Range(0, _craftBays).Where(i => _aboard[i] is not null).ToList();
            var bays = filled.Select(i => i + 1).ToList();
            var programs = filled.Select(ProgramOf).ToList();
            return programs.All(p => p is not null) && Site.Field is not null
                ? new LaunchExpedition(Pad, Site.Id, Crew, programs.Select(p => p!.Id).ToList(), bays)
                : new LaunchExpedition(Pad, Site.Id, Crew, null, bays);
        }
    }

    /// <summary>
    /// The programs bay <paramref name="bay"/> (from 1) may fly: its bot type's, built-ins first, as the Programs screen
    /// lists them. Empty for an empty bay, a bot no program is for, and a site whose bots run none.
    /// </summary>
    public IReadOnlyList<ProgramRow> ProgramsFor(int bay)
    {
        if (bay < 1 || bay > _craftBays || _aboard[bay - 1] is not { } bot || Site.Field is null)
        {
            return Array.Empty<ProgramRow>();
        }

        return _snapshot is not null
            ? ProgramTargets.Programs(_snapshot, ProgramFor.OfBot(bot))
            : _catalog.Programs.Where(p => p.For == ProgramFor.OfBot(bot))
                .Select(p => new ProgramRow(p.Id, p.Label, true, Array.Empty<string>())).ToList();
    }

    /// <summary>
    /// Sets what bay <paramref name="bay"/>'s bot flies. A program not in <see cref="ProgramsFor"/> is refused: false,
    /// and nothing changes. The choice holds across refreshes until the bay is emptied or takes another type of bot.
    /// </summary>
    public bool ChooseProgram(int bay, ProgramId program)
    {
        if (ProgramsFor(bay).All(p => p.Id != program))
        {
            return false;
        }

        _programs[bay - 1] = program;
        return true;
    }

    /// <summary>"NOT FOR MINING": a hangar row's note for a bot the chosen site does not take.</summary>
    public static string NotFor(MissionKind kind) => $"NOT FOR {kind.ToString().ToUpperInvariant()}";

    /// <summary>
    /// Why <paramref name="kind"/> cannot be chosen, or null while some site of it is open: the
    /// <see cref="LawyerRequest.Reason"/> of the flag its first site, in catalog order, waits for.
    /// </summary>
    public string? KindLock(MissionKind kind)
    {
        var sites = SitesOf(kind).ToList();
        return sites.Count == 0 || sites.Any(s => ClosedBy(s) is null)
            ? null
            : LawyerRequest.Reason(ClosedBy(sites[0])!);
    }

    /// <summary>Why <paramref name="site"/> cannot be chosen, or null while it is open (or unknown).</summary>
    public string? SiteLock(StratumId site) =>
        _catalog.Stratum(site) is { } stratum && ClosedBy(stratum) is { } flag
            ? LawyerRequest.Reason(flag)
            : null;

    /// <summary>
    /// Chooses <paramref name="kind"/> and its first open site. A kind the story still holds back is
    /// refused: false, and nothing changes. A kind with no site at all is a caller's error and throws.
    /// </summary>
    public bool ChooseKind(MissionKind kind)
    {
        if (!Kinds.Contains(kind))
        {
            throw new ArgumentException($"No site of kind {kind} to choose.", nameof(kind));
        }

        if (KindLock(kind) is not null)
        {
            return false;
        }

        Kind = kind;
        Site = FirstOpenSite(kind);
        Reselect();
        return true;
    }

    /// <summary>
    /// Chooses <paramref name="site"/> among the chosen kind's. A site the story still holds back is
    /// refused: false, and nothing changes. A site not of the chosen kind is a caller's error and throws.
    /// </summary>
    public bool ChooseSite(StratumId site)
    {
        var chosen = Sites.FirstOrDefault(s => s.Id == site)
                     ?? throw new ArgumentException($"{site} is not a {Kind} site.", nameof(site));
        if (ClosedBy(chosen) is not null)
        {
            return false;
        }

        Site = chosen;
        Reselect();
        return true;
    }

    /// <summary>
    /// Puts <paramref name="bot"/> in bay <paramref name="bay"/> (from 1), or empties it when null
    /// (LEAVE EMPTY). A closed bay, a bot the site does not take, or one more bot than the hangar has
    /// free is refused: false, and nothing changes, so the screen can never show bays the launch
    /// would not fly.
    /// </summary>
    public bool Fill(int bay, ItemId? bot)
    {
        if (SiteBot is null || bay < 1 || bay > OpenBays)
        {
            return false;
        }

        var i = bay - 1;
        if (bot is null)
        {
            _aboard[i] = null;
            _programs[i] = null;
            _choices[i] = BayChoice.Emptied;
            return true;
        }

        if (bot != SiteBot || (_aboard[i] is null && FreeOf(bot.Value) - Crew < 1))
        {
            return false;
        }

        if (_aboard[i] != bot)
        {
            _programs[i] = null;
        }

        _aboard[i] = bot;
        _choices[i] = BayChoice.Filled;
        return true;
    }

    /// <summary>
    /// Reads the hangar off <paramref name="snapshot"/> and fills the bays again (Decision 9): in bay
    /// order, every bay the player filled and every bay up to the remembered crew the player has not
    /// emptied takes a free bot while one is left. A bay whose bot is no longer free empties, and fills
    /// again once one is; a bay the player emptied is left as it is.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        if (ClosedBy(Site) is null)
        {
            Settle();
            return;
        }

        // The choice made before this snapshot (the opening one, or one taken before the first
        // refresh) turns out to be held back by the story: move to the first open kind and site.
        // With nothing open anywhere the choice stays, and the kernel's refusal says why.
        var open = Kinds.FirstOrDefault(k => KindLock(k) is null, Kind);
        if (KindLock(open) is null)
        {
            Kind = open;
            Site = FirstOpenSite(open);
        }

        Reselect();
    }

    private void Settle()
    {
        var bot = SiteBot;
        var free = bot is { } b ? FreeOf(b) : 0;
        var auto = Math.Min(Remembered(), OpenBays);
        for (var i = 0; i < _craftBays; i++)
        {
            var wanted = bot is not null && i < OpenBays
                         && (_choices[i] == BayChoice.Filled || (_choices[i] == BayChoice.Auto && i < auto));
            if (wanted && free > 0)
            {
                _aboard[i] = bot;
                free--;
            }
            else
            {
                _aboard[i] = null;
                _programs[i] = null;
            }
        }
    }

    /// <summary>
    /// The crew last sent on a trip of the chosen kind, from any pad: <c>Work.Bots</c> of the latest
    /// such mission (the greatest departure tick, then the greatest id), whatever its phase, because
    /// a trip called back while preparing still says what the player meant to send. It is read off the
    /// mission's work, the one place the crew is read from, and not summed from the manifest a second
    /// way. One when no trip of the kind has flown, or when the last took no bot (the work's crew is
    /// never below one).
    /// </summary>
    private int Remembered()
    {
        var last = _snapshot?.Missions
            .Where(m => m.Kind == Kind)
            .OrderByDescending(m => m.DepartedAtTick)
            .ThenByDescending(m => m.Id.Value)
            .FirstOrDefault();
        if (last is null)
        {
            return 1;
        }

        return Math.Max(1, last.Work.Bots);
    }

    /// <summary>
    /// Whether the <paramref name="ordinal"/>th bot aboard leaves the trip no shorter than the trip without it: the
    /// middle sample of the first <paramref name="ordinal"/> bays' bots on their programs against that of the first one
    /// fewer, or a timed site, whose work is the same for any crew.
    /// </summary>
    private bool AddsNoRound(int ordinal)
    {
        var crew = Flown();
        return Typical(crew.Take(ordinal).ToList()).Middle >= Typical(crew.Take(ordinal - 1).ToList()).Middle;
    }

    /// <summary>
    /// The crew in the bays as the kernel will fly it, in bay order: each bot aboard on its bay's program. An empty
    /// craft is one bot of the site's on its launch program, as the estimate counts it; empty at a timed site and for
    /// a bot no program is for.
    /// </summary>
    private IReadOnlyList<CrewMember> Flown()
    {
        if (Site.Field is null || SiteBot is not { } bot)
        {
            return Array.Empty<CrewMember>();
        }

        var crew = new List<CrewMember>();
        for (var i = 0; i < _craftBays; i++)
        {
            if (_aboard[i] is { } aboard && ProgramOf(i) is { } program)
            {
                crew.Add(new CrewMember(aboard, program, i + 1));
            }
        }

        if (crew.Count == 0 && LaunchProgram(bot) is { } launch)
        {
            crew.Add(new CrewMember(bot, launch));
        }

        return crew;
    }

    /// <summary>
    /// <see cref="TripSamples.Fly"/> for <paramref name="crew"/> at the chosen site, flown once for each site, crew and
    /// program text. The key holds the text and not the program's object, because a snapshot hands out new objects on
    /// ticks that change nothing and the player can edit a program's rules under the same id while the screen is up. It
    /// holds the bay too, since a bot's dock is part of how far it flies.
    /// </summary>
    private TripRange Typical(IReadOnlyList<CrewMember> crew)
    {
        var key = string.Join('\n', crew
            .Select(m => $"{m.Bot} {m.Bay}\n{string.Join('\n', RuleText.Lines(m.Program, _catalog).Select(l => l.Text))}")
            .Prepend(Site.Id.ToString()));
        if (!_flown.TryGetValue(key, out var range))
        {
            range = TripSamples.Fly(Site, Dock, crew, _catalog);
            _flown[key] = range;
            if (Site.Field is not null && crew.Count > 0)
            {
                SamplesFlown += TripSamples.Count;
            }
        }

        return range;
    }

    /// <summary>
    /// What bay <paramref name="i"/> (from 0) flies: the program chosen for it while that still exists, else its bot
    /// type's launch program. Null for an empty bay, a site whose bots run no program, and a bot no program is for.
    /// </summary>
    private FacilityProgram? ProgramOf(int i)
    {
        if (_aboard[i] is not { } bot || Site.Field is null)
        {
            return null;
        }

        return _programs[i] is { } chosen && ProgramById(chosen) is { } program ? program : LaunchProgram(bot);
    }

    private FacilityProgram? ProgramById(ProgramId id) =>
        _snapshot is not null ? _snapshot.Program(id) : _catalog.Program(id);

    /// <summary>
    /// The program a bot of this type launches on: <see cref="WorldSnapshot.LaunchPrograms"/>, or the first the catalog
    /// ships before the first refresh.
    /// </summary>
    private FacilityProgram? LaunchProgram(ItemId bot) =>
        _snapshot is not null && _snapshot.LaunchPrograms.TryGetValue(bot, out var id)
            ? _snapshot.Program(id)
            : _catalog.FirstProgramFor(ProgramFor.OfBot(bot));

    /// <summary>A new kind or site forgets every LEAVE EMPTY and every fill, which were choices about the old one.</summary>
    private void Reselect()
    {
        Array.Fill(_choices, BayChoice.Auto);
        Array.Fill(_aboard, null);
        Array.Fill(_programs, null);
        if (_snapshot is not null)
        {
            Settle();
        }
    }

    private IEnumerable<StratumDefinition> SitesOf(MissionKind kind) => _catalog.Strata.Where(s => s.Kind == kind);

    /// <summary>The first site of <paramref name="kind"/> the story does not hold back, else its first.</summary>
    private StratumDefinition FirstOpenSite(MissionKind kind) =>
        SitesOf(kind).FirstOrDefault(s => ClosedBy(s) is null) ?? SitesOf(kind).First();

    /// <summary>
    /// The flag <paramref name="site"/> waits for, or null when it is open: <see cref="StoryLock.ClosedBy"/>
    /// over the latest snapshot, the kernel's own launch test, and null before the first refresh.
    /// </summary>
    private string? ClosedBy(StratumDefinition site) =>
        _snapshot is null ? null : StoryLock.ClosedBy(site, _snapshot.StoryLocks, _snapshot.StoryFlags);

    /// <summary>The bot the chosen site takes, or null when it takes none.</summary>
    private ItemId? SiteBot =>
        Site.Requires.Select(r => (ItemId?)r.Item).FirstOrDefault(item => _catalog.Item(item!.Value)?.Bot == true);

    private int FreeOf(ItemId bot)
    {
        var stock = _snapshot?.Storage(Hangar)?.Items.FirstOrDefault(i => i.Id == bot);
        return stock is null ? 0 : (int)((stock.Amount - stock.Held) / Units.MilliPerUnit);
    }
}
