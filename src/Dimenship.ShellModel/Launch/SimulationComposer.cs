using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Robotics;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// What the player last set a simulation up as: the field, the bot in each bay and the program picked for a copy (trip
/// simulation spec, Decision 12). It is parked, so CHANGE CREW and a switch of console panel lose nothing, and it goes
/// with its world, because a bot or a trip of the same number in the next world is another one. Never saved, and it
/// holds ids only: what a copy is fitted with and what a program says are read off the snapshot when a trip is flown.
/// </summary>
public sealed class SimulationSetup : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    /// <summary>The trip whose field is flown, or null before the first opening.</summary>
    public MissionId? Field { get; set; }

    /// <summary>The bot whose copy sits in each bay, by bay from 1. A bay with no entry is empty.</summary>
    public Dictionary<int, BotId> Bots { get; } = new();

    /// <summary>
    /// The program picked for a bot's copy, only where it is another than the bot keeps. The pick is the copy's alone
    /// (Decision 6), which is why it lives here and in no command.
    /// </summary>
    public Dictionary<BotId, ProgramId> Programs { get; } = new();
}

/// <summary>
/// One GIVE button: the program bay <paramref name="Bay"/>'s copy flies, offered to the real bot (Decision 10). Sending
/// <paramref name="Command"/> is the one change to the world a simulation leads to. <paramref name="Refused"/> is why
/// the kernel would turn it down now, or null, so the button is disabled with its reason and is never pressed to no effect.
/// </summary>
public sealed record ProgramGift(int Bay, string Label, SetBotProgram Command, string? Refused)
{
    /// <summary>
    /// One for each of <paramref name="crew"/> whose bot keeps another program than the copy flew, in the crew's order,
    /// read off <paramref name="snapshot"/>: the vessel as it is now, and not as it was when the crew was set up. So
    /// the setup and the replay of the trip it flew offer the same gifts, and one given, or one whose program has since
    /// been deleted, is offered by neither. Nor is one for a bot since refitted for other work, whose tool the program
    /// is not for: the kernel refuses it, and a refit back is no wait a button can name. A bot in no hangar is refused
    /// by the kernel too (<c>SetBotProgram</c>), and comes home, so its gift says where it is instead.
    /// </summary>
    public static IReadOnlyList<ProgramGift> Of(IReadOnlyList<CopyCrew> crew, WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(snapshot);

        var gifts = new List<ProgramGift>();
        foreach (var copy in crew)
        {
            if (snapshot.Bot(copy.Bot) is { } bot
                && copy.Program.Id != bot.Program
                && snapshot.Program(copy.Program.Id) is { } flown
                && bot.Purpose is { } purpose
                && flown.For == ProgramFor.OfPurpose(purpose))
            {
                gifts.Add(new ProgramGift(
                    copy.Bay, SimulationWords.Give(flown.Label, bot.Name), new SetBotProgram(bot.Id, flown.Id),
                    bot.Hangar is null ? SimulationWords.IsAway(bot.Name, PlaceAway(bot, snapshot)) : null));
            }
        }

        return gifts;
    }

    /// <summary>Where a bot that is in no hangar is, for a gift's reason: the pad it flew from, or the factory.</summary>
    private static string PlaceAway(BotState bot, WorldSnapshot snapshot) =>
        bot.Factory is null && bot.Mission is { } trip ? BotPlace.Pad(trip, snapshot) : BotPlace.Of(bot, snapshot);
}

/// <summary>
/// What a simulation's setup reads out in the trip's place: a trip's length beside the flown trip's, or how many of the twenty fights were won beside the crew
/// as flown (<paramref name="Beside"/> is null while there is nothing to compare).
/// <para>
/// <paramref name="BesideTicks"/> is the flown trip's length for the trip bar, null for a fight, whose twenty have twenty lengths. <paramref name="Timed"/> says
/// whether <paramref name="Total"/> is a length of time, and may be given at another speed too.
/// </para>
/// </summary>
public sealed record SimulationReadout(string Caption, string Total, string? Beside, string Line, long? BesideTicks, bool Timed);

