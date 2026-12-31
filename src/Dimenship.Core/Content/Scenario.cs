using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// One campaign's starting position, expressed against the catalog: which machines this vessel
/// has, where they sit, what is aboard at tick zero, and what is already running.
/// <para>
/// The scenario is <b>retained, not discarded</b>. It authors every node slot the campaign will
/// ever show, including the ones nothing has been built in yet, which is what a layout that
/// reveals facilities as they are built requires. Placement therefore stays in content and never
/// reaches a save: edit a layout, and existing campaigns get the edit.
/// </para>
/// </summary>
public sealed record Scenario(
    string Id,
    string Label,
    long EnergyCapacity,

    /// <summary>
    /// The one global Resource Storage, which every haul starts from or ends at. Named rather than positional: that the
    /// first declared storage is the hold would be a convention enforced by nothing and breakable by reordering a JSON
    /// array. The seeder copies it onto <see cref="State.VesselState.Hold"/>, which is what the engine reads.
    /// </summary>
    StorageId Hold,
    IReadOnlyList<ScenarioStorage> Storages,
    IReadOnlyList<ScenarioFacility> Facilities,
    IReadOnlyList<ScenarioRoute> Routes,

    /// <summary>
    /// Where the power core is drawn. Authored like every other cell rather than pinned by the
    /// view: a layout whose coordinates are fixed everywhere except for one node is a layout with
    /// a node nobody can move.
    /// </summary>
    NodePlacement Power,
    IReadOnlyList<PowerSinkId> Sinks,
    IReadOnlyList<SchematicId> UnlockedSchematics,
    IReadOnlyList<ScenarioTransfer> InitialTransfers)
{
    /// <summary>
    /// The text a new game of this scenario opens with, or null for none. The kernel never reads
    /// it; it is carried for the shell's campaign intro
    /// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>).
    /// <para>
    /// It sits here rather than in the shell because it belongs to a campaign, and a campaign is
    /// content: an edited intro reaches every game of the scenario, including ones in progress,
    /// because the scenario is retained in content and never written to a save. An init property
    /// rather than a positional one, because no rule of the vessel depends on it, and every
    /// scenario built in a test would otherwise have to name a value nothing reads.
    /// </para>
    /// </summary>
    public ScenarioIntro? Intro { get; init; }

    /// <summary>
    /// Whether this campaign's sites wait for their story flags (<see cref="StratumDefinition.Unlock"/>).
    /// False for Sandbox, so the same catalog opens every site there.
    /// <para>
    /// It belongs to the scenario and not the catalog because the catalog is shared by every world of
    /// a process: a lock honoured everywhere would close the archive in Sandbox and in the demo,
    /// which must stay as they are. Like <see cref="Intro"/> it is an init property with a default, so
    /// no scenario built in a test has to name a value it does not use.
    /// </para>
    /// </summary>
    public bool StoryLocks { get; init; }

    /// <summary>
    /// The slots this campaign opens as bare hull, and what preparing them costs, or null when the
    /// vessel is whole. Every shipped scenario has them. An init property with a default for the reason
    /// <see cref="StoryLocks"/> is: a scenario built in a test would otherwise have to spell a value it
    /// does not use.
    /// </summary>
    public ScenarioUnfinished? Unfinished { get; init; }

    /// <summary>
    /// The bots this campaign opens with, one entry each, in the order they are named (bot equipment spec, Decision 8). An
    /// init property with a default for the reason <see cref="StoryLocks"/> is: most scenarios have none.
    /// </summary>
    public IReadOnlyList<ScenarioBot> Bots { get; init; } = Array.Empty<ScenarioBot>();

    /// <summary>
    /// The seed a new game of this scenario starts on, or null for the one every game starts on
    /// (<c>docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md</c>, Decision 6). A campaign whose first fights are part of its
    /// story has to say which swarms they meet, and the seed alone decides that. It is read once, by the seeder: a save holds the
    /// streams it made, so editing it reaches new games only.
    /// </summary>
    public ulong? StartSeed { get; init; }

    /// <summary>
    /// The vessel's computer, or null when it has none, and then nothing counts micro-cores and nothing waits for any
    /// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 2). An init property with a
    /// default for the reason <see cref="StoryLocks"/> is.
    /// </summary>
    public ScenarioComputing? Computing { get; init; }

    /// <summary>
    /// A copy of this scenario whose main hold (<see cref="Hold"/>) opens with <paramref name="stock"/>
    /// in place of whatever it opened with, and every other storage as it was, for a caller that
    /// holds a linked scenario and wants a different hold: a replay script whose scheduling question
    /// needs more material than the vessel opens with, and a test that wants a stocked vessel.
    /// <para>
    /// It replaces the hold's list rather than adding to it: a merge would let the shipped stock reach
    /// a run by an item the caller forgot to list. It does not re-check what the loader checks (capacity, what the hold accepts):
    /// the caller that takes the list from an author, as the replay script does, checks it.
    /// </para>
    /// </summary>
    public Scenario WithHoldStock(IReadOnlyList<ItemAmount> stock)
    {
        if (Storages.All(s => s.Id != Hold))
        {
            throw new InvalidOperationException($"Scenario '{Id}' names hold '{Hold}', which is not one of its storages.");
        }

        return this with
        {
            Storages = Storages.Select(s => s.Id == Hold ? s with { Initial = stock } : s).ToList(),
        };
    }

    /// <summary>
    /// A copy of this scenario with no bare slot: every space is ready and every line opens as the vessel
    /// authors it. The shipped vessel opens with four slots bare, and a question about two factories
    /// sharing work, asked by a replay script or a test, would otherwise first have to play the hours of
    /// bulkheads that open the second one. A second, whole scenario in the content was rejected: it would
    /// be a vessel no player can start, kept in step with the one they can.
    /// </summary>
    public Scenario WithReadyHull() => this with { Unfinished = null };
}

