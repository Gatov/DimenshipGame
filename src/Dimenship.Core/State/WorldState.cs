using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// Everything about one world that changes during play, addressable and serialisable.
/// <para>
/// Mutable classes rather than records rebuilt with <c>with</c>: the engine mutates this hundreds
/// of times per tick, and the immutability that matters is <see cref="WorldSnapshot"/>'s.
/// </para>
/// <para>
/// The rule that keeps state from becoming a second rulebook: <b>state stores ids and deltas, never
/// definitions, and never a value the catalog can already answer.</b> A label copied onto an
/// instance means a rename in content never reaches an existing save.
/// </para>
/// <para>
/// A save version and a content version are deliberately absent. They describe the file, not the
/// world; holding them here as well would be holding two answers to one question, and the day they
/// disagreed the loader would have no way to tell which was right.
/// </para>
/// </summary>
public sealed class WorldState
{
    /// <summary>The retained scenario this world runs on, by id.</summary>
    public required string ScenarioId { get; set; }

    public required OperationalClock Clock { get; init; }

    public required RandomState Random { get; init; }

    public required VesselState Vessel { get; init; }

    public required TaskRegistry Tasks { get; init; }

    public required ProgressLedger Progress { get; init; }

    /// <summary>
    /// The orders, ranked (room programs spec, Decision 2): the only demand a world holds. They
    /// replaced the committed plans, their claims on stock and their priorities (room programs plan,
    /// Task 12), so no order owns stock and the first room to call takes it (Decision 6).
    /// </summary>
    public required OrderBook Orders { get; init; }

    public required MissionLedger Missions { get; init; }

    public required AlertLedger Alerts { get; init; }

    public required JournalLedger Journal { get; init; }

    /// <summary>
    /// Whether this campaign's sites wait for their story flags, copied from
    /// <see cref="Scenario.StoryLocks"/> when the world is seeded (launch holoscreen spec, step C).
    /// <para>
    /// It is held here, and saved, although the scenario can answer it, for the reason a dock's
    /// <see cref="FacilityInstance.Hangar"/> is: the launch reads it on every press, and the engine is
    /// built from <c>(catalog, state)</c> alone, with no scenario in reach. A save whose value
    /// disagrees with its scenario is reported as drift, naming the scenario, so the copy cannot
    /// quietly open or close the archive under a campaign; reading the scenario at load instead
    /// would hand the engine a second source and make the save no longer sufficient on its own.
    /// </para>
    /// </summary>
    public required bool StoryLocks { get; init; }

    /// <summary>
    /// The story flags this world has recorded, through <see cref="RecordStoryFlag"/> and nothing
    /// else. The kernel never decides when a story beat happens; it only remembers that one did, so
    /// a site's <see cref="StratumDefinition.Unlock"/> can be read against it
    /// (<see cref="StoryLock.ClosedBy"/>).
    /// <para>
    /// Ordinal-sorted, so a save writes it in one order and the snapshot lists it in that order
    /// without a sort of its own; a hash set would write two saves of one world differently. It is
    /// kept apart from <see cref="ProgressLedger.Flags"/>, the older one-shot marks nothing sets yet,
    /// because a flag here opens what waits for it and is checked against the catalog's unlocks on every load,
    /// and a mark that happened to share a flag's name would otherwise open it.
    /// </para>
    /// </summary>
    public required SortedSet<string> StoryFlags { get; init; }

    /// <summary>
    /// What the vessel found in the programs of drones it beat, in the order found, and on which trip (fighter programs spec, Decision 20). Never taken back, so no bot
    /// keeps a program that has become one nobody may write. Nothing is kept where the scenario has no story locks: there everything may be used from the start
    /// (<see cref="MayUse"/>), and a record of it would be the catalog written into a save.
    /// </summary>
    public List<Find> Finds { get; } = new();

    /// <summary>
    /// What a program of the player's may say of all there is to find, in <see cref="ProgramFinds.All"/>'s order. The one answer for the commands, the snapshot and
    /// the check of a save, so that no screen offers a word the kernel refuses.
    /// </summary>
    public IReadOnlyList<FindId> MayUse(ContentCatalog catalog)
    {
        var all = ProgramFinds.All(catalog);
        return StoryLocks ? all.Where(id => Finds.Any(f => f.Id == id)).ToList() : all;
    }

