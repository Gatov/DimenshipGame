using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Robotics;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// One bay of the launch holoscreen, numbered from 1. <paramref name="Open"/> false is a bay the
/// trip cannot use, and <paramref name="Note"/> says why; an open bay's note says why it is empty
/// when it is, and, when it holds <paramref name="Bot"/>, why that bot will stay aboard or that it saves no time, or null.
/// <paramref name="Program"/> is the program the bot aboard
/// keeps, which is what it will fly (bots are individuals spec, Decision 3); null for an empty bay, for a bot that keeps
/// none and at a site where bots run none.
/// </summary>
public sealed record LaunchBay(int Number, bool Open, BotId? Bot, string? Note, ProgramId? Program = null);

/// <summary>
/// One bot in the pad's hangar, by <paramref name="Name"/>, with the program it keeps. <paramref name="Aboard"/> says it sits
/// in one of this launch's bays. A bot that is away is not in the hangar and has no row.
/// <para>
/// <paramref name="Lack"/> is why it cannot do the chosen site's work (<see cref="BotLackText"/>), or null. It is null too
/// for a bot whose tool is for other work, since that and not its thruster is why it stays behind. For one whose refit is
/// ordered it is <see cref="LaunchComposer.WaitingForRefit"/>, whatever the site, since no launch takes it.
/// <paramref name="Refused"/> says a launch there would turn it away, for its refit, for its tool (<see cref="LaunchComposer.NotFor"/>
/// speaks for one of other work) or its lack, so a view greys it: one that compared frames would grey a bot that can go. A bot
/// with a lack and not refused goes to its field and stays aboard (bot equipment spec, Decision 6).
/// </para>
/// <para>
/// <paramref name="Where"/> is where the bot is, for a setup that lists bots wherever they are (<see cref="ILaunchSetup"/>).
/// A launch leaves it null: every bot it lists is in its hangar, and a row that said so would say nothing.
/// </para>
/// </summary>
public sealed record HangarBot(
    BotId Id, string Name, ItemId Kind, ProgramId? Program, bool Aboard, string? Lack, bool Refused, string? Where = null)
{
    /// <summary>What is in its tool socket, which its picture shows, or null.</summary>
    public FittingId? Tool { get; init; }
}