/// <summary>
/// The launch holoscreen's model for a simulation (trip simulation spec, Decisions 5 to 8, 10 and 11): a field a past trip
/// found, a copy of a roster bot in each bay, and the trip those copies fly on it, which over a fight is twenty
/// (<see cref="SimulatedFights"/>).
/// <para>
/// <b>Nothing here changes the world.</b> It sends no command, and <see cref="ChooseProgram"/> answers none: a pick is
/// recorded in the <see cref="SimulationSetup"/>. The only command it forms is a <see cref="ProgramGift"/>'s, which the
/// view sends when the player presses GIVE.
/// </para>
/// <para>
/// Its state is the setup it is handed and nothing else, so a second composer over the same setup shows what the first
/// did. Everything shown is read off the latest snapshot on each read: a bot refitted while the screen is open is copied
/// as it is now fitted, one gone from the roster leaves its bay, and a picked program that was deleted falls back to
/// the program the bot keeps. A <see cref="SimulatedTrip"/> already taken is none of that: it holds what it flew.
/// </para>
/// <para>
/// It holds no launch rule. A bot that cannot work a field may fill a bay and stays aboard, as on a real trip, and the
/// bay says why; no bot is refused, because where a bot is does not matter to a copy of it.
/// </para>
/// </summary>
public sealed class SimulationComposer : ILaunchSetup
{
    private readonly ContentCatalog _catalog;
    private readonly SimulationSetup _setup;
    private WorldSnapshot _snapshot;

    /// <summary>The trip last flown and what decided it, so a crew is flown once however often the screen reads it.</summary>
    private SimulatedTrip? _trip;

    private string? _tripKey;

    /// <summary>
    /// Over the field of the trip <paramref name="field"/>, filled as that trip flew; with null, the parked setup if its
    /// field is still on offer, and else the latest field filled as flown. Throws when no field is on offer, and for a
    /// trip that offers none: the caller asks <see cref="PastFields"/> before it opens a screen.
    /// </summary>
    public SimulationComposer(ContentCatalog catalog, WorldSnapshot snapshot, SimulationSetup setup, MissionId? field = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(setup);
        _catalog = catalog;
        _snapshot = snapshot;
        _setup = setup;

        Fields = PastFields.Of(snapshot, catalog);
        if (Fields.Count == 0)
        {
            throw new InvalidOperationException("No trip has brought a field home, so there is no field to simulate on.");
        }

        if (field is { } asked)
        {
            Field = Fields.FirstOrDefault(f => f.Trip.Id == asked)
                    ?? throw new ArgumentException($"Trip {asked} offers no field.", nameof(field));
            FillAsFlown();
        }
        else if (setup.Field is { } parked && Fields.FirstOrDefault(f => f.Trip.Id == parked) is { } kept)
        {
            Field = kept;
        }
        else
        {
            Field = Fields[0];
            FillAsFlown();
        }

        _setup.Field = Field.Trip.Id;
        Settle();
    }

    /// <summary>The fields on offer, the latest first (<see cref="PastFields.Of(WorldSnapshot, ContentCatalog)"/>).</summary>
    public IReadOnlyList<PastField> Fields { get; private set; }

    /// <summary>The field flown, one of <see cref="Fields"/>.</summary>
    public PastField Field { get; private set; }

    public string Title => SimulationWords.Title(Site.Label);

    /// <summary>The pad that flew the field's trip, whose craft the bays are.</summary>
    public string PadName => Field.PadName;

    public FacilityArchetype? Dock => Field.Dock;

    /// <summary>The field's trip's kind and nothing else: a simulation's kind and site are its field's (Decision 7).</summary>
    public IReadOnlyList<MissionKind> Kinds => new[] { Field.Trip.Kind };

    public MissionKind Kind => Field.Trip.Kind;

    public IReadOnlyList<StratumDefinition> Sites => new[] { Field.Site };