    public required ProgramLedger Programs { get; init; }

    /// <summary>
    /// A program by id, the player's or the catalog's, or null. The one lookup: a caller that asked the catalog
    /// alone would find a facility on a program the player wrote running nothing.
    /// </summary>
    public FacilityProgram? ProgramOf(ContentCatalog catalog, ProgramId id) =>
        id.IsWritten ? Programs.Written.FirstOrDefault(p => p.Id == id) : catalog.Program(id);

    /// <summary>The program a facility runs, or null for one that runs none.</summary>
    public FacilityProgram? ProgramOf(ContentCatalog catalog, FacilityInstance facility) =>
        facility.Program is { } program ? ProgramOf(catalog, program) : null;

    /// <summary>
    /// The program a new bot of each purpose starts on, where the player chose one (bot equipment spec, Decision 4):
    /// what a bot keeps from the tick it is enrolled until it is given another. Only what the player set is held; a purpose
    /// with none set starts on the first of its programs the catalog ships (<see cref="NewBotProgramOf"/>), so a program
    /// shipped later reaches a campaign that never chose. Deleting the program drops its entry, so the next bot falls
    /// back rather than keeping nothing.
    /// </summary>
    public Dictionary<PurposeId, ProgramId> NewBotPrograms { get; } = new();

    /// <summary>
    /// The program a new bot whose tool is for <paramref name="purpose"/> starts on: the one the player set, else the
    /// purpose's first shipped one. Null for a purpose no program is for, and for a bot with no tool, which has none to run.
    /// </summary>
    public ProgramId? NewBotProgramOf(ContentCatalog catalog, PurposeId? purpose) =>
        purpose is not { } work ? null
        : NewBotPrograms.TryGetValue(work, out var set) ? set
        : catalog.FirstProgramFor(ProgramFor.OfPurpose(work))?.Id;

    /// <summary>Who each of the vessel's bots is (bots are individuals spec, Decision 1).</summary>
    public BotRoster Bots { get; } = new();

    /// <summary>
    /// The unfinished order for a refit that a bot waits for in its hangar, or is away for, or null. Read off the unfinished
    /// orders and kept nowhere, so a cancel frees the bot with nothing to undo.
    /// <para>
    /// A bot that is home again after its job is done is free, though its order may have a tick or two to go: units of a frame
    /// are alike, so another one landing first brings this bot home while the order still waits for its own. It may be sent to
    /// a second refit meanwhile, so the newest of its jobs is the one that speaks for it, whatever the orders' rank.
    /// </para>
    /// <para>
    /// It is null as well for a few ticks for a bot still at its factory, when its own unit landed first and brought another bot
    /// of its frame home: the order is finished, and the bot waits for that other one's unit. So null is not home, and whoever
    /// asks where a bot is reads <see cref="Bot.Factory"/>.
    /// </para>
    /// </summary>
    public Order? RefitOf(Bot bot)
    {
        Order? newest = null;
        TaskInstance? of = null;
        foreach (var order in Orders.Ranked)
        {
            foreach (var id in order.Jobs)
            {
                if (Tasks.Task(id) is { Script.Action: Refit refit } job && refit.Bot == bot.Id && (of is null || job.Id.Value > of.Id.Value))
                {
                    (newest, of) = (order, job);
                }
            }
        }

        return of is { IsFinished: false } || bot.Factory is not null ? newest : null;
    }

    /// <summary>
    /// The bot an unfinished order's refit has taken out of the hangar, or null: the one check of whether the order may be held
    /// or cancelled (bot equipment spec, Decision 9), asked by both commands, the snapshot and the save, or a card would offer
    /// what the kernel refuses.
    /// <para>
    /// A bot is away for the newest of its refits and no other, whether or not that one is finished. An older order may still
    /// wait for its own unit after another one has brought the bot home, and stopping it then strands nobody.
    /// </para>
    /// </summary>
    public Bot? BotAwayFor(Order order)
    {
        if (order.IsFinished)
        {
            return null;
        }

        foreach (var id in order.Jobs)
        {
            if (Tasks.Task(id) is { Script.Action: Refit refit } && Bots.Find(refit.Bot) is { Factory: not null } bot
                && !Tasks.All.Any(t => t.Id.Value > id.Value && t.Script.Action is Refit later && later.Bot == bot.Id))
            {
                return bot;
            }
        }

        return null;
    }

