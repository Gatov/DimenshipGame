using System.Text.Json.Serialization;

namespace Dimenship.Core.Content.Json;

// The shapes the files on disk actually have: one record per file, one per row.
//
// Everything is nullable, including the numbers and the flags, because "absent" has to be a
// collectable error rather than a silent default. A facility that forgot its run must be
// reported, not quietly built at zero. The link phase is where absence becomes a message.
//
// Every record disallows unmapped members, which is what makes a misspelled field a load error
// instead of a value that never arrives. "notes" is declared wherever it is useful and read
// nowhere: it is where the reasoning the C# comments hold goes, and the loader ignores it.
//
// Enums are strings here and parsed by hand in the link phase, so an unknown name is reported
// with the names that would have worked.

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ManifestFile
{
    public string? ContentVersion { get; init; }

    public IReadOnlyList<string>? Catalog { get; init; }

    public IReadOnlyList<string>? Scenarios { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemAmountDto
{
    public string? Item { get; init; }

    public long? Quantity { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlacementDto
{
    public int? Column { get; init; }

    public int? Row { get; init; }

    public string? Badge { get; init; }

    public int? Span { get; init; }
}

/// <summary>
/// A scenario's <c>computing</c> entry: the cell of the vessel's computer and the id of the computer it is. A cell
/// written out rather than a <see cref="PlacementDto"/>, so a <c>span</c> is an unknown field here: the card's rows
/// are laid out for one cell.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ComputingDto
{
    public int? Column { get; init; }

    public int? Row { get; init; }

    public string? Badge { get; init; }

    public string? Model { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public long? HoldCapacity { get; init; }

    public bool? Bot { get; init; }

    public string? Unit { get; init; }

    /// <summary>Milli-kilograms a piece. Required on a counted item a factory consumes, refused on a weighed one.</summary>
    public long? PieceWeight { get; init; }

    /// <summary>Optional, false when absent: at most one item is Scrap.</summary>
    public bool? Scrap { get; init; }

    /// <summary>What the bot is built on. Required on a bot, and only on a bot.</summary>
    public FrameDto? Frame { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemsFile
{
    public IReadOnlyList<ItemDto>? Items { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SchematicDto
{
    public string? Id { get; init; }

    public ItemAmountDto? Output { get; init; }

    public IReadOnlyList<ItemAmountDto>? Inputs { get; init; }

    public long? Energy { get; init; }

    public string? RequiredFacilityType { get; init; }

    /// <summary>Optional, false when absent: a recipe the planner never picks by itself.</summary>
    public bool? ByRequestOnly { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SchematicsFile
{
    public IReadOnlyList<SchematicDto>? Schematics { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FacilityDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Type { get; init; }

    public long? RunTicks { get; init; }

    public long? RunEnergy { get; init; }

    public long? StandingPowerDraw { get; init; }

    public long? SwitchOverTicks { get; init; }

    public long? BufferPermille { get; init; }

    /// <summary>Required: the thousandths of a micro-core it uses once built.</summary>
    public long? CoresStanding { get; init; }

    /// <summary>Required: what it uses beside that while it works, which is 0 on a <c>mission_dock</c> alone.</summary>
    public long? CoresWorking { get; init; }

    public bool? Commandable { get; init; }

    /// <summary>
    /// Required. JSON null means the facility is never commissioned by a construction unit;
    /// a string must name a known item.
    /// </summary>
    [JsonRequired]
    public string? ConstructionUnit { get; init; }

    /// <summary>
    /// Required. One player-facing sentence: what this machine is for. Never <c>Notes</c> — that
    /// field is the content author's margin, and this one is read to the player.
    /// </summary>
    [JsonRequired]
    public string? Purpose { get; init; }

    /// <summary>
    /// Required on a <c>mission_dock</c> and refused on any other type: the most a craft launched
    /// from this pad brings back from a rock field, in milli-units: the trip stops when it is full.
    /// </summary>
    public long? CraftHold { get; init; }

    /// <summary>
    /// Required, and positive, on a <c>mission_dock</c> and refused on any other type: how many bays
    /// the pad's craft has, each holding one bot.
    /// </summary>
    public long? CraftBays { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FacilitiesFile
{
    public IReadOnlyList<FacilityDto>? Facilities { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TransportDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public long? ThroughputPerTick { get; init; }

    public long? StandingPowerDraw { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TransportsFile
{
    public IReadOnlyList<TransportDto>? Transports { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public long? CapacityPermille { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StoragesFile
{
    public IReadOnlyList<StorageDto>? Storages { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SinkDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public long? PowerDraw { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SinksFile
{
    public IReadOnlyList<SinkDto>? Sinks { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReactorDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Fuel { get; init; }

    public long? FuelPerTick { get; init; }

    public long? EnergyPerFuel { get; init; }

    public long? CapacityCeiling { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReactorsFile
{
    public IReadOnlyList<ReactorDto>? Reactors { get; init; }

    public string? Notes { get; init; }
}

/// <summary>The programs a facility may run (room programs spec, Decision 10). The first for a kind is the one that kind starts on.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgramsFile
{
    public IReadOnlyList<ProgramDto>? Programs { get; init; }

    /// <summary>Optional: the programs swarms run, which no list the player reads names.</summary>
    public IReadOnlyList<ProgramDto>? SwarmPrograms { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgramDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    /// <summary>What the program is for: a kind of facility, by the name <c>facilities.json</c> gives a type, or a purpose, by its id.</summary>
    public string? For { get; init; }

    public IReadOnlyList<RuleDto>? Rules { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StratumDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Kind { get; init; }

    /// <summary>What the tool of every bot sent here must be for. Required, and empty for a site that takes no bot.</summary>
    public string? Purpose { get; init; }

    public IReadOnlyList<ItemAmountDto>? Yields { get; init; }

    public long? TransitTicks { get; init; }

    public long? WorkTicks { get; init; }

    /// <summary>A rock field, authored instead of <see cref="WorkTicks"/>.</summary>
    public RockFieldDto? Field { get; init; }

    public long? EnergyCost { get; init; }

    public long? HazardPermille { get; init; }

    /// <summary>Required and positive on every site: the most bots one trip here may carry.</summary>
    public long? BotLimit { get; init; }

    /// <summary>Optional: the story flag this site waits for, an id matching the catalog pattern.</summary>
    public string? Unlock { get; init; }

    /// <summary>Optional, and only on a timed site: the pattern in <c>patterns.json</c> a bot has to wear here.</summary>
    public string? Disguise { get; init; }

    /// <summary>Optional, and on one site at most: the site has to be found before a launch may go to it.</summary>
    public SiteScanDto? Scan { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SiteScanDto
{
    public long? GoodForTicks { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StrataFile
{
    public IReadOnlyList<StratumDto>? Strata { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioStorageDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public IReadOnlyList<ItemAmountDto>? Initial { get; init; }

    /// <summary>Absent for a facility's local buffer, which is drawn inside that facility's card.</summary>
    public PlacementDto? Placement { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioFacilityDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public string? LocalStorage { get; init; }

    public string? Hangar { get; init; }

    public string? InitialSchematic { get; init; }

    public bool? BuiltAtStart { get; init; }

    public PlacementDto? Placement { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioRouteDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public string? From { get; init; }

    public string? To { get; init; }

    /// <summary>
    /// How many ticks cargo spends on this line. Optional, and one when absent: one tick is the
    /// shortest a belt can be, so the default is the honest floor rather than an invented figure.
    /// </summary>
    public long? LengthTicks { get; init; }

    public bool? BuiltAtStart { get; init; }

    public string? Notes { get; init; }
}

/// <summary>A transfer the campaign starts with. An absent <c>quantity</c> is a standing order.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioTransferDto
{
    public string? Item { get; init; }

    public long? Quantity { get; init; }

    public string? From { get; init; }

    public string? To { get; init; }

    public string? Executor { get; init; }

    public string? Notes { get; init; }
}

/// <summary>A scenario's opening text. Parsed here and length-checked at link.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioIntroDto
{
    public string? Kicker { get; init; }

    public string? Title { get; init; }

    public IReadOnlyList<IntroParagraphDto>? Body { get; init; }
}

/// <summary>One paragraph of a scenario's intro, and the picture shown with it, if any.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record IntroParagraphDto
{
    public string? Text { get; init; }

    public string? Art { get; init; }
}

/// <summary>
/// A scenario's unfinished vessel. <c>prices</c> are milli-units of <c>material</c>, as every
/// quantity in content is, one per bare slot, indexed by how many spaces have been started.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UnfinishedDto
{
    public string? Material { get; init; }

    public IReadOnlyList<long>? Prices { get; init; }

    public IReadOnlyList<string>? LinesLeftUnbuilt { get; init; }

    public IReadOnlyList<BareSlotDto>? Slots { get; init; }
}

/// <summary>One slot that opens as bare hull, the line its material arrives on, and its history.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BareSlotDto
{
    public string? Facility { get; init; }

    public string? SupplyLine { get; init; }

    public string? History { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioFile
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    /// <summary>
    /// Another scenario whose vessel this one takes whole. Beside it a scenario may give only its
    /// own id, label, notes, intro, storyLocks and unfinished; every vessel field is refused at link.
    /// </summary>
    public string? BasedOn { get; init; }

    public ScenarioIntroDto? Intro { get; init; }

    /// <summary>
    /// Optional, false when absent: whether the campaign's sites wait for their story flags. Allowed
    /// beside <c>basedOn</c>, as <c>intro</c> is, because it is the campaign's and not the vessel's.
    /// </summary>
    public bool? StoryLocks { get; init; }

    /// <summary>
    /// Optional: the slots this campaign opens as bare hull and what preparing them costs. Allowed
    /// beside <c>basedOn</c>, as <c>storyLocks</c> is.
    /// </summary>
    public UnfinishedDto? Unfinished { get; init; }

    public long? EnergyCapacity { get; init; }

    public string? Hold { get; init; }

    public IReadOnlyList<ScenarioStorageDto>? Storages { get; init; }

    public IReadOnlyList<ScenarioFacilityDto>? Facilities { get; init; }

    public IReadOnlyList<ScenarioRouteDto>? Routes { get; init; }

    public PlacementDto? Power { get; init; }

    /// <summary>Optional: the vessel's computer. A vessel field, so never beside <c>basedOn</c>.</summary>
    public ComputingDto? Computing { get; init; }

    public IReadOnlyList<string>? Sinks { get; init; }

    public IReadOnlyList<string>? UnlockedSchematics { get; init; }

    public IReadOnlyList<ScenarioTransferDto>? InitialTransfers { get; init; }

    /// <summary>Optional: the bots the vessel opens with, one entry each. A vessel field, so never beside <c>basedOn</c>.</summary>
    public IReadOnlyList<ScenarioBotDto>? Bots { get; init; }

    public string? Notes { get; init; }
}

/// <summary>
/// One bot a vessel opens with: its frame, and either the <c>purpose</c> whose basic set it takes or its own <c>fittings</c>
/// by the socket each is in, an empty object for a bare frame.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioBotDto
{
    public string? Hangar { get; init; }

    public string? Frame { get; init; }

    public string? Purpose { get; init; }

    public IReadOnlyDictionary<string, string?>? Fittings { get; init; }

    public string? Notes { get; init; }
}

/// <summary>
/// A rock field: the rules a trip's rocks are grown by. Loads are milli-units and distances millimetres, and every one is
/// required, except that a field with a <see cref="Swarm"/> may leave out every number of its rocks and have none.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RockFieldDto
{
    /// <summary>The kind of target its rocks are; required.</summary>
    public string? Kind { get; init; }

    /// <summary>Rock loads, small to large.</summary>
    public IReadOnlyList<long>? Sizes { get; init; }

    public long? LeastTotal { get; init; }

    public long? Fewest { get; init; }

    public long? Most { get; init; }

    public long? Near { get; init; }

    public long? Far { get; init; }

    public long? Side { get; init; }

    public long? Gap { get; init; }

    public long? Stand { get; init; }

    public long? UnloadTicks { get; init; }

    public long? WorkLimit { get; init; }

    /// <summary>Optional: the drones the field holds.</summary>
    public SwarmDto? Swarm { get; init; }
}

/// <summary>
/// The swarm of a field (drone swarm spec, Decision 1): the rules its drones are grown by. Distances are millimetres, and
/// every field is required.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SwarmDto
{
    /// <summary>The kind of target its drones are.</summary>
    public string? Kind { get; init; }

    /// <summary>The program each drone runs, an id of <c>swarmPrograms</c>.</summary>
    public string? Program { get; init; }

    /// <summary>How far from the craft the ship lies.</summary>
    public long? Distance { get; init; }

    /// <summary>How far from the ship a drone sees.</summary>
    public long? Ring { get; init; }

    public long? Fewest { get; init; }

    public long? Most { get; init; }

    public long? Near { get; init; }

    public long? Far { get; init; }

    public long? SprintTicks { get; init; }

    /// <summary>The kind of target the scrap of its drones is.</summary>
    public string? ScrapKind { get; init; }

    /// <summary>How much scrap a bot loads in a tick, in milli-units.</summary>
    public long? LoadsPerTick { get; init; }

    public DroneDto? Drone { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DroneDto
{
    public long? Acceleration { get; init; }

    public WeaponDto? Weapon { get; init; }

    /// <summary>The damage it takes before it is down.</summary>
    public long? Strength { get; init; }

    /// <summary>What it leaves where it falls, in milli-units; 0 for nothing.</summary>
    public long? Scrap { get; init; }
}

/// <summary>What makes a tool a weapon, on a fitting's tool and on a drone alike.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WeaponDto
{
    public long? BestRange { get; init; }

    public long? FarRange { get; init; }

    public long? Damage { get; init; }

    /// <summary>The ticks from one shot to the next.</summary>
    public long? FireTicks { get; init; }

    /// <summary>How fast it can follow a target, in millionths of a radian a tick.</summary>
    public long? TurnSpeed { get; init; }
}

/// <summary><c>catalog/targets.json</c>: the kinds of thing a bot can target (target picker spec, Decision 2).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TargetKindsFile
{
    public IReadOnlyList<TargetKindDto>? TargetKinds { get; init; }

    public string? Notes { get; init; }
}

/// <summary>One kind of target: an id, a label, and the properties a picker may ask of it.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TargetKindDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public IReadOnlyList<TargetPropertyDto>? Properties { get; init; }

    public string? Notes { get; init; }
}

/// <summary>One property: <c>number</c> with a <c>unit</c>, or <c>tag</c> with its <c>values</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TargetPropertyDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Type { get; init; }

    public string? Unit { get; init; }

    public IReadOnlyList<string>? Values { get; init; }
}

/// <summary>A bot's frame. Volume and mass are milli-kilograms, and every field is required.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FrameDto
{
    public string? Letter { get; init; }

    public long? Volume { get; init; }

    public long? Mass { get; init; }

    public long? Power { get; init; }

    public IReadOnlyList<ItemAmountDto>? Cost { get; init; }

    public long? Energy { get; init; }

    public IReadOnlyList<SocketDto>? Sockets { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SocketDto
{
    public string? Name { get; init; }

    public string? Kind { get; init; }
}

/// <summary><c>catalog/fittings.json</c>: what goes in a bot's sockets (bot equipment spec, Decision 1).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FittingsFile
{
    public IReadOnlyList<FittingDto>? Fittings { get; init; }

    public string? Notes { get; init; }
}

/// <summary>One fitting: a <c>tool</c> has a <c>tool</c> field, a <c>thruster</c> a <c>thruster</c>, and no other kind has either.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FittingDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Kind { get; init; }

    public long? Volume { get; init; }

    public long? Mass { get; init; }

    public long? Power { get; init; }

    public IReadOnlyList<ItemAmountDto>? Cost { get; init; }

    public long? Energy { get; init; }

    public ToolDto? Tool { get; init; }

    public ThrusterDto? Thruster { get; init; }

    /// <summary>The damage it takes before it breaks. Asked for only where a bot that carries it can be shot at.</summary>
    public long? Strength { get; init; }

    /// <summary>The story flag it waits for. Never on a tool, which waits with its purpose.</summary>
    public string? Unlock { get; init; }

    /// <summary>Optional, and only on a defense fitting: it hides its bot, and is no armour.</summary>
    public bool? Camouflage { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ToolDto
{
    public string? Purpose { get; init; }

    public long? CutsPerTick { get; init; }

    /// <summary>Optional: absent for a tool that is no weapon.</summary>
    public WeaponDto? Weapon { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ThrusterDto
{
    public long? Force { get; init; }

    public long? TurnTicks { get; init; }
}

/// <summary><c>catalog/computers.json</c>: the computers a vessel may have (micro-cores spec, Decision 2).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ComputersFile
{
    public IReadOnlyList<ComputerDto>? Computers { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ComputerDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public long? Capacity { get; init; }

    public long? PowerDraw { get; init; }

    public long? PowerPerCore { get; init; }

    public long? PerProgramStep { get; init; }

    public long? Simulation { get; init; }

    public long? Research { get; init; }

    public ComputerScanDto? Scan { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ComputerScanDto
{
    public long? WorkTicks { get; init; }

    /// <summary>Optional: the story flag the scan waits for, an id matching the catalog pattern.</summary>
    public string? Unlock { get; init; }
}

/// <summary><c>catalog/patterns.json</c>: what camouflage can pass for (camouflage spec, Decision 3).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PatternsFile
{
    public IReadOnlyList<PatternDto>? Patterns { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PatternDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Notes { get; init; }
}

/// <summary><c>catalog/purposes.json</c>: the work a tool does (bot equipment spec, Decision 1).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PurposesFile
{
    public IReadOnlyList<PurposeDto>? Purposes { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PurposeDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Letter { get; init; }

    public IReadOnlyList<string>? Targets { get; init; }

    public IReadOnlyList<BasicSetDto>? BasicSets { get; init; }

    /// <summary>The story flag this work waits for, with its tools and its programs.</summary>
    public string? Unlock { get; init; }

    public string? Notes { get; init; }
}

/// <summary>The basic set of one frame: the sockets it fills, and no others.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BasicSetDto
{
    public string? Frame { get; init; }

    public IReadOnlyList<SocketFittingDto>? Fittings { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SocketFittingDto
{
    public string? Socket { get; init; }

    public string? Fitting { get; init; }
}
