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
    /// because a flag here opens a site and is checked against the catalog's unlocks on every load,
    /// and a mark that happened to share a flag's name would otherwise open the site.
    /// </para>
    /// </summary>
    public required SortedSet<string> StoryFlags { get; init; }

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
    /// Enrols every whole bot standing in a hangar that the roster does not name yet, as the one made for it, and answers
    /// them: the way onto the roster in play. A bot becomes somebody when a whole one is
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

                var whole = storage.WholeUnitsOf(item.Id);
                for (var named = Bots.Bots.Count(b => b.Hangar == storage.Id && b.Kind == item.Id); named < whole; named++)
                {
                    var at = Bots.Homebound.FindIndex(h => h.Hangar == storage.Id && h.Frame == item.Id);
                    if (at < 0 || Bots.Homebound[at].Design is not { } design)
                    {
                        throw new InvalidOperationException($"A whole {item.Id} stands in '{storage.Id}' that no order made.");
                    }

                    Bots.Homebound.RemoveAt(at);
                    (enrolled ??= new List<Bot>()).Add(Enrol(catalog, design, storage.Id));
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
        var purpose = BotReading.Of(catalog, design.Build).Purpose;
        var frame = catalog.Item(design.Build.Frame)!.Frame!;
        var chosen = purpose is { } work && design.Program is { } named && ProgramOf(catalog, named)?.For == ProgramFor.OfPurpose(work)
            ? design.Program
            : NewBotProgramOf(catalog, purpose);
        return Bots.Enrol(design.Build, frame.Letter, purpose is { } letters ? catalog.Purpose(letters)!.Letter : null, hangar, chosen);
    }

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

    /// <inheritdoc cref="NameOf(ContentCatalog, FacilityInstance)"/>
    public static string NameOf(ContentCatalog catalog, ReactorInstance reactor) =>
        reactor.NameOverride ?? catalog.Reactor(reactor.Archetype)?.Label ?? reactor.Id.Value;
}
