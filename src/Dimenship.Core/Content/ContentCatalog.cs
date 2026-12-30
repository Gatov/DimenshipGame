using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// Everything static, linked and validated: the rulebook, with no campaign in it.
/// <para>
/// It is loaded <b>once per process</b>, is immutable, and is shared by every save opened during
/// that run. It is never copied into a save and never varies per save — a save references it by
/// <see cref="ContentVersion"/> and by ids, and by nothing else.
/// </para>
/// <para>
/// That is the strong form of "static", and it is worth naming because the weak form — a catalog
/// that is merely a separate object, but is constructed per world and can carry per-save fields —
/// is what <see cref="SchematicCatalog"/> was, and is how the unlock set came to live in it.
/// </para>
/// <para>
/// <see cref="Programs"/> are the programs <c>catalog/programs.json</c> ships, in file order
/// (room programs spec, Decision 10). The first for a kind of facility is what that kind starts on
/// (<see cref="FirstProgramFor"/>), and the loader refuses content with none for one that needs it: a
/// room with nothing to run would call no material, and wait for good.
/// </para>
/// </summary>
public sealed record ContentCatalog(
    string ContentVersion,
    SchematicCatalog Schematics,
    IReadOnlyList<ItemDefinition> Items,
    IReadOnlyList<StorageArchetype> Storages,
    IReadOnlyList<FacilityArchetype> Facilities,
    IReadOnlyList<TransportArchetype> Transports,
    IReadOnlyList<PowerSinkDefinition> Sinks,
    IReadOnlyList<ReactorArchetype> Reactors,
    IReadOnlyList<StratumDefinition> Strata,
    IReadOnlyList<FacilityProgram> Programs)
{
    /// <summary>
    /// The pattern every catalog id matches. The colon in the authored tier's <c>user:</c> prefix
    /// is unrepresentable here, which is what makes the two id spaces provably disjoint rather
    /// than disjoint by convention: a save can never smuggle a redefinition of a shipped schematic
    /// past the catalog by minting an id that collides with one.
    /// </summary>
    public const string IdPattern = "^[a-z][a-z0-9_]*$";

    /// <summary>
    /// The item half-made work becomes (room programs spec, Decision 9): the one item
    /// <c>items.json</c> marks <c>"scrap": true</c>, or null when none is. The loader refuses two,
    /// because a cancelled run would then have to choose which to leave, and a catalog that named
    /// Scrap by a shipped id instead would be content the kernel could not be tested without.
    /// </summary>
    public ItemId? Scrap { get; init; }

    /// <summary>
    /// The kinds of thing a bot can target (<c>catalog/targets.json</c>, target picker spec, Decision 2), in file order.
    /// An init property rather than a parameter, as <see cref="Scrap"/> is, because a catalog with no bot needs none.
    /// </summary>
    public IReadOnlyList<TargetKind> TargetKinds { get; init; } = Array.Empty<TargetKind>();

    public TargetKind? TargetKind(TargetKindId id) => Find(TargetKinds, id, static k => k.Id);

    /// <summary>
    /// The tactics a fighter's program may set (<c>catalog/tactics.json</c>), in file order. An init property as
    /// <see cref="TargetKinds"/> is, and for its reason.
    /// </summary>
    public IReadOnlyList<TacticDefinition> Tactics { get; init; } = Array.Empty<TacticDefinition>();

    public TacticDefinition? Tactic(TacticId id) => Find(Tactics, id, static t => t.Id);

    /// <summary>The tactic that is flown this way, for a report, which knows what a bot flew. No two are the same.</summary>
    public TacticDefinition? Tactic(Maneuver maneuver) => Tactics.FirstOrDefault(t => t.Maneuver == maneuver);

    /// <summary>
    /// What goes in a bot's sockets (<c>catalog/fittings.json</c>, bot equipment spec, Decision 1), in file order. An init
    /// property as <see cref="TargetKinds"/> is, and for its reason.
    /// </summary>
    public IReadOnlyList<FittingDefinition> Fittings { get; init; } = Array.Empty<FittingDefinition>();

    /// <summary>The work a bot's tool can be for (<c>catalog/purposes.json</c>), in file order.</summary>
    public IReadOnlyList<PurposeDefinition> Purposes { get; init; } = Array.Empty<PurposeDefinition>();

    /// <summary>What camouflage can pass for (<c>catalog/patterns.json</c>), in file order.</summary>
    public IReadOnlyList<PatternDefinition> Patterns { get; init; } = Array.Empty<PatternDefinition>();

    /// <summary>
    /// The programs swarms run (drone swarm spec, Decision 10), in file order and apart from <see cref="Programs"/>: every
    /// list the player reads and every default is built from that one, so a program nobody has found is in none of them.
    /// </summary>
    public IReadOnlyList<FacilityProgram> SwarmPrograms { get; init; } = Array.Empty<FacilityProgram>();

    /// <summary>
    /// The computers a vessel may have (<c>catalog/computers.json</c>; micro-cores spec, Decision 2), in file order. An init
    /// property as <see cref="TargetKinds"/> is, because a vessel may have no computer.
    /// </summary>
    public IReadOnlyList<ComputerDefinition> Computers { get; init; } = Array.Empty<ComputerDefinition>();

    public ComputerDefinition? Computer(ComputerId id) => Find(Computers, id, static c => c.Id);

    public FacilityProgram? SwarmProgram(ProgramId id) => Find(SwarmPrograms, id, static p => p.Id);

    public FittingDefinition? Fitting(FittingId id) => Find(Fittings, id, static f => f.Id);

    public PatternDefinition? Pattern(PatternId id) => Find(Patterns, id, static p => p.Id);

    public PurposeDefinition? Purpose(PurposeId id) => Find(Purposes, id, static p => p.Id);

    /// <summary>
    /// An item's label, or its id for one the catalog has lost. The loader reports that as drift, so the id is a last resort and
    /// no error in a screen's render.
    /// </summary>
    public string LabelOf(ItemId id) => Item(id)?.Label ?? id.Value;

    public FacilityArchetype? Facility(FacilityArchetypeId id) => Find(Facilities, id, static a => a.Id);

    /// <summary>
    /// Whether some facility is commissioned by <paramref name="item"/>. Asked of what the facilities name, and never of the item, since
    /// an item that said it of itself would be one more field that can disagree with them.
    /// </summary>
    public bool IsConstructionUnit(ItemId item) => Facilities.Any(facility => facility.ConstructionUnit == item);

    public TransportArchetype? Transport(TransportArchetypeId id) => Find(Transports, id, static a => a.Id);

    public StorageArchetype? Storage(StorageArchetypeId id) => Find(Storages, id, static a => a.Id);

    public PowerSinkDefinition? Sink(PowerSinkId id) => Find(Sinks, id, static s => s.Id);

    public ReactorArchetype? Reactor(ReactorArchetypeId id) => Find(Reactors, id, static a => a.Id);

    /// <summary>
    /// The one site a scan finds, or null where no site has to be found. One and not a list, since which of several a scan would find is a
    /// choice nothing makes yet; the loader refuses a second.
    /// </summary>
    public StratumDefinition? SiteToFind => Strata.FirstOrDefault(s => s.Scan is not null);

    public StratumDefinition? Stratum(StratumId id) => Find(Strata, id, static s => s.Id);

    public FacilityProgram? Program(ProgramId id) => Find(Programs, id, static p => p.Id);

    /// <summary>
    /// The program a kind of facility starts on: the first in file order written for it (reactor program
    /// spec, Decision 8), or null for a kind no program is for, which is the extractor's. The loader refuses
    /// content whose commandable factory, reactor or pad has none.
    /// </summary>
    public FacilityProgram? FirstProgramFor(ProgramFor type) => Find(Programs, type, static p => p.For);

    public ItemDefinition? Item(ItemId id) => Find(Items, id, static i => i.Id);

    /// <summary>
    /// The first entry in file order with this key, or null. It walks by index and the key is handed in, because a tick asks
    /// hundreds of these: an enumerator, or a test that captured the id, would be allocated at every one.
    /// </summary>
    private static T? Find<T, TKey>(IReadOnlyList<T> entries, TKey key, Func<T, TKey> keyOf)
        where T : class
        where TKey : struct, IEquatable<TKey>
    {
        for (var i = 0; i < entries.Count; i++)
        {
            if (keyOf(entries[i]).Equals(key))
            {
                return entries[i];
            }
        }

        return null;
    }
}