/// <summary>
/// The trip a launch would fly, phase by phase, in ticks. At a timed site they are the numbers the kernel will step. At a
/// rock field nobody can say how long the work is before the craft has seen the field, so <see cref="Typical"/> is the
/// range the bays' crew makes over the sample fields (<see cref="TripSamples"/>), and <see cref="Work"/>,
/// <see cref="Total"/>, <see cref="OneBotTotal"/> and <see cref="Saving"/> are the middles of their ranges.
/// <see cref="OneBotTotal"/> is the same trip flown by the first bay's bot alone, or by the first that can work where that one
/// would stay aboard, since a trip nobody works is the shortest there is. It is the ghost a bigger crew is measured against, so <see cref="Saving"/> is what the crew in the bays buys and is 0 for one bot.
/// <see cref="Sampled"/> is true at a rock field, where a view has to word every number of the work as usual and not as
/// promised; the range cannot say so itself, because a crew with nothing to cut makes one length of every field.
/// <see cref="ByLimit"/> is true at a fight, whose work is the site's limit, no reading of any crew and not the longest it may take (<see cref="TripWords"/>).
/// </summary>
public readonly record struct TripEstimate(
    long Prep, long Out, long Work, long Back, long OneBotTotal, TripRange Typical, bool Sampled, bool ByLimit = false)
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
/// bots are derived, so a composer rebuilt from the snapshot shows what one kept across a view
/// change would, and parking it would only be a second copy of the hangar that could go stale. How many
/// is Decision 9's: the crew last sent on a trip of this kind, clipped to the free bots and both limits.
/// Who is the bots are individuals spec's, Decision 5: the bot that last flew the bay to a site of this kind, when it is
/// home, and otherwise the first free one in roster order. Both are read off the snapshot's missions and
/// stored nowhere: a crew kept here would be lost on every opening, and one kept in the world would
/// be stored a second way. It holds no float and no clock.
/// </para>
/// <para>
/// A program is the bot's and not the bay's: choosing another in a bay is <see cref="ChooseProgram"/>, a command the view
/// sends at once, and the composer reads it back off the snapshot. A program chosen here and sent with the launch would be
/// a second place that says what a bot flies.
/// </para>
/// <para>
/// It adds no launch rule of its own beyond the limits the content states: a bay past the least of
/// the site's <c>botLimit</c> and the pad's <c>craftBays</c> is closed, because a bay the content
/// forbids is not a choice to offer; a bot is greyed by <see cref="SiteWork.Takes"/>, and a site with no good location is held by
/// <see cref="SiteLocation.Refusal"/>, the kernel's own questions. <see cref="Command"/> is otherwise formed whenever a bay holds the site's
/// bot, and a refusal is the kernel's, worded by the kernel (the spec's anti-goal): a composer that
/// re-derived the launch's checks would one day disagree with them, and the screen would then hide a
/// launch the kernel takes or offer one it refuses.
/// </para>
/// <para>
/// A site the story still holds back (step C) is shown and refused, never hidden, unless what its bots are for waits with it: a type of
/// mission nobody was told of is not listed (drone swarm spec, Decision 20). A site that has to be found and has no good location is shown and
/// refused in the same way (computer scans spec, Decision 10). <see cref="KindLock"/>
/// and <see cref="SiteLock"/> say why, and <see cref="ChooseKind"/> and <see cref="ChooseSite"/> will not
/// take it. Locked or not is <see cref="StoryLock.ClosedBy"/> over the latest snapshot's
/// <see cref="WorldSnapshot.StoryLocks"/> and <see cref="WorldSnapshot.StoryFlags"/>, and then <see cref="SiteLocation.Refusal"/> over its
/// <see cref="WorldSnapshot.Location"/>, the very tests the
/// kernel's launch makes, in its order, so the screen cannot offer a site the kernel refuses as closed. The screen
/// opens on the first kind in declaration order that is not locked, and its first open site.
/// </para>
/// <para>
/// <b>A refresh can close the site chosen.</b> The story's flags are only ever added, but a location goes out of date, or is taken by a craft
/// from the other pad, while the screen is open. The site then stays chosen and the bays keep their bots, <see cref="Command"/> is null and
/// <see cref="SiteLock"/> says why, until a refresh finds a good location again. A composer that went to another site instead would throw the
/// player's crew away and leave another trip under the button they were about to press.
/// </para>
/// <para>
/// Each bay keeps two kinds of empty apart (ruling P10, per bay). A bay the player emptied with
/// LEAVE EMPTY stays empty across refreshes until the player fills it, because refilling it would
/// undo a choice behind the player's back. A bay that is empty because no bot of the site's type was
/// free (none yet, or its bot left: another launch took it, or a refresh found it gone) fills again
/// on a later refresh once one is free, because nobody chose that emptiness, and a screen open while
/// ASSEMBLE finishes should not need the player to put the new bot in by hand. A bay whose bot is still free keeps it
/// whatever else comes home, so a crew never changes seats while the player looks at it.
/// </para>
/// </summary>
public sealed class LaunchComposer : ILaunchSetup
{
    /// <summary>An open bay's note when no bot the site takes is free for it.</summary>
    public const string AssembleOne = "ASSEMBLE ONE IN ROBOTICS";

    /// <summary>The first bay's note at a site that takes no bot, where the launch still goes.</summary>
    public const string NoBotNeeded = "NO BOT NEEDED";

    /// <summary>
    /// Why a bot whose refit is ordered stays behind. It is still in the hangar, so the rail lists it, and with no reason on it
    /// it would read as free while no bay takes it.
    /// </summary>
    public const string WaitingForRefit = "WAITING FOR REFIT";

