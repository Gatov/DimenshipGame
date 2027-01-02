using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// A kind of item. <paramref name="HoldCapacity"/> is how much of it a full-sized storage holds;
/// a smaller storage holds a permille fraction of that.
/// <para>
/// <paramref name="Bot"/> marks the bot tier: what a Launch Pad's hangar holds and a mission crews
/// from, and what the main hold does not take. It is required in <c>items.json</c>, because a default
/// of false would let an author who forgot it leave a new bot sitting in the hold where no launch
/// could find it. A bot is never a construction unit, never a site's yield and in no schematic: it is
/// built from its frame and fittings. It is the one tier storage may not hold: the workpiece tier, intermediates kept out
/// of storage between the stages of the bulkhead chain, was removed with that chain's hardening step
/// (room programs spec, Decision 8), so "always from storage" has no other exception.
/// </para>
/// <para>
/// <paramref name="Unit"/> is what the item is measured in, and how a quantity of it is written
/// (<see cref="ItemQuantity"/>). Every quantity stays in milli-units whatever the unit,
/// so a count of bots and a mass of ore are the same arithmetic. It is required in <c>items.json</c>
/// for the same reason as <paramref name="Bot"/>: a default would write a new item in a unit nobody
/// chose, and a bot would read as <c>1 kg</c> until someone noticed.
/// </para>
/// <para>
/// No item says whether it may be thrown out: anything in the main storage may be (the owner,
/// 2026-12-17). An <c>Ejectable</c> mark limited it to the raw materials, and a storage full of made
/// goods then left the player no way out (random play's finding 7).
/// </para>
/// <para>
/// <paramref name="PieceWeight"/> is what one piece of a counted item weighs, in milli-kilograms
/// (room programs spec, Decision 9). A cancelled factory run becomes Scrap weighing its inputs, so
/// every counted item a factory consumes must say what a piece weighs, and the loader refuses one
/// that does not; a weighed item may not carry one, because a kilogram already weighs a kilogram.
/// </para>
/// <para>
/// <paramref name="Frame"/> is what a bot is built on (bot equipment spec, Decision 1), set exactly on a bot, so
/// <paramref name="Bot"/> and it never disagree. Nothing here says what a bot is <b>for</b>: that is its tool's
/// (<see cref="PurposeDefinition"/>), and a word for it on the item would be a rule that asks the frame.
/// </para>
/// </summary>
public sealed record ItemDefinition(
    ItemId Id, string Label, long HoldCapacity, ItemUnit Unit, bool Bot = false, long? PieceWeight = null,
    FrameDefinition? Frame = null)
{
    /// <summary>
    /// The label in a sentence, <c>a Hauler</c>, or <c>an</c> before a vowel, and <paramref name="capital"/> where it opens
    /// one. Here so that no two refusals choose the article by rules of their own.
    /// </summary>
    internal string WithArticle(bool capital = false) =>
        $"{(capital ? "A" : "a")}{("aeiouAEIOU".Contains(Label[0]) ? "n" : "")} {Label}";

    /// <summary>
    /// What <paramref name="quantity"/> milli-units of the item weigh, in milli-kilograms: the quantity
    /// itself for a weighed item, and the pieces times <see cref="PieceWeight"/> for a counted one,
    /// rounded down. Throws for a counted item with no piece weight, which the loader allows only
    /// where no factory consumes it, so a caller weighing one is weighing something no run can scrap.
    /// </summary>
    public long WeightOf(long quantity) => Unit switch
    {
        ItemUnit.Kilogram => quantity,
        _ => PieceWeight is { } piece
            ? quantity * piece / 1_000
            : throw new InvalidOperationException(
                $"'{Id}' is counted and has no piece weight, so it cannot be weighed."),
    };
}

/// <summary>
/// What an item is measured in. <see cref="Kilogram"/> is a material, weighed; <see cref="Count"/> is
/// a thing that comes in pieces, such as a bot or a construction unit. Appended to, never reordered.
/// </summary>
public enum ItemUnit
{
    Kilogram,
    Count,
}

/// <summary>
/// Something that draws power and does nothing else, such as the stabilization field. It owns no
/// queue and executes no schematic, so forcing it through <see cref="FacilityType"/> would be a
/// fiction — and it has no dynamic half, so it gets no instance type either. A vessel holds the
/// ids of the sinks it has, and the draw is read from here.
/// </summary>
public sealed record PowerSinkDefinition(PowerSinkId Id, string Label, long PowerDraw);

