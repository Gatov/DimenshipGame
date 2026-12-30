using Dimenship.Core.Content;

namespace Dimenship.Core.Trips;

/// <summary>What a line of a field trip's report is about (seeded rock field spec, Decision 8).</summary>
public enum RunNoteKind
{
    NeverLeft,
    HeldCargo,
    Short,
    HoldFull,
    WorkLimit,
    KeptAtCraft,
    NeverMatched,
    NoRockMatched,

    /// <summary>Bots that had each cut some of a rock were at it as it ran out, and one of them left with room to spare.</summary>
    Split,

    /// <summary>A bot came to a rock another had cut out while it flew, or took the last of as it began.</summary>
    FoundGone,

    /// <summary>
    /// A bot whose build cannot work a field, so that no program could have sent it out (bot equipment spec, Decision 6).
    /// </summary>
    StayedAboard,

    /// <summary>The last of a bot's armour is broken (drone swarm spec, Decision 4).</summary>
    ArmourLost,

    /// <summary>One other fitting of a bot is broken, and it still flies.</summary>
    PartBroken,

    /// <summary>A bot is down, by the fitting whose breaking felled it, which has no line of its own beside this one.</summary>
    BotDown,

    /// <summary>A drone is down, by the bot whose shot used it up.</summary>
    DroneDown,

    /// <summary>
    /// What this trip broke of one bot, one that went down included, each kind of part named once. What was broken as it left is not
    /// here: the trip that broke it told of it.
    /// </summary>
    CameHomeBroken,

    /// <summary>The whole crew is down, and the craft came home alone (Decision 6).</summary>
    EveryBotDown,

    /// <summary>The same of a crew some of which never left, and came home.</summary>
    EveryBotOutDown,

    /// <summary>
    /// <see cref="NoRockMatched"/> where a swarm flies. What the bot was after may have been a drone or scrap, and where it waited
    /// may be no rock.
    /// </summary>
    NothingMatched,

    /// <summary><see cref="NeverMatched"/> where a swarm flies.</summary>
    NeverMatchedAnything,

    /// <summary>A bot aboard whose tactic was retreat before it ever left, so that its program is off for the trip (fighter programs spec, Decision 18).</summary>
    KeptByRetreat,

    /// <summary>A bot that never left because its program let go of every target it picked, in the run that picked it (Decision 22).</summary>
    DroppedEveryTarget,
}

/// <summary>What the bot of one bay took of a rock it split with others, in milli-units, in the cut that ended it.</summary>
public readonly record struct BotShare(int Bay, long Amount);

/// <summary>
/// One line of a field trip's report: what a program made a bot do that the player may want to change, or why the trip
/// ended. Bays and rocks are numbered from 1; a number a note does not use is 0. <see cref="Untargeted"/> is a short
/// trip's rocks no bot ever targeted and <see cref="Shares"/> a split rock's shares in bay order, and each is null on
/// any other note. A split's <see cref="Bay"/> is the first of its bays, which is where it stands in the report.
/// <see cref="Lack"/> is why a bot stayed aboard, and <see cref="Reading"/> what it could do as it flew: one lack is told in
/// two ways (<see cref="Presentation.BotLackText"/>), and a report that looked the bot up would tell of what it is fitted with now. A
/// report is worked out again with its run and never saved.
/// <para>
/// <see cref="Drone"/> is the number of the drone a line is about, and <see cref="Parts"/> what is broken of a bot, by what
/// each part was to it and in the order it broke: one for a break, all of them for a bot that came home so. A wait's
/// <see cref="Rock"/> is <see cref="BotLeg.OpenSpace"/> where it was at none.
/// </para>
/// <para>
/// <see cref="At"/> is the tick of the work the line is about, from 0 (trip simulation spec, Decision 14): a wait's
/// first tick, the first tick a bot stood loaded, the tick a rock was found gone, the tick after the last cut of a
/// rock that was split, and the tick after the shot that broke or felled something. A line about the whole trip has none: why a bot never left, a short trip, the full hold, the
/// work limit. It is the tick the report is already ordered by, kept and not dropped, so a screen can lead from a line
/// to its moment without working the trip out a second time and disagreeing with it. It is part of a note's equality,
/// so two equal runs have every line at the same moment, and <see cref="Presentation.RunNoteText"/> never reads it: the report's words say
/// how long and where, and when is the lane's to show.
/// </para>
/// </summary>
public sealed record RunNote(
    RunNoteKind Kind, int Bay = 0, int Rock = 0, int OtherBay = 0, long Ticks = 0, long Amount = 0,
    IReadOnlyList<int>? Untargeted = null, IReadOnlyList<BotShare>? Shares = null, BotLack Lack = BotLack.None, BotReading? Reading = null,
    long? At = null, int Drone = 0, IReadOnlyList<PartKind>? Parts = null)
{
    /// <summary>A stretch a bot stood with a target asked for and nothing to answer it, in a field of any sort.</summary>
    public bool IsWait => Kind is RunNoteKind.NoRockMatched or RunNoteKind.NothingMatched;

    /// <summary>A bot that never left because nothing ever answered its target: one wait as long as the trip.</summary>
    public bool IsWaitThroughout => Kind is RunNoteKind.NeverMatched or RunNoteKind.NeverMatchedAnything;

    /// <summary>Equal when every number is equal and the rocks and shares listed are the same, so two runs compare.</summary>
    public bool Equals(RunNote? other) =>
        other is not null && Kind == other.Kind && Bay == other.Bay && Rock == other.Rock && OtherBay == other.OtherBay
        && Ticks == other.Ticks && Amount == other.Amount && Lack == other.Lack && Reading == other.Reading && At == other.At
        && Drone == other.Drone && (Parts ?? Array.Empty<PartKind>()).SequenceEqual(other.Parts ?? Array.Empty<PartKind>())
        && (Untargeted ?? Array.Empty<int>()).SequenceEqual(other.Untargeted ?? Array.Empty<int>())
        && (Shares ?? Array.Empty<BotShare>()).SequenceEqual(other.Shares ?? Array.Empty<BotShare>());

    public override int GetHashCode() => HashCode.Combine(Kind, Bay, Rock, OtherBay, Ticks, Amount, Lack, At);
}