    public StratumDefinition Site => Field.Site;

    /// <summary>Never locked: the story and a missing location hold back a launch, and a field already flown was reached.</summary>
    public LaunchLock? KindLock(MissionKind kind) => null;

    public LaunchLock? SiteLock(StratumId site) => null;

    /// <summary>Null always: no craft leaves, so no time to leave in runs out.</summary>
    public long? ExpiresIn(StratumId site) => null;

    /// <summary>True for the field's kind, which changes nothing; false for any other, which is not on offer.</summary>
    public bool ChooseKind(MissionKind kind) => kind == Kind;

    public bool ChooseSite(StratumId site) => site == Site.Id;

    /// <summary>
    /// Flies the field of the trip <paramref name="trip"/> instead. The crew and its picks stay, clipped to the bays that
    /// field's craft has open, unless the field is for other work: nobody of the crew has a tool for it, so it opens as its
    /// own trip flew it. False, and no change, for a trip that offers no field.
    /// </summary>
    public bool ChooseField(MissionId trip)
    {
        if (Fields.FirstOrDefault(f => f.Trip.Id == trip) is not { } chosen)
        {
            return false;
        }

        var sameWork = chosen.Site.Purpose == Site.Purpose;
        Field = chosen;
        _setup.Field = trip;
        if (!sameWork)
        {
            FillAsFlown();
        }

        Settle();
        return true;
    }

    /// <summary>The bays a copy may fill: the least of the site's limit and the craft's bays, as at a launch (Decision 5).</summary>
    public int OpenBays => Field.OpenBays;

    /// <summary>
    /// One bay per bay of the craft that flew the field. A bay past <see cref="OpenBays"/> is closed with the limit, as a
    /// launch's is. A bay that holds a copy says why that bot would stay aboard, when it would, and the program the copy flies.
    /// </summary>
    public IReadOnlyList<LaunchBay> Bays
    {
        get
        {
            var open = OpenBays;
            var craftBays = FacilityArchetype.BaysOf(Dock);
            var bays = new List<LaunchBay>(craftBays);
            for (var number = 1; number <= craftBays; number++)
            {
                bays.Add(
                    number > open ? new LaunchBay(number, false, null, LaunchComposer.ClosedSiteLimit(open))
                    : Aboard(number) is { } bot ? new LaunchBay(number, true, bot.Id, LackOf(bot), ProgramOf(bot)?.Id)
                    : new LaunchBay(number, true, null, null));
            }

            return bays;
        }
    }

    public int Crew => _setup.Bots.Count;

    /// <summary>
    /// Every bot whose copy could fill a bay, in roster order: those with a tool for the site's work, wherever they are.
    /// A bot for other work is left out and not greyed, since the rail lists what can be copied and where a bot is.
    /// </summary>
    public IReadOnlyList<HangarBot> Stock => Copyable().Select(Row).ToList();

    /// <summary>
    /// The bots bay <paramref name="bay"/>'s picker lists (Decision 5): every bot for the site's work that is in no other
    /// bay, the bay's own among them, with where each is. None is refused. Empty for a bay the craft does not have open.
    /// </summary>
    public IReadOnlyList<HangarBot> BotsFor(int bay) =>
        bay < 1 || bay > OpenBays
            ? Array.Empty<HangarBot>()
            : Copyable().Where(b => BayOf(b.Id) is not { } other || other == bay).Select(Row).ToList();

    /// <summary>
    /// Puts a copy of <paramref name="bot"/> in a bay, or empties the bay when null. False, and no change, for a bay
    /// that is not open and for a bot <see cref="BotsFor"/> does not list for it: one bot fills one bay.
    /// </summary>
    public bool Fill(int bay, BotId? bot)
    {
        if (bay < 1 || bay > OpenBays)
        {
            return false;
        }

        if (bot is not { } chosen)
        {
            _setup.Bots.Remove(bay);
            return true;
        }

        if (BotsFor(bay).All(b => b.Id != chosen))
        {
            return false;
        }

        _setup.Bots[bay] = chosen;
        return true;
    }