/// <summary>
/// What a class of production facility is, before one is built and named.
/// <para>
/// <see cref="Commandable"/> is false for a passive source. The GDD says three times that the
/// Emergency Dust Collector is not an automation node and cannot be disabled by player
/// programs, and without a flag it becomes commandable by construction the moment programs are
/// installable — not because anyone decided it should be, but because it is a facility in a list
/// of facilities. That failure is one extra row in a target picker, which is the kind that gets
/// noticed late. A rule the loader enforces fails loudly instead.
/// </para>
/// <para>
/// <see cref="ConstructionUnit"/> names the item that commissions an unbuilt slot. Null means the
/// facility is never commissioned this way (already built, or not a buildable slot). Local storage
/// stands in for an upgrade socket until sockets exist: when one whole unit (1000 milli-units)
/// arrives, commissioning consumes it and sets <c>Built</c>.
/// </para>
/// <para>
/// <see cref="Purpose"/> is one player-facing sentence: what this machine is for. It is the
/// inspector's PURPOSE row and the construction preview's capability-gained line, both reading the
/// same field so they cannot disagree. Nothing derives it — deriving four sentences from
/// <see cref="Type"/> in the shell would make a fifth facility type a code change instead of a
/// content edit, and reusing the JSON <c>notes</c> field would turn the content author's margin
/// into a user-visible string nobody reviewed for that purpose. It is required for the same reason
/// every other archetype field is: a missing sentence must be a collected loader error, not a blank
/// row the player is left to wonder about.
/// </para>
/// <para>
/// <see cref="Run"/> is how long a run of this machine takes and what it delivers in one, and null on a mission dock, which
/// makes nothing (batch size spec, Decision 1). The loader requires it elsewhere and refuses it on a dock.
/// </para>
/// <para>
/// <see cref="CraftHold"/> is a mission dock's, and only a dock's: the most its craft brings back
/// from a rock field, in milli-units (the mining bot programs spec: a trip stops when it is full). It is the pad's rather than the
/// site's because the craft is the pad's, as its preparation time is. The loader requires it on a
/// dock and refuses it elsewhere; a test-built dock may leave it null, which
/// <see cref="Trips.SiteWork"/> reads as uncapped.
/// </para>
/// <para>
/// <see cref="CraftBays"/> is a mission dock's as well: how many bays its craft has, each holding one
/// bot (launch holoscreen step B). It is the pad's and not the site's for the craft's own reason, and
/// beside the site's <see cref="StratumDefinition.BotLimit"/> it bounds how many bots one trip may
/// carry: the least of the two. The loader requires it, positive, on a dock and refuses it elsewhere,
/// so a trip's crew is never bounded by a number nobody authored. A test-built dock may leave it
/// null, which <see cref="BaysOf"/> reads as one bay.
/// </para>
/// </summary>
public sealed record FacilityArchetype(
    FacilityArchetypeId Id,
    string Label,
    FacilityType Type,
    MachineRun? Run,
    long StandingPowerDraw,
    long SwitchOverTicks,
    long BufferPermille,
    bool Commandable,
    ItemId? ConstructionUnit,
    string Purpose,
    long? CraftHold = null,
    int? CraftBays = null)
{
    /// <summary>
    /// The thousandths of a micro-core the facility uses from the moment it is built (micro-cores spec, Decision 2). The loader
    /// requires both shares; they are init properties because a vessel with no computer reads neither, and a machine built in a
    /// test would otherwise have to name them.
    /// </summary>
    public long CoresStanding { get; init; }

    /// <summary>
    /// What it uses beside that while it works. Zero on a mission dock, which is never working, and above zero on every other
    /// type, so that no share is authored that nothing would read, and none that works uses nothing by an oversight.
    /// </summary>
    public long CoresWorking { get; init; }

    /// <summary>
    /// How many bays the craft of <paramref name="dock"/> has, and one where it never authored any or the catalog has lost it.
    /// Asked by the launch, the load and the launch screen alike, so none of them takes a bay that another says is past the craft.
    /// </summary>
    public static int BaysOf(FacilityArchetype? dock) => Math.Max(1, dock?.CraftBays ?? 1);

    /// <summary>
    /// Whether a facility of this kind is a room: a factory or a reactor that takes commands, and so runs a program over orders and
    /// needs. A pad runs no recipe and the extractor takes no order, so neither is one. Placing an order, running the rooms, the
    /// snapshot and the save all ask this one question.
    /// </summary>
    internal bool IsRoom() => Commandable && Type is FacilityType.Factory or FacilityType.MatterReactor;

    /// <summary>Whether it is a room that does this type of work, which is what a job asks of the facility it is given to.</summary>
    internal bool IsRoomFor(FacilityType work) => IsRoom() && Type == work;
}