/// <summary>
/// The vessel's computer as a scenario authors it: the cell of its card, and which of the catalog's computers it is. It holds
/// no figure, because one here would be a second capacity that an upgrade, which changes the model, would leave behind.
/// </summary>
public sealed record ScenarioComputing(NodePlacement Placement, ComputerId Model);

/// <summary>
/// One bot standing in a hangar as a campaign opens, and what is fitted to it. Its unit is counted into the hangar's stock by
/// the seeder and is never written there too, since stock alone does not say what the bot was built to be.
/// </summary>
public sealed record ScenarioBot(StorageId Hangar, BotBuild Build);

/// <summary>
/// A campaign's unfinished vessel: the material preparation is paid in, the price list indexed by
/// how many spaces have been started, the lines preparation leaves unbuilt, and each bare slot.
/// </summary>
public sealed record ScenarioUnfinished(
    ItemId Material,

    /// <summary>
    /// Milli-units of <see cref="Material"/>, as every quantity in the kernel is: 6 bulkheads is
    /// <c>6000</c>. The loader holds each to a whole number of units and never lower than the one
    /// before.
    /// </summary>
    IReadOnlyList<long> Prices,
    IReadOnlyList<ExecutorId> LinesLeftUnbuilt,
    IReadOnlyList<BareSlot> Slots);

/// <summary>
/// One slot that opens as bare hull: its facility, the line that will bring its material, and one
/// line of what happened to it, which the shell shows and the kernel never reads.
/// </summary>
public sealed record BareSlot(ExecutorId Facility, ExecutorId SupplyLine, string History);

/// <summary>
/// A scenario's opening text: a kicker line, a title and one to four paragraphs, each with an
/// optional picture. Four because the story's own intro is four sentences, each under its drawing
/// (<c>docs/design/story.md</c>, section 2).
/// <para>
/// Lengths are content rules, checked by the loader with the field named
/// (<see cref="MaxKickerLength"/> and the rest). The panel that shows it is a fixed size, and copy
/// that did not fit would otherwise be clipped on screen, where nobody reports it.
/// </para>
/// </summary>
public sealed record ScenarioIntro(string Kicker, string Title, IReadOnlyList<IntroParagraph> Body)
{
    public const int MaxKickerLength = 48;
    public const int MaxTitleLength = 72;
    public const int MaxParagraphLength = 280;
    public const int MaxParagraphs = 4;
}

/// <summary>
/// One paragraph of an intro and the picture beside it.
/// <para>
/// <see cref="Art"/> is a name, not a path: the shell finds the drawing by convention among the
/// story's line art (<c>Dimenship.ShellModel.StoryArt.PathOf</c>), the way a fitting's image is found
/// (<c>Dimenship.ShellModel.Robotics.BotArt</c>), and leaves the drawing out with a warning when there is none. The loader
/// cannot check it, because the art is outside the content tree, and content that named a path would
/// be naming the shell's folders.
/// </para>
/// </summary>
public sealed record IntroParagraph(string Text, string? Art);

/// <summary>
/// A storage this campaign starts with.
/// <para>
/// <see cref="Placement"/> is null for a facility's local buffer, which has no card of its own:
/// it is drawn inside the card of the facility that works it, so a route ending at the buffer ends
/// at that facility. A storage that is neither placed nor any facility's buffer is a content error.
/// </para>
/// </summary>
public sealed record ScenarioStorage(
    StorageId Id,
    StorageArchetypeId Archetype,
    string? NameOverride,
    IReadOnlyList<ItemAmount> Initial,
    NodePlacement? Placement);

/// <summary>
/// A facility this campaign has, or will have. <see cref="BuiltAtStart"/> false authors a slot the
/// campaign reveals when something is built in it — the placement exists from the first frame, and
/// only the machine standing in it is dynamic.
/// </summary>
public sealed record ScenarioFacility(
    ExecutorId Id,
    FacilityArchetypeId Archetype,

    /// <summary>"Factory Alpha". Null leaves the archetype's own label, which is the same
    /// null-means-ask-content indirection the rest of the tier uses.</summary>
    string? NameOverride,
    StorageId LocalStorage,
    SchematicId? InitialSchematic,
    bool BuiltAtStart,
    NodePlacement Placement)
{
    /// <summary>
    /// The storage a mission dock draws its bots from and returns them to: the hangar. Required of
    /// a mission dock and refused on any other facility, so a pad that cannot find its crew is a
    /// content error and not a launch that quietly has nobody to send. It is an init property for
    /// the reason <see cref="Scenario.Intro"/> is: a facility that is not a dock never names one.
    /// </summary>
    public StorageId? Hangar { get; init; }
}

/// <summary>
/// A transport line the campaign starts with. It is an edge, so it has no placement: the graph
/// draws it between the storages its route joins.
/// <para>
/// <c>LengthTicks</c> is here and not on the archetype because it is physical distance and belongs
/// to the instance: the four hold-star legs share two archetypes and are not the same length. It is
/// also the line's capacity, at one tick of throughput per tick of length, which is why no
/// capacity is authored anywhere.
/// </para>
/// </summary>
public sealed record ScenarioRoute(
    ExecutorId Id,
    TransportArchetypeId Archetype,
    string? NameOverride,
    StorageId From,
    StorageId To,
    long LengthTicks,
    bool BuiltAtStart);

/// <summary>
/// A transfer the campaign starts with. <c>Quantity</c> is null for a standing order — haul this
/// item down this line for as long as there is any to haul.
/// </summary>
public sealed record ScenarioTransfer(
    ItemId Item, long? Quantity, StorageId From, StorageId To, ExecutorId Executor);
