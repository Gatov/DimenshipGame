using System.Text.Json.Serialization;

namespace Dimenship.Core.Content.Json;

// The shapes the files on disk actually have: one record per file, one per row.
//
// Everything is nullable, including the numbers and the flags, because "absent" has to be a
// collectable error rather than a silent default. A facility that forgot its work rate must be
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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public long? HoldCapacity { get; init; }

    public bool? Bot { get; init; }

    public string? Unit { get; init; }

    /// <summary>Optional, false when absent: an item the player may not throw away by default.</summary>
    public bool? Ejectable { get; init; }

    /// <summary>Milli-kilograms a piece. Required on a counted item a factory consumes, refused on a weighed one.</summary>
    public long? PieceWeight { get; init; }

    /// <summary>Optional, false when absent: at most one item is Scrap.</summary>
    public bool? Scrap { get; init; }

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

    public long? EffortPerRun { get; init; }

    public long? EnergyPerRun { get; init; }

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

    public long? WorkRatePerTick { get; init; }

    public long? StandingPowerDraw { get; init; }

    public long? SwitchOverTicks { get; init; }

    public long? BufferPermille { get; init; }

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
    /// from this pad brings back from a sortie site, in milli-units.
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

/// <summary>The room programs a room may run (room programs spec, Decision 10). The first is every room's starting program.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgramsFile
{
    public IReadOnlyList<ProgramDto>? Programs { get; init; }

    public string? Notes { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgramDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public IReadOnlyList<ProgramStepDto>? Body { get; init; }
}

/// <summary>
/// One step, as authored: exactly one verb, <c>when</c> (with <c>do</c>), <c>if</c> (with
/// <c>then</c> and <c>else</c>) or <c>get</c>. One record with every field rather than a
/// polymorphic shape, so that a step naming two verbs, or a branch beside the wrong verb, reaches
/// the link phase and is refused there by path, rather than one of the two being dropped by a
/// discriminator that read only the first.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgramStepDto
{
    public string? When { get; init; }

    public IReadOnlyList<ProgramStepDto>? Do { get; init; }

    public string? If { get; init; }

    public IReadOnlyList<ProgramStepDto>? Then { get; init; }

    public IReadOnlyList<ProgramStepDto>? Else { get; init; }

    public string? Get { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StratumDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? Kind { get; init; }

    public IReadOnlyList<ItemAmountDto>? Requires { get; init; }

    public IReadOnlyList<ItemAmountDto>? Yields { get; init; }

    public long? TransitTicks { get; init; }

    public long? WorkTicks { get; init; }

    /// <summary>A sortie site's one sortie, authored instead of <see cref="WorkTicks"/>.</summary>
    public SortieDto? Sortie { get; init; }

    public long? EnergyCost { get; init; }

    public long? HazardPermille { get; init; }

    /// <summary>Required and positive on every site: the most bots one trip here may carry.</summary>
    public long? BotLimit { get; init; }

    /// <summary>Optional: the story flag this site waits for, an id matching the catalog pattern.</summary>
    public string? Unlock { get; init; }

    public string? Notes { get; init; }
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

/// <summary>
/// A task the campaign starts with. An absent <c>runs</c> is a standing order — produce for as
/// long as the inputs keep arriving. That is the meaning of the count being absent, so there is no
/// default to fall back to and none is invented.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ScenarioTaskDto
{
    public string? Schematic { get; init; }

    public int? Runs { get; init; }

    public string? Executor { get; init; }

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

/// <summary>One storage's opening stock in a scenario's <c>openingStock</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OpeningStockDto
{
    public string? Storage { get; init; }

    public IReadOnlyList<ItemAmountDto>? Initial { get; init; }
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
    /// own id, label, notes, intro, storyLocks, openingStock and unfinished; every vessel field is
    /// refused at link.
    /// </summary>
    public string? BasedOn { get; init; }

    public ScenarioIntroDto? Intro { get; init; }

    /// <summary>
    /// Optional, false when absent: whether the campaign's sites wait for their story flags. Allowed
    /// beside <c>basedOn</c>, as <c>intro</c> is, because it is the campaign's and not the vessel's.
    /// </summary>
    public bool? StoryLocks { get; init; }

    /// <summary>
    /// Optional: the opening stock, replacing every storage's <c>initial</c> whole. A storage it
    /// does not list opens empty. Allowed beside <c>basedOn</c>, because a campaign may share a
    /// vessel and not its hold (unfinished vessel spec, Decision 6).
    /// </summary>
    public IReadOnlyList<OpeningStockDto>? OpeningStock { get; init; }

    /// <summary>
    /// Optional: the slots this campaign opens as bare hull and what preparing them costs. Allowed
    /// beside <c>basedOn</c>, as <c>openingStock</c> is.
    /// </summary>
    public UnfinishedDto? Unfinished { get; init; }

    public long? EnergyCapacity { get; init; }

    public string? Hold { get; init; }

    public IReadOnlyList<ScenarioStorageDto>? Storages { get; init; }

    public IReadOnlyList<ScenarioFacilityDto>? Facilities { get; init; }

    public IReadOnlyList<ScenarioRouteDto>? Routes { get; init; }

    public PlacementDto? Power { get; init; }

    public IReadOnlyList<string>? Sinks { get; init; }

    public IReadOnlyList<string>? UnlockedSchematics { get; init; }

    public IReadOnlyList<ScenarioTaskDto>? InitialTasks { get; init; }

    public IReadOnlyList<ScenarioTransferDto>? InitialTransfers { get; init; }

    public string? Notes { get; init; }
}

/// <summary>One sortie of a sortie site: the load a bot carries home and the ticks a round trip takes.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SortieDto
{
    public long? Load { get; init; }

    public long? Ticks { get; init; }
}