    /// <summary>The programs bay <paramref name="bay"/>'s copy may fly: those of its bot's purpose, built in first.</summary>
    public IReadOnlyList<ProgramRow> ProgramsFor(int bay) =>
        Aboard(bay)?.Purpose is { } purpose
            ? ProgramTargets.Programs(_snapshot, ProgramFor.OfPurpose(purpose))
            : Array.Empty<ProgramRow>();

    /// <summary>
    /// Records <paramref name="program"/> as the pick for bay <paramref name="bay"/>'s copy and answers null, always: the
    /// real bot keeps what it kept (Decision 6). Picking the program the bot keeps is no pick. A program not in
    /// <see cref="ProgramsFor"/> changes nothing.
    /// </summary>
    public Command? ChooseProgram(int bay, ProgramId program)
    {
        if (Aboard(bay) is { } bot && ProgramsFor(bay).Any(p => p.Id == program))
        {
            if (bot.Program == program)
            {
                _setup.Programs.Remove(bot.Id);
            }
            else
            {
                _setup.Programs[bot.Id] = program;
            }
        }

        return null;
    }

    /// <summary>
    /// The crew in the bays flown on the field, a fight's as the first of its twenty, or null with nobody aboard. Flown again only when what decides the flight
    /// changes (the field, each bay's bot, its build and its program's text), since the screen reads it on every
    /// snapshot; a kept trip is the same object.
    /// </summary>
    public SimulatedTrip? Trip
    {
        get
        {
            var crew = Copies();
            if (crew.Count == 0)
            {
                _trip = null;
                _tripKey = null;
                return null;
            }

            var key = KeyOf(crew);
            if (key != _tripKey)
            {
                _trip = SimulatedTrip.Fly(Field, crew, _catalog);
                _tripKey = key;
            }

            return _trip;
        }
    }

    /// <summary>
    /// The line over the trip bar: the crew, its work and what it lands beside what the flown trip landed
    /// (<see cref="SimulationWords.Line"/>), a fight's what the twenty cost (<see cref="SimulationWords.FightLine"/>), or null with
    /// nobody aboard, when there is no trip to speak of.
    /// </summary>
    public string? Line => Trip is not { } trip ? null
        : trip.Fights is { } fights ? SimulationWords.FightLine(trip.Crew.Count, fights.Totals, fights.Flown)
        : SimulationWords.Line(trip.Crew.Count, trip.Run.WorkTicks, trip.Run.Landed, Field.Flown.Landed);

    /// <summary>What stands in the trip's place, whole, so the screen asks nothing about whether this is a fight.</summary>
    public SimulationReadout Readout
    {
        get
        {
            var line = Line ?? SimulationWords.NoBotAboard;
            if (Field.IsFight)
            {
                var fights = Trip?.Fights;
                return new SimulationReadout(
                    SimulationWords.FightsWon, SimulationWords.WonOf(fights?.Totals.Won), fights is null ? null : SimulationWords.WonAsFlown(fights.Flown.Won),
                    line, BesideTicks: null, Timed: false);
            }

            return new SimulationReadout(
                SimulationWords.ThisField, Trip is { } trip ? TripClock.Text(trip.Ticks) : "–:––", SimulationWords.AsFlown(Field.FlownTicks),
                line, Trip is null ? null : Field.FlownTicks, Timed: Trip is not null);
        }
    }

    /// <summary>
    /// The rocks line of the site's entry, <c>9 ROCKS, AS FOUND</c>, or a fight's drones and the swarms more it is fought against: the chosen field's count, so the screen writes it
    /// again on every refresh. A count kept from the opening would stand beside another field's name.
    /// </summary>
    public string SiteRocks => Field.IsFight ? SimulationWords.DronesMet(Field.Drones) : SimulationWords.RocksAsFound(Field.Rocks);