    /// <summary>
    /// How many whole units of a frame stand in a hangar and are not set aside for a call or a delivery: what the roster's
    /// bots there are held to. A bot leaves the hangar by name the tick a factory loads its refit and its unit goes in halves,
    /// so by what is merely there it would be counted beside the bot that has gone, or half of it with half of one arriving
    /// be taken for a whole.
    /// </summary>
    internal long FreeWholeUnitsOf(StorageInstance storage, ItemId item)
    {
        var there = storage.Stock.Where(s => s.Item == item).Sum(s => s.Amount);
        return there < Units.MilliPerUnit ? 0 : Math.Max(0, there - StorageMath.SetAside(Tasks, storage.Id, item)) / Units.MilliPerUnit;
    }

    /// <summary>
    /// Meets every whole bot standing free in a hangar that the roster does not name there yet
    /// (<see cref="FreeWholeUnitsOf"/>): a new one is enrolled, as the one made for it, and one of the roster's is home from its
    /// refit. Answers the new ones only: this is the way onto the roster in play. A bot becomes somebody when a whole one is
    /// in a hangar and not when it is assembled, because its line carries it in halves and a half is nobody. Hangars go in
    /// the vessel's order and frames in the catalog's, and each whole unit takes the oldest entry of its frame
    /// (<see cref="BotRoster.Homebound"/>), so two worlds that played the same name their bots the same.
    /// <para>
    /// It throws for a unit nobody made. Named anyway, it would be a bot with no fittings that no order accounts for, and the
    /// fault that put the stock there would show only as a stranger in the hangar.
    /// </para>
    /// </summary>
    internal IReadOnlyList<Bot> EnrolArrivals(ContentCatalog catalog)
    {
        List<Bot>? enrolled = null;
        foreach (var storage in Vessel.Storages)
        {
            if (!Vessel.Facilities.Any(f => f.Hangar == storage.Id))
            {
                continue;
            }

            foreach (var item in catalog.Items)
            {
                if (!item.Bot)
                {
                    continue;
                }

                // What is there at all is asked first: it settles nearly every tick, and what is free is a walk over every task.
                var named = Bots.Bots.Count(b => b.Hangar == storage.Id && b.Kind == item.Id);
                if (storage.WholeUnitsOf(item.Id) <= named)
                {
                    continue;
                }

                for (var whole = FreeWholeUnitsOf(storage, item.Id); named < whole; named++)
                {
                    var at = Bots.Homebound.FindIndex(h => h.Hangar == storage.Id && h.Frame == item.Id);
                    if (at < 0)
                    {
                        throw new InvalidOperationException($"A whole {item.Id} stands in '{storage.Id}' that no order made.");
                    }

                    var owed = Bots.Homebound[at];
                    Bots.Homebound.RemoveAt(at);
                    if (owed.Design is { } design)
                    {
                        (enrolled ??= new List<Bot>()).Add(Enrol(catalog, design, storage.Id));
                    }
                    else if (owed.Bot is { } id && Bots.Find(id) is { Factory: not null } back)
                    {
                        back.Factory = null;
                        back.Hangar = storage.Id;
                    }
                    else
                    {
                        throw new InvalidOperationException($"A whole {item.Id} in '{storage.Id}' is owed to bot {owed.Bot}, which is at no factory.");
                    }
                }
            }
        }

        return enrolled ?? (IReadOnlyList<Bot>)Array.Empty<Bot>();
    }