/// <summary>
/// What a class of transport line is. It has no configuration and so no switch-over: a line is
/// built between two places and carries whatever is handed to it.
/// </summary>
public sealed record TransportArchetype(
    TransportArchetypeId Id,
    string Label,
    long ThroughputPerTick,
    long StandingPowerDraw);

/// <summary>
/// What a class of storage is. Storages get an archetype for the same reason facilities do:
/// capacity is a property of the kind of hold, not of the save. Opening stock is not here — that
/// is a campaign's starting position, and it rides on the scenario placement.
/// </summary>
public sealed record StorageArchetype(
    StorageArchetypeId Id,
    string Label,
    long CapacityPermille)
{
    /// <summary>A storage that holds every item's full hold capacity.</summary>
    public const long FullHold = 1000;

    /// <summary>
    /// A full storage, in the units its occupancy is measured in. A storage is one volume that
    /// every item competes for: an item's capacity says how much of that item alone would fill
    /// it, so a milli-unit of that item occupies one <paramref name="FullVolume"/>-th of the
    /// storage divided by that capacity, and the shares add up.
    /// <para>
    /// A billion rather than <see cref="FullHold"/>'s thousand because every share is floored.
    /// At permille a seven-item hold could hide most of a percent of itself in rounding, and a
    /// percent of the shipped vessel's hold is fifty thousand milli-units of Matter Mix. At a
    /// billion the loss is below one part in a hundred million even when every item is held.
    /// </para>
    /// </summary>
    public const long FullVolume = 1_000_000_000;

    /// <summary>
    /// How much of <paramref name="item"/> a storage of this class would hold if it held nothing else. The engine and whoever
    /// checks opening stock ask it alike, or a world could open with more in a storage than the engine says fits.
    /// </summary>
    public long CapacityOf(ItemDefinition item) => item.HoldCapacity * CapacityPermille / FullHold;
}

/// <summary>
/// What a class of reactor is. Declared here with its schema and shipped empty: energy is still a
/// constant of the scenario, and the fuel-burning power core that gives this record content is
/// separate work. A catalog field with no file is a field the loader cannot load, which is why the
/// file exists before it has rows.
/// </summary>
public sealed record ReactorArchetype(
    ReactorArchetypeId Id,
    string Label,
    ItemId Fuel,
    long FuelPerTick,
    long EnergyPerFuel,
    long CapacityCeiling);