    /// <summary>The site's name over its drawing, with the trip whose field it is (<see cref="SimulationWords.FieldOf"/>).</summary>
    public string SiteTitle => SimulationWords.FieldOf(Site.Label, Units.FormatSimTime(Field.Trip.DepartedAtTick));

    /// <summary>
    /// The trip itself, phase by phase (Decision 8): the field is known, so the range is one length three times and
    /// nothing is a sample. No one-bot trip is set beside it, since the comparison a simulation makes is with the trip as
    /// flown. With nobody aboard it is the craft's own flight there and back. Over a fight it is a launch's own estimate, since twenty
    /// fights have twenty lengths and the first one's would read as all of theirs.
    /// </summary>
    public TripEstimate Estimate
    {
        get
        {
            if (Site.Field is { Swarm: not null } rules)
            {
                return TripEstimate.ToTheLimit(Site, rules.WorkLimit);
            }

            var unworked = TripClock.TripLength(Site, SiteWork.None);
            var total = Trip?.Ticks ?? unworked;
            return new TripEstimate(
                SimulationEngine.LaunchPreparationTicks, Site.TransitTicks, total - unworked, Site.TransitTicks, total,
                new TripRange(total, total, total), Sampled: false);
        }
    }

    public string? MissionNote => null;

    /// <summary>Whether RUN SIMULATION has a trip to play.</summary>
    public bool Ready => Trip is not null;

    /// <summary>
    /// One for each bay whose copy flies another program than its bot keeps (Decision 10), in bay order:
    /// <see cref="ProgramGift.Of"/> over the copies aboard, which the replay of the trip asks too.
    /// </summary>
    public IReadOnlyList<ProgramGift> Gifts => ProgramGift.Of(Copies(), _snapshot);

    public LaunchWords Words
    {
        get
        {
            var any = Copyable().Any();
            return new LaunchWords(
                Confirm: SimulationWords.Run,
                Consequence: _ => Field.IsFight ? SimulationWords.NothingIsSentToFight : SimulationWords.NothingIsSent,
                AddABot: SimulationWords.AddAVirtualBot,
                NoneToAdd: any ? SimulationWords.OneBotOneBay : SimulationWords.NoBotForTheField,
                NoBotFree: SimulationWords.NoBotLeft,
                Headline: Field.IsFight ? SimulationWords.HeadlineOfAFight : SimulationWords.Headline,
                Stock: SimulationWords.YourBots,
                NoStock: SimulationWords.NoBotForTheField,
                NothingAboard: SimulationWords.NoBotAboard);
        }
    }

    /// <summary>
    /// Reads the vessel off <paramref name="snapshot"/>: the fields on offer, and every bay whose bot the roster still
    /// has. A bay whose bot is gone empties, and a pick whose program is gone is dropped.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshot = snapshot;
        Fields = PastFields.Of(snapshot, _catalog);