    /// <summary>
    /// Names a bot of <paramref name="design"/> and puts it on the roster in <paramref name="hangar"/>. What its tool is for
    /// gives it the second letter of its name and the program it starts on, whatever its frame (bot equipment spec, Decisions
    /// 4 and 5). It moves no stock: whoever calls it has the bot's unit in the hangar already.
    /// <para>
    /// The design's program is kept only when it still exists and is for that purpose. An order may be older than the
    /// program's deletion, and a bot must never keep one that is gone or that it cannot run, so any other design starts on
    /// what new bots of its purpose do.
    /// </para>
    /// </summary>
    public Bot Enrol(ContentCatalog catalog, BotDesign design, StorageId hangar)
    {
        var purpose = BotReading.PurposeOf(catalog, design.Build);
        var frame = catalog.Item(design.Build.Frame)!.Frame!;
        return Bots.Enrol(
            design.Build, frame.Letter, purpose is { } letters ? catalog.Purpose(letters)!.Letter : null, hangar,
            ProgramToKeep(catalog, design.Build, design.Program), WasLost);
    }

    /// <summary>
    /// Whether a bot's id was given out and the last trip it flew is a lost one, which is how a bot the caller found missing from the roster
    /// was lost, since none has flown after that. Any other that is missing was dropped from a save. One that stayed aboard answers
    /// yes too, and is home.
    /// </summary>
    internal bool FlewLastOnALostTrip(BotId bot) =>
        bot.Value >= 1 && bot.Value <= Bots.NextBotId
        && Missions.Missions.LastOrDefault(m => m.Bots.Contains(bot))?.Phase == MissionPhase.Lost;

    /// <summary>
    /// Whether a bot that is gone from the roster was called so on any lost trip it flew, one it stayed aboard for and came home from
    /// included: that trip's report goes on saying the name.
    /// </summary>
    private bool WasLost(string name) => Missions.Missions.Any(
        m => m.Phase == MissionPhase.Lost && m.Bots.Zip(m.Names).Any(b => BotDesignation.Same(b.Second, name) && Bots.Find(b.First) is null));

    /// <summary>
    /// The program a bot fitted so keeps, as it is enrolled and as it is refitted: <paramref name="wanted"/> while it still
    /// exists and is for what the bot's tool is now for, else the one new bots of that purpose start on, else none.
    /// </summary>
    internal ProgramId? ProgramToKeep(ContentCatalog catalog, BotBuild build, ProgramId? wanted)
    {
        var purpose = BotReading.PurposeOf(catalog, build);
        return ProgramToKeep(purpose, wanted is { } named ? ProgramOf(catalog, named) : null, NewBotProgramOf(catalog, purpose));
    }

    /// <summary>The same rule over what a snapshot has, so a screen that shows a design cannot promise its bot another program.</summary>
    internal static ProgramId? ProgramToKeep(PurposeId? purpose, FacilityProgram? wanted, ProgramId? usual) =>
        purpose is { } work && wanted?.For == ProgramFor.OfPurpose(work) ? wanted!.Id : usual;

    /// <summary>Every program there is, the catalog's first and then the player's: the one order they are listed in.</summary>
    public IReadOnlyList<FacilityProgram> AllPrograms(ContentCatalog catalog) =>
        Programs.Written.Count == 0 ? catalog.Programs : catalog.Programs.Concat(Programs.Written).ToList();

    /// <summary>
    /// The name to show for a facility: its own if the player gave it one, and the archetype's
    /// otherwise. Resolved here and nowhere else, so no call site can forget the fallback.
    /// </summary>
    public static string NameOf(ContentCatalog catalog, FacilityInstance facility) =>
        facility.NameOverride ?? catalog.Facility(facility.Archetype)?.Label ?? facility.Id.Value;

    /// <inheritdoc cref="NameOf(ContentCatalog, FacilityInstance)"/>
    public static string NameOf(ContentCatalog catalog, TransportInstance transport) =>
        transport.NameOverride ?? catalog.Transport(transport.Archetype)?.Label ?? transport.Id.Value;

    /// <inheritdoc cref="NameOf(ContentCatalog, FacilityInstance)"/>
    public static string NameOf(ContentCatalog catalog, StorageInstance storage) =>
        storage.NameOverride ?? catalog.Storage(storage.Archetype)?.Label ?? storage.Id.Value;
}
