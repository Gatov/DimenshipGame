namespace Dimenship.Core.State;

/// <summary>
/// Identifier for a mission. Minted by <see cref="MissionLedger"/>, which saves its counter: a
/// ledger that restarts from zero after a load mints an id already in use, which is not a crash and
/// not visible until two entities that were never the same are indistinguishable.
/// </summary>
public readonly record struct MissionId(long Value)
{
    public override string ToString() =>
        Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Identifier for one bot, for as long as the campaign lasts (bots are individuals spec, Decision 1). Minted by
/// <see cref="BotRoster"/>, which saves its counter for the reason <see cref="MissionId"/> gives. It is not the bot's
/// serial, which counts within a kind and is what the bot's name is made from: two kinds share serials, and no two bots
/// share an id.
/// </summary>
public readonly record struct BotId(long Value)
{
    public override string ToString() =>
        Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <inheritdoc cref="MissionId"/>
public readonly record struct AlertId(long Value)
{
    public override string ToString() =>
        Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Identifier for a program definition — a shipped preset, or one a player authored. Authored ids
/// carry a <c>user:</c> prefix, which the catalog's id pattern cannot represent.
/// </summary>
public readonly record struct ProgramId(string Value)
{
    /// <summary>What marks an id as the player's: a colon no catalog id can hold.</summary>
    public const string WrittenPrefix = "user:";

    /// <summary>Whether the player wrote the program, so that it is looked up in the campaign and never in the catalog.</summary>
    public bool IsWritten => Value.StartsWith(WrittenPrefix, StringComparison.Ordinal);

    public override string ToString() => Value;
}

/// <summary>
/// Identifier for one installed copy of a program, with its own target and tuned parameters. A
/// definition, a rule within it and an installed copy are three different things to name: two
/// installations of one program on two facilities hold their own reservations, and clearing one
/// must not clear the other.
/// </summary>
public readonly record struct ProgramInstanceId(long Value)
{
    public override string ToString() =>
        Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Identifier for a rule within a program. Stable across an edit, because it is a dictionary key
/// in the save: an edit that re-minted them would silently clear every cooldown it touched.
/// </summary>
public readonly record struct RuleId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>How fast real time buys ticks. It scales nothing else.</summary>
public enum TimeFlow
{
    Paused,
    X1,
    X2,
    X4,
}

/// <summary>
/// Which generator a draw comes from.
/// <para>
/// <b>Members are append-only and never reordered: the index is the save format.</b> Inserting a
/// domain in the middle re-points every stream in every existing save at a different domain. New
/// domains go on the end, and a save shorter than this enum extends with fresh seeds.
/// </para>
/// </summary>
public enum RngDomain
{
    Mission,
    Hazard,
    Salvage,
    Analysis,
}

public enum AlertSeverity
{
    Info,
    Warning,
    Critical,
}

/// <summary>
/// What an alert is about. Declared minimally: the alert system is populated by the telemetry work,
/// and a code nothing raises is a code nobody can agree on the meaning of. Nothing raises any of
/// these today: the one alert the kernel raised, a plan waiting behind another, went with the plans
/// (room programs plan, Task 12), and a room now says why it waits on its own reading.
/// </summary>
public enum AlertCode
{
    ExecutorBlocked,
    EnergyStarved,
    StorageFull,
}

/// <summary>
/// What a mission is for: the GDD's MVP set, and combat (drone swarm spec, Decision 1), which is appended. A site declares its kind
/// (<c>strata.json</c>).
/// </summary>
public enum MissionKind
{
    Mining,
    Scavenging,
    Investigation,
    Combat,
}

/// <summary>
/// Where a mission stands: the publisher demo spec's Decision 13. A craft launched from a pad
/// prepares, flies out, works at the site, flies home, unloads (the bots into the pad's hangar and
/// the yield into the pad's hold), and is
/// delivered (<c>SimulationEngine.AdvanceExpeditions</c>). The first four phases are timed and end
/// on <see cref="Mission.ArrivesAtTick"/>; <see cref="Unloading"/> lasts until the cargo fits.
/// <para>
/// Each name means what it says. Plan 1, which built only a launch and a return, borrowed
/// <see cref="Outbound"/> for the whole round trip and <see cref="Inbound"/> for "due but no room";
/// a reader still holding those meanings would show a craft at the site as on its way there, and a
/// craft docked and waiting as still in flight. Saved by name, so appending is safe and inserting
/// is forbidden by the house rule: <see cref="Unloading"/> comes after <see cref="Lost"/> for that
/// reason, not because it comes last in a trip.
/// </para>
/// </summary>
public enum MissionPhase
{
    /// <summary>
    /// Charging and loading, for <c>SimulationEngine.LaunchPreparationTicks</c>. The bots have
    /// left the pad's hangar and are aboard the craft. The one phase the spec lets a launch be
    /// called back in, because nothing has left the pad yet.
    /// </summary>
    Preparing,

    /// <summary>The craft in transit to the site, for the site's transit ticks.</summary>
    Outbound,

    /// <summary>The bots at the site doing the job, for the site's work ticks; the longest phase.</summary>
    Working,

    /// <summary>The craft in transit home, for the site's transit ticks again: the trip is symmetric.</summary>
    Inbound,

    /// <summary>The cargo has landed: the bots in the pad's hangar and the yield in its hold.</summary>
    Delivered,

    /// <summary>
    /// Every bot that left the craft went down, so it came home with nothing (drone swarm spec, Decision 6): no cargo, and of the crew
    /// only who had stayed aboard. A finished state like <see cref="Delivered"/>, come to when the craft docks and not when the last bot falls.
    /// Never by a roll: a fight has none.
    /// </summary>
    Lost,

    /// <summary>
    /// Docked, with the cargo waiting to land whole: the bots in the pad's hangar and the yield in
    /// its hold, both or neither. A craft home with room passes through it within the tick it
    /// docks; one without room waits here, holding its room, until both have space for their part. Untimed, because it ends on room, not on a tick.
    /// </summary>
    Unloading,

    /// <summary>
    /// Called back while preparing: the bots went back into the pad's hangar and the craft never
    /// left. A finished state, kept in the ledger like <see cref="Delivered"/>, and not under way,
    /// so the pad is free to launch again and no room is held back for a return that will not
    /// come. Appended after <see cref="Unloading"/>, as the house rule for enums requires.
    /// </summary>
    Cancelled,
}

/// <summary>
/// Which phases are a mission under way. Beside the enum, and shared by the ledger's
/// <see cref="Mission.IsUnderWay"/> and the shell's pad projection, because two lists of the same
/// five phases would drift the day a phase is appended, and a pad would show a craft as finished
/// that the kernel still holds a room for.
/// </summary>
public static class MissionPhases
{
    /// <summary>Launched and not yet landed: <see cref="MissionPhase.Preparing"/> through <see cref="MissionPhase.Unloading"/>.</summary>
    public static bool IsUnderWay(MissionPhase phase) => phase is MissionPhase.Preparing or MissionPhase.Outbound
        or MissionPhase.Working or MissionPhase.Inbound or MissionPhase.Unloading;

    /// <summary>
    /// The craft has been at its site: <see cref="MissionPhase.Working"/> and every phase after it that a craft which got
    /// there comes to. It is when a rock field is seen (seeded rock field spec, Decision 9), asked by the snapshot, which
    /// withholds the field until then, and by the scene, which draws no rock before it even in a replay whose run is
    /// known. A cancelled trip never left the pad, so it is never true of one.
    /// </summary>
    public static bool HasArrived(MissionPhase phase) => phase is MissionPhase.Working or MissionPhase.Inbound || HasDocked(phase);

    /// <summary>The craft is back at its pad, unloading or done with the trip. It is when <see cref="Mission.ArrivesAtTick"/> is the tick it came home.</summary>
    public static bool HasDocked(MissionPhase phase) => phase == MissionPhase.Unloading || IsHome(phase);

    /// <summary>
    /// The trip was flown to its end and its craft is home, with its crew or without: <see cref="MissionPhase.Delivered"/> or
    /// <see cref="MissionPhase.Lost"/>. It is when a trip has a report, a log and a replay to show, asked by every view of one: a view that
    /// asked for a delivery would have nothing to say of the trip the player most wants explained.
    /// </summary>
    public static bool IsHome(MissionPhase phase) => phase is MissionPhase.Delivered or MissionPhase.Lost;
}