        // A field cannot leave a world, so one that is missing means the world under the screen was replaced, which
        // closes the screen. Until it does, the field in hand is kept: it is whole, and reading it throws nothing.
        Field = Fields.FirstOrDefault(f => f.Trip.Id == Field.Trip.Id) ?? Field;
        Settle();
    }

    /// <summary>Each bay the field's trip flew holds the bot that flew it (Decision 11), and no pick is carried over.</summary>
    private void FillAsFlown()
    {
        _setup.Bots.Clear();
        _setup.Programs.Clear();
        foreach (var (bay, bot) in Field.Trip.Bays.Zip(Field.Trip.Bots))
        {
            _setup.Bots[bay] = bot;
        }
    }

    /// <summary>
    /// Holds the setup to the snapshot: a bay keeps its bot only while it is open, the roster has the bot, the bot's tool
    /// is for the site's work and no lower bay holds it; a pick is kept only while its bot and its program are there
    /// and it is another program than the bot keeps.
    /// </summary>
    private void Settle()
    {
        var seated = new HashSet<BotId>();
        foreach (var (bay, id) in _setup.Bots.OrderBy(b => b.Key).ToList())
        {
            var bot = _snapshot.Bot(id);
            if (bay < 1 || bay > OpenBays || bot is null || !IsForTheSite(bot) || !seated.Add(id))
            {
                _setup.Bots.Remove(bay);
            }
        }

        foreach (var (id, program) in _setup.Programs.ToList())
        {
            if (_snapshot.Bot(id) is not { Purpose: { } purpose } bot || bot.Program == program
                || _snapshot.Program(program) is not { } picked || picked.For != ProgramFor.OfPurpose(purpose))
            {
                _setup.Programs.Remove(id);
            }
        }
    }

    /// <summary>The bot whose copy sits in bay <paramref name="bay"/> (from 1), as the snapshot has it now.</summary>
    private BotState? Aboard(int bay) => _setup.Bots.TryGetValue(bay, out var id) ? _snapshot.Bot(id) : null;

    private int? BayOf(BotId bot) => _setup.Bots.Where(b => b.Value == bot).Select(b => (int?)b.Key).FirstOrDefault();

    private bool IsForTheSite(BotState bot) => Site.Purpose is { } purpose && bot.Purpose == purpose;

    private IEnumerable<BotState> Copyable() => _snapshot.Bots.Where(IsForTheSite);

    /// <summary>What the copy of <paramref name="bot"/> flies: the pick, or the program the bot keeps.</summary>
    private FacilityProgram? ProgramOf(BotState bot) =>
        _setup.Programs.TryGetValue(bot.Id, out var pick) && _snapshot.Program(pick) is { } picked ? picked
        : bot.Program is { } kept ? _snapshot.Program(kept)
        : null;

    /// <summary>
    /// What a copy of <paramref name="bot"/> is fitted with: what the bot carries now, and at a fight all of it whole. A fighter home from the fight it is to
    /// try again is often broken, and its program would then be judged by a gun that cannot fire. A miner is never broken by its own work, so its copy is the bot as it is.
    /// </summary>
    private BotBuild BuildOf(BotState bot) => Field.IsFight ? bot.Build.Repaired() : bot.Build;

    /// <summary>Why a copy of <paramref name="bot"/> would stay aboard at the field, in a launch's words, or null.</summary>
    private string? LackOf(BotState bot) => BotFigures.LackAt(Site, BotReading.Of(_catalog, BuildOf(bot)));

    private HangarBot Row(BotState bot) => new(
        bot.Id, bot.Name, bot.Kind, bot.Program, BayOf(bot.Id) is not null, LackOf(bot), Refused: false, Where: BotPlace.Of(bot, _snapshot))
    {
        Picture = BotArt.Picture(_catalog, BuildOf(bot)),
    };

    /// <summary>The copies in the bays, in bay order, each fitted as <see cref="BuildOf"/> says and on the program it flies now.</summary>
    private IReadOnlyList<CopyCrew> Copies()
    {
        var crew = new List<CopyCrew>();
        foreach (var (bay, id) in _setup.Bots.OrderBy(b => b.Key))
        {
            if (_snapshot.Bot(id) is { } bot && ProgramOf(bot) is { } program)
            {
                crew.Add(new CopyCrew(bay, bot.Id, BuildOf(bot), program));
            }
        }

        return crew;
    }

    /// <summary>
    /// What decides a flight, as text: the field, and each copy by its bot, its program's id and
    /// <see cref="TripSamples.KeyOf"/>. The id is in it beside what the program says, because a trip names the programs it flew, and two
    /// that read alike are still two to give.
    /// </summary>
    private string KeyOf(IReadOnlyList<CopyCrew> crew) => string.Join('\n', crew
        .Zip(SimulatedTrip.Members(crew), (c, member) => $"{c.Bot} {c.Program.Id} {TripSamples.KeyOf(member, _catalog)}")
        .Prepend($"{Field.Trip.Id} {Field.Seed} {Site.Id} {Field.Trip.Dock}"));
}