/// <summary>
/// A mission target stratum: where an expedition goes, which bots it takes, and what it brings
/// back. The publisher demo's expeditions read it (<c>SimulationEngine.Launch</c>): a launch takes the bots it
/// names out of the pad's hangar, and the return puts them back in the hangar and <see cref="Yields"/> in the pad's hold.
/// <para>
/// <see cref="Purpose"/> is what the tool of every bot sent there must be for (bot equipment spec, Decision 4), of whatever
/// frame, or null for a site that takes no bot. A site that named a frame would turn away a bot that could do its work and
/// take one that could not. How many go is <see cref="BotLimit"/>'s.
/// </para>
/// Nothing during a trip is left to chance (the game
/// design review's P6): a timed site is a pure function of what was sent, and a rock field's trip of that and the field's
/// seed, drawn once at the launch, so no reload changes what comes home.
/// <para>
/// A trip has two times the site authors. <see cref="TransitTicks"/> is <b>one leg</b>, flown out
/// and flown home, so the craft is on the way for twice that; <see cref="WorkTicks"/> is the time at
/// the site, in between. Splitting them is what lets a view show a craft arriving, working and
/// leaving, where a single span could only be a bar filling. Work is the longest phase of a trip by
/// design, not by rule: the loader requires both to be positive and compares nothing, so a site
/// that is mostly flying is a content decision and not an error. Preparation is not authored here:
/// it is the pad's, the same for every site, because a craft is readied at the dock before it knows
/// where it is going.
/// </para>
/// <para>
/// <see cref="EnergyCost"/> and <see cref="HazardPermille"/> are <b>deliberately unread</b>.
/// Hazard would be a per-attempt roll, which P6 forbids, and the energy model has no stored energy
/// for a launch to spend: capacity is drawn per tick, so a one-off cost has nothing to come out of.
/// Both stay in the schema so a site authored now does not need a migration when either is read.
/// </para>
/// <para>
/// <see cref="Kind"/> is required rather than defaulted: a site with no kind would read as mining
/// in every view that branches on it, and an investigation silently shown as a dig is the kind of
/// wrong a demo cannot recover from on stage.
/// </para>
/// <para>
/// <see cref="BotLimit"/> is the most bots one trip to this site may carry, and it is required and
/// positive on every site, one that takes no bot included. Beside the pad's
/// <see cref="FacilityArchetype.CraftBays"/> it bounds a trip's crew: the least of the two. It is the
/// site's because a site decides how many hands it can use (the archive's one evidence fragment gains
/// nothing from a second bot), and it is never defaulted, because a default of one would hide a site
/// whose author forgot to say.
/// </para>
/// <para>
/// A site authors its work one of two ways, and exactly one. A <b>timed</b> site authors
/// <see cref="WorkTicks"/>. A <b>rock field</b> authors <see cref="Field"/> instead, the rules each trip's rocks are grown
/// by from its seed (seeded rock field spec): its crew fly the programs they launched with among them until the craft's
/// hold is full, and the work is as long as that takes, which <see cref="Trips.FieldRun"/> works out. <see cref="WorkTicks"/> is null exactly when <see cref="Field"/>
/// is set, and it is nullable on purpose: a reader that took it as the work would be wrong for every field, so every
/// reader goes through <see cref="Trips.SiteWork"/> instead, which the compiler insists on. A field trip was once authored as
/// sorties, even rounds of equal loads; the run replaced them.
/// </para>
/// <para>
/// <see cref="Unlock"/> is the story flag a site waits for, or null for a site that is always open
/// (launch holoscreen spec, step C). It is content and not state, a flag id matching the catalog
/// pattern: whether the flag has been recorded is the world's, and whether a campaign honours the
/// lock at all is the scenario's <see cref="Scenario.StoryLocks"/>, so Sandbox can share this
/// catalog and still open every site. <see cref="StoryLock"/> is the one question over the three.
/// It is optional, unlike <see cref="BotLimit"/>, because "no lock" is the honest default: a site
/// that forgot to say it waits is open, which is what every site was before locks existed.
/// </para>
/// <para>
/// <see cref="Disguise"/> is what a bot has to pass for here, or null where nobody looks (camouflage spec, Decision 3). Only a timed
/// site has one: at a field a bot works in the open. Its bot wears it without being told, so no launch can carry the wrong one.
/// </para>
/// <para>
/// <see cref="HasGravity"/> is whether a bot has to hold itself up here, which takes a thruster that hovers
/// (<see cref="ThrusterPart.Hovers"/>; frame sizes spec, Decision 8). Only a timed site has it: a field's bots are flown as in the void,
/// and one that said otherwise would promise a weight nothing in its sums knows of.
/// </para>
/// <para>
/// <see cref="Scan"/> is there on a site that has to be found before a launch may go to it, and null on one that is always there
/// (<see cref="ContentCatalog.SitesToFind"/>).
/// </para>
/// </summary>
public sealed record StratumDefinition(
    StratumId Id,
    string Label,
    MissionKind Kind,
    PurposeId? Purpose,
    IReadOnlyList<ItemAmount> Yields,
    long TransitTicks,
    long? WorkTicks,
    long EnergyCost,
    long HazardPermille,
    int BotLimit,
    string? Unlock = null,
    FieldRules? Field = null,
    PatternId? Disguise = null,
    SiteScan? Scan = null,
    bool HasGravity = false)
{
    /// <summary>
    /// The yields a trip goes there for. A site of a swarm and no rocks names an item and yields 0 of it, since a run has to
    /// name one, so whoever asks where an item is to be had asks this: by <see cref="Yields"/> alone a fighter is a miner. The scrap a
    /// won fight lands is not in it. What a trip did land is its run's to say, and the most one could, <see cref="Trips.FieldRun.MostLanded"/>'s.
    /// </summary>
    public IEnumerable<ItemAmount> Brings => Yields.Where(y => y.Quantity > 0);
}