    /// <summary>
    /// A filled bay's note when the trip with its bot is no shorter, on the middle sample, than the trip without it, as
    /// a bot whose program finds it nothing to do, so the screen says so rather than let the player spend a bot on a
    /// trip it does not shorten.
    /// </summary>
    public const string SavesNoTime = "SAVES NO TIME";

    private readonly ContentCatalog _catalog;
    private readonly int _craftBays;

    private readonly BotId?[] _aboard;
    private readonly BayChoice[] _choices;

    /// <summary>
    /// The crews already flown over the samples, by what decides a flight (<see cref="Typical"/>). The screen reads the
    /// estimate and the bays on every snapshot, and twenty runs for each of them would be flown again on every tick.
    /// </summary>
    private readonly Dictionary<string, TripRange> _flown = new();
    private WorldSnapshot _snapshot;

    /// <param name="catalog">The rulebook, for the sites, the bots and the pad's craft.</param>
    /// <param name="snapshot">The vessel as the screen opens over it, its bays already filled from the hangar.</param>
    /// <param name="pad">The Launch Pad to launch from.</param>
    public LaunchComposer(ContentCatalog catalog, WorldSnapshot snapshot, ExecutorId pad)
    {
        _catalog = catalog;
        _snapshot = snapshot;

        if (!MissionMonitorModel.PadsOf(snapshot).Contains(pad))
        {
            throw new ArgumentException($"{pad} is not a Launch Pad of this vessel.", nameof(pad));
        }

        var facility = snapshot.Executor(pad)!;
        Pad = pad;
        Hangar = facility.Hangar
                 ?? throw new ArgumentException($"{pad} names no hangar.", nameof(pad));
        PadName = MissionMonitorModel.PadName(snapshot, pad);
        Dock = catalog.Facility(facility.Archetype);

        // A dock that never authored bays has one, as the kernel reads it (Ruling TB1-2).
        _craftBays = Math.Max(1, Dock?.CraftBays ?? 1);
        _aboard = new BotId?[_craftBays];
        _choices = new BayChoice[_craftBays];

        Kinds = Enum.GetValues<MissionKind>().Where(k => SitesOf(k).Any()).ToList();
        if (Kinds.Count == 0)
        {
            throw new ArgumentException("The catalog has no site to launch to.", nameof(catalog));
        }

        // With nothing open anywhere it opens on the first kind and site, whose lock, or the kernel's refusal, says why.
        Kind = Kinds.FirstOrDefault(k => KindLock(k) is null, Kinds[0]);
        Site = FirstOpenSite(Kind);
        Settle();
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

    /// <summary>
    /// What the screen says of a launch. The sentences name the pad and the site chosen now, so they are made on each
    /// read and held nowhere.
    /// </summary>
    public LaunchWords Words
    {
        get
        {
            // "Pad 1" from "PAD 1", for a sentence.
            var pad = $"Pad {PadName["PAD ".Length..]}";
            return new LaunchWords(
                Confirm: "CONFIRM LAUNCH",
                Consequence: crew => crew > 1
                    ? $"On confirm the bots leave the hangar and the craft lifts off from {pad}."
                    : $"On confirm the bot leaves the hangar and the craft lifts off from {pad}.",
                AddABot: "ADD A BOT",
                NoneToAdd: AssembleOne,
                NoBotFree: "NO BOT FREE",
                Headline: $"Send the craft to the {Site.Label}",
                Stock: "IN HANGAR",
                NoStock: "NO BOT IN THE HANGAR",
                NothingAboard: "NO BOT ABOARD · FILL BAY 1 TO LAUNCH");
        }
    }

    /// <summary>What the pad is, for what its craft carries and how many bays it has; null for one the catalog lost.</summary>
    public FacilityArchetype? Dock { get; }

    /// <summary>
    /// The mission kinds some site in the catalog has, in enum order, a locked one included: the
    /// screen draws it with its <see cref="KindLock"/> rather than leaving a gap the player cannot read. A kind whose every site
    /// is for a purpose the story keeps back is left out. Read once, since the composer is built afresh on each opening.
    /// </summary>
    public IReadOnlyList<MissionKind> Kinds { get; }

    public MissionKind Kind { get; private set; }

    /// <summary>The chosen kind's sites, in catalog order, a locked one included (<see cref="SiteLock"/>).</summary>
    public IReadOnlyList<StratumDefinition> Sites => SitesOf(Kind).ToList();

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
            var spare = Takeable().Count - Crew;
            var bays = new List<LaunchBay>(_craftBays);
            var ordinal = 0;
            for (var i = 0; i < _craftBays; i++)
            {
                var number = i + 1;
                if (!TakesBots)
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
                else if (LackOf(Aboard(i)!) is { } lack)
                {
                    bays.Add(new LaunchBay(number, true, aboard, lack, ProgramOf(i)?.Id));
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

    /// <summary>Whether bots fly to the chosen site. Which do is its purpose's to say, and not their frame's.</summary>
    private bool TakesBots => Site.Purpose is not null;

    /// <summary>Every bot in the pad's hangar, of any kind, in roster order.</summary>
    public IReadOnlyList<HangarBot> Stock => _snapshot.Bots.Where(b => b.Hangar == Hangar).Select(Row).ToList();

    /// <summary>
    /// The bots bay <paramref name="bay"/>'s picker lists (bays from 1), in roster order: for the site's purpose, free in the
    /// hangar, and in no other bay. The bay's own bot stands in its list. One the site would refuse is listed too, marked
    /// <see cref="HangarBot.Refused"/>, so the player reads why it cannot go instead of missing it; <see cref="Fill"/> will not
    /// take it. Empty for a bay the trip cannot use.
    /// </summary>
    public IReadOnlyList<HangarBot> BotsFor(int bay) =>
        bay < 1 || bay > OpenBays
            ? Array.Empty<HangarBot>()
            : Free().Where(b => _aboard[bay - 1] == b.Id || !_aboard.Contains(b.Id)).Select(Row).ToList();

    private HangarBot Row(BotState bot) => new(
        bot.Id, bot.Name, bot.Kind, bot.Program, _aboard.Contains(bot.Id),
        bot.RefitOrder is null ? LackOf(bot) : WaitingForRefit, Refused: bot.RefitOrder is not null || !SiteTakes(bot)) { Tool = BotArt.ToolOf(_catalog, bot.Build) };

    /// <summary>Why a bot cannot do the chosen site's work, in words, or null: nothing is wrong, or its tool is for other work.</summary>
    private string? LackOf(BotState bot)
    {
        if (!TakesBots || (bot.Purpose is { } purpose && purpose != Site.Purpose))
        {
            return null;
        }

        var reading = BotReading.Of(_catalog, bot.Build);
        var lack = SiteWork.LackAt(Site, reading);
        return lack == BotLack.None ? null : BotLackText.Of(lack, reading);
    }

    private bool SiteTakes(BotState bot) => SiteWork.Takes(Site, BotReading.Of(_catalog, bot.Build));

    /// <summary>
    /// The trip the crew in the bays would fly, over the sample fields at a rock field, beside the one-bot trip. An
    /// empty craft is estimated as one bot, which is what a site taking no bot flies and what filling one bay would.
    /// At a fight nothing is flown: its work is the tick the craft calls its bots back, the same for any crew.
    /// </summary>
    public TripEstimate Estimate
    {
        get
        {
            if (Limit is { } limit)
            {
                var length = TripClock.TripLength(Site, SiteWork.None) + limit;
                return new TripEstimate(
                    SimulationEngine.LaunchPreparationTicks, Site.TransitTicks, limit, Site.TransitTicks, length, new TripRange(length, length, length),
                    Sampled: false, ByLimit: true);
            }

            var crew = Flown();
            var typical = Typical(crew);
            return new TripEstimate(
                SimulationEngine.LaunchPreparationTicks, Site.TransitTicks, typical.Middle - TripClock.TripLength(Site, SiteWork.None),
                Site.TransitTicks, Typical((Workers(crew) is { Count: > 0 } workers ? workers : crew).Take(1).ToList()).Middle, typical,
                Sampled: Site.Field is not null);
        }
    }

    /// <summary>How long after its arrival the craft calls its bots back where there is a fight, or null at any other site.</summary>
    private long? Limit => Site.Field is { Swarm: not null } rules ? rules.WorkLimit : null;

    /// <summary>
    /// That the bot aboard carries its mission, at an investigation, where the player might look for a program to
    /// choose, and what it will pass for where the site asks for a disguise: a bay takes no bot without whole camouflage there, so whoever is
    /// aboard wears it. Null with nobody aboard and at every other kind. It is words only, and <see cref="Command"/> does not
    /// read it.
    /// </summary>
    public string? MissionNote => Kind == MissionKind.Investigation && Crew > 0
        ? EvidenceMission.For(Site.Disguise is { } pattern ? _catalog.Pattern(pattern) : null)
        : null;

    /// <summary>
    /// The launch a LAUNCH press issues: the bots in the bays, or nobody at a site that takes no bot.
    /// Null while a site that needs a bot has none aboard and while the site has no good location (<see cref="SiteLock"/> says which way), and
    /// the screen's LAUNCH stands disabled. A site the story closes keeps its command: it is only ever chosen where nothing is open, and there
    /// the kernel's refusal is what speaks.
    /// </summary>
    public LaunchExpedition? Command
    {
        get
        {
            if (LacksLocation(Site) is not null)
            {
                return null;
            }

            if (!TakesBots)
            {
                return new LaunchExpedition(Pad, Site.Id, Array.Empty<BotId>());
            }

            if (Crew == 0)
            {
                return null;
            }

            // The bays are the ones that hold a bot, so a craft whose bay 1 the player left empty sends its bot from bay 2,
            // and the trip is drawn leaving from there.
            var filled = Enumerable.Range(0, _craftBays).Where(i => _aboard[i] is not null).ToList();
            return new LaunchExpedition(
                Pad, Site.Id, filled.Select(i => _aboard[i]!.Value).ToList(), filled.Select(i => i + 1).ToList());
        }
    }

    /// <summary>
    /// The programs bay <paramref name="bay"/> (from 1) may fly: those for what its bot is for, built-ins first, as the Programs screen
    /// lists them. Empty for an empty bay, a bot no program is for, and a site whose bots run none.
    /// </summary>
    public IReadOnlyList<ProgramRow> ProgramsFor(int bay)
    {
        if (bay < 1 || bay > _craftBays || Aboard(bay - 1)?.Purpose is not { } purpose || Site.Field is null)
        {
            return Array.Empty<ProgramRow>();
        }

        return ProgramTargets.Programs(_snapshot, ProgramFor.OfPurpose(purpose));
    }

    /// <summary>
    /// The command that gives bay <paramref name="bay"/>'s bot another program to keep, which the view sends at once
    /// (bots are individuals spec, Decision 5). Null for a program not in <see cref="ProgramsFor"/>.
    /// </summary>
    public SetBotProgram? ProgramChange(int bay, ProgramId program) =>
        ProgramsFor(bay).Any(p => p.Id == program) ? new SetBotProgram(_aboard[bay - 1]!.Value, program) : null;

    /// <summary>
    /// A program picked in a bay, as the screen asks any setup: for a launch it is <see cref="ProgramChange"/>, and the
    /// pick takes hold when the screen has sent the command and the next snapshot says the bot keeps it.
    /// </summary>
    public Command? ChooseProgram(int bay, ProgramId program) => ProgramChange(bay, program);

    /// <summary>Whether a CONFIRM LAUNCH press would send anything: there is a <see cref="Command"/>.</summary>
    public bool Ready => Command is not null;

    /// <summary>"NOT FOR MINING": a hangar row's note for a bot the chosen site does not take.</summary>
    public static string NotFor(MissionKind kind) => $"NOT FOR {kind.ToString().ToUpperInvariant()}";

    /// <summary>
    /// Why <paramref name="kind"/> cannot be chosen, or null while some site of it is open: the
    /// lock of its first site, in catalog order.
    /// </summary>
    public LaunchLock? KindLock(MissionKind kind)
    {
        var sites = SitesOf(kind).ToList();
        return sites.Count == 0 || sites.Any(s => LockOf(s) is null) ? null : LockOf(sites[0]);
    }

    /// <summary>Why <paramref name="site"/> cannot be chosen, or null while it is open (or unknown).</summary>
    public LaunchLock? SiteLock(StratumId site) => _catalog.Stratum(site) is { } stratum ? LockOf(stratum) : null;

    /// <summary>The ticks the location held is good for yet when it is <paramref name="site"/>'s and good, or null.</summary>
    public long? ExpiresIn(StratumId site) =>
        _snapshot.Location is { Standing: LocationStanding.Good } location && location.Site == site
            ? location.ExpiresAtTick - _snapshot.Tick
            : null;

    /// <summary>
    /// Chooses <paramref name="kind"/> and its first open site. A locked kind (<see cref="KindLock"/>) is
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
    /// Chooses <paramref name="site"/> among the chosen kind's. A locked site (<see cref="SiteLock"/>) is
    /// refused: false, and nothing changes. A site not of the chosen kind is a caller's error and throws.
    /// </summary>
    public bool ChooseSite(StratumId site)
    {
        var chosen = Sites.FirstOrDefault(s => s.Id == site)
                     ?? throw new ArgumentException($"{site} is not a {Kind} site.", nameof(site));
        if (LockOf(chosen) is not null)
        {
            return false;
        }

        Site = chosen;
        Reselect();
        return true;
    }

    /// <summary>
    /// Puts <paramref name="bot"/> in bay <paramref name="bay"/> (from 1), or empties it when null
    /// (LEAVE EMPTY). A closed bay, a bot not in <see cref="BotsFor"/> and one the site would refuse are refused: false, and nothing
    /// changes, so the screen can never show bays the launch would not fly.
    /// </summary>
    public bool Fill(int bay, BotId? bot)
    {
        if (!TakesBots || bay < 1 || bay > OpenBays)
        {
            return false;
        }

        var i = bay - 1;
        if (bot is null)
        {
            _aboard[i] = null;
            _choices[i] = BayChoice.Emptied;
            return true;
        }

        if (BotsFor(bay).All(b => b.Id != bot || b.Refused))
        {
            return false;
        }

        _aboard[i] = bot;
        _choices[i] = BayChoice.Filled;
        return true;
    }

    /// <summary>
    /// Reads the hangar off <paramref name="snapshot"/> and fills the bays again (Decision 9): a bay keeps its bot while it is
    /// free, whoever put it there. One without takes a bot while one is left, if the player filled it or it is a bay of the
    /// remembered crew the player has not emptied, and fills again later if none is; a bay the player emptied is left as it is.
    /// <para>
    /// The remembered crew only fills a bay and never empties one: the latest trip may be another pad's, sent while this screen stands
    /// open, and one bot sent from there would else take the second out of the crew set up here.
    /// </para>
    /// </summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        Settle();
    }

    private void Settle()
    {
        var free = Takeable().Select(b => b.Id).ToList();
        var auto = Math.Min(Remembered(), OpenBays);
        bool Keeps(int i) => _aboard[i] is { } bot && free.Contains(bot);
        var wanted = Enumerable.Range(0, OpenBays)
            .Where(i => _choices[i] == BayChoice.Filled || (_choices[i] == BayChoice.Auto && (i < auto || Keeps(i))))
            .ToList();
        var before = _aboard.ToArray();
        Array.Fill(_aboard, null);

        // Who is there stays, then who flew the bay last, and only then the first free: bay 1 with neither would otherwise
        // take the bot bay 2 remembers.
        void Seat(Func<int, BotId?> who)
        {
            foreach (var i in wanted.Where(i => _aboard[i] is null))
            {
                if (who(i) is { } bot && free.Remove(bot))
                {
                    _aboard[i] = bot;
                }
            }
        }

        Seat(i => before[i]);
        Seat(i => LastIn(i + 1));
        Seat(_ => free.Count > 0 ? free[0] : null);
    }

    /// <summary>Those of <see cref="Free"/> a launch to the site would take, which are the ones a bay may be filled with.</summary>
    private IReadOnlyList<BotState> Takeable() => Free().Where(SiteTakes).ToList();

    /// <summary>The bots for the site's purpose that are free in the hangar now, in roster order, the ones that cannot work too.</summary>
    private IReadOnlyList<BotState> Free() =>
        Site.Purpose is { } purpose ? HangarBots.Free(_snapshot, Hangar, purpose) : Array.Empty<BotState>();

    /// <summary>
    /// The bot that last flew <paramref name="bay"/> of this pad's craft to a site of the chosen kind, wherever it is now;
    /// null when none has. This pad's alone, unlike the crew's size, because another pad's bay 1 is another bay.
    /// </summary>
    private BotId? LastIn(int bay)
    {
        var last = TripsOfTheKind().FirstOrDefault(m => m.Dock == Pad && m.Bays.Take(m.Bots.Count).Contains(bay));
        return last?.Bots[last.Bays.ToList().IndexOf(bay)];
    }

    /// <summary>The trips to a site of the chosen kind, the latest first: the greatest departure tick, then the greatest id.</summary>
    private IEnumerable<MissionState> TripsOfTheKind() =>
        _snapshot.Missions.Where(m => m.Kind == Kind).OrderByDescending(m => m.DepartedAtTick).ThenByDescending(m => m.Id.Value);

    /// <summary>
    /// The crew last sent on a trip of the chosen kind, from any pad: one bot a bay of the latest
    /// such mission, whatever its phase, because
    /// a trip called back while preparing still says what the player meant to send. It is read off the
    /// bays (<see cref="MissionState.Bays"/>), which the launch chose, and not off the mission's work, which such a trip
    /// never shows (seeded rock field spec, Decision 9). One when no trip of the kind has flown, or when the last took no
    /// bot (a craft that needs none flies from bay 1).
    /// </summary>
    private int Remembered() => TripsOfTheKind().FirstOrDefault()?.Bays.Count ?? 1;

    /// <summary>
    /// Whether the <paramref name="ordinal"/>th bot aboard that can work leaves the trip no shorter than the trip without it:
    /// the middle sample of the first <paramref name="ordinal"/> of them on their programs against that of the first one
    /// fewer, or a timed site, whose work is the same for any crew. A bot that stays aboard is not counted, or the one that
    /// does all the work beside it would be said to save no time. Never at a fight, where a second bot is there for more than haste and
    /// saying which crew is quicker would say how the fight goes.
    /// </summary>
    private bool AddsNoRound(int ordinal)
    {
        if (Limit is not null)
        {
            return false;
        }

        var crew = Workers(Flown());
        return Typical(crew.Take(ordinal).ToList()).Middle >= Typical(crew.Take(ordinal - 1).ToList()).Middle;
    }

    /// <summary>Those of a field's <paramref name="crew"/> that can work there, in bay order.</summary>
    private IReadOnlyList<CrewMember> Workers(IReadOnlyList<CrewMember> crew) =>
        crew.Where(m => SiteWork.LackAt(Site, BotReading.Of(_catalog, m.Build)) == BotLack.None).ToList();

    /// <summary>
    /// The crew in the bays as the kernel will fly it, in bay order: each bot aboard, fitted as it is, on the program it
    /// keeps. An empty craft is one bot with the first basic set for the site's purpose, on the program a new one starts
    /// on, as the estimate counts it; empty at a timed site and for a purpose no program is for.
    /// </summary>
    private IReadOnlyList<CrewMember> Flown()
    {
        if (Site.Field is null || Site.Purpose is not { } purpose)
        {
            return Array.Empty<CrewMember>();
        }

        var crew = new List<CrewMember>();
        for (var i = 0; i < _craftBays; i++)
        {
            if (Aboard(i) is { } aboard && ProgramOf(i) is { } program)
            {
                crew.Add(new CrewMember(aboard.Build, program, i + 1));
            }
        }

        if (crew.Count == 0 && _snapshot.NewBotPrograms.TryGetValue(purpose, out var id) && _snapshot.Program(id) is { } first
            && _catalog.Purpose(purpose)?.BasicSets.FirstOrDefault() is { } build)
        {
            crew.Add(new CrewMember(build, first));
        }

        return crew;
    }

    /// <summary>
    /// <see cref="TripSamples.Fly"/> for <paramref name="crew"/> at the chosen site, flown once for each site and crew (<see cref="TripSamples.KeyOf"/>).
    /// </summary>
    private TripRange Typical(IReadOnlyList<CrewMember> crew)
    {
        var key = string.Join('\n', crew
            .Select(m => TripSamples.KeyOf(m, _catalog))
            .Prepend(Site.Id.ToString()));
        if (!_flown.TryGetValue(key, out var range))
        {
            range = TripSamples.Fly(Site, Dock, crew, _catalog);
            _flown[key] = range;
        }

        return range;
    }

    /// <summary>
    /// What bay <paramref name="i"/> (from 0) flies: the program its bot keeps. Null for an empty bay, a site whose bots
    /// run no program, and a bot that keeps none.
    /// </summary>
    private FacilityProgram? ProgramOf(int i) =>
        Site.Field is not null && Aboard(i)?.Program is { } kept ? _snapshot.Program(kept) : null;

    /// <summary>The bot in bay <paramref name="i"/> (from 0) as the snapshot has it, or null for an empty bay.</summary>
    private BotState? Aboard(int i) => _aboard[i] is { } id ? _snapshot.Bots.FirstOrDefault(b => b.Id == id) : null;

    /// <summary>A new kind or site forgets every LEAVE EMPTY and every fill, which were choices about the old one.</summary>
    private void Reselect()
    {
        Array.Fill(_choices, BayChoice.Auto);
        Array.Fill(_aboard, null);
        Settle();
    }

    /// <summary>A kind's sites, less those for a purpose the story keeps back, whose bots nobody could build or had heard of.</summary>
    private IEnumerable<StratumDefinition> SitesOf(MissionKind kind) => _catalog.Strata.Where(s => s.Kind == kind
        && (s.Purpose is not { } purpose || _catalog.Purpose(purpose) is not { } work || StoryLock.ClosedBy(work, _snapshot.StoryLocks, _snapshot.StoryFlags) is null));

    /// <summary>The first site of <paramref name="kind"/> that is not locked, else its first.</summary>
    private StratumDefinition FirstOpenSite(MissionKind kind) =>
        SitesOf(kind).FirstOrDefault(s => LockOf(s) is null) ?? SitesOf(kind).First();

    /// <summary>
    /// What holds <paramref name="site"/> back, or null: the story first and then a missing location, as the kernel tells them, or a player
    /// would be sent to scan for a site the story still keeps closed.
    /// </summary>
    private LaunchLock? LockOf(StratumDefinition site) =>
        ClosedBy(site) is { } flag ? new LaunchLock(LawyerRequest.Awaiting, LawyerRequest.Reason(flag))
        : LacksLocation(site) is { } reason ? new LaunchLock(ScanWords.NoCoordinates, reason)
        : null;

    /// <summary>The kernel's own words for why no craft can find <paramref name="site"/>, or null when one can, and for a site the story closes.</summary>
    private string? LacksLocation(StratumDefinition site) =>
        ClosedBy(site) is null ? SiteLocation.Refusal(site, _snapshot.Location) : null;

    /// <summary>
    /// The flag <paramref name="site"/> waits for, or null when it is open: <see cref="StoryLock.ClosedBy"/>
    /// over the latest snapshot, the kernel's own launch test.
    /// </summary>
    private string? ClosedBy(StratumDefinition site) =>
        StoryLock.ClosedBy(site, _snapshot.StoryLocks, _snapshot.StoryFlags);
}
