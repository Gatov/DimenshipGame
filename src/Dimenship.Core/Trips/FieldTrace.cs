using Dimenship.Core.Content;
using Dimenship.Core.Programs;

namespace Dimenship.Core.Trips;

/// <summary>
/// Why a bot of a field trip is told what it is told (trip simulation spec, Decision 16): the branch of the trip's own
/// deciding that the bot left by. Appended to, never reordered, as every enum a table is keyed by.
/// </summary>
public enum TraceCause
{
    /// <summary>A <c>target</c> action chose a target this cycle: a rock, a drone or scrap, as the action names the kind.</summary>
    Picked,

    /// <summary>No target, and a <c>target</c> action was reached that nothing of its kind answered.</summary>
    FoundNothing,

    /// <summary>A target held from an earlier cycle, which no action of this one changed.</summary>
    Kept,

    /// <summary>A <c>return to craft</c> set the bot going home, and no pick below it overwrote that.</summary>
    Returned,

    /// <summary>No target, and the run reached no <c>target</c> action at all.</summary>
    NoTargetLine,

    /// <summary>The craft has recalled its bots, and no program is run.</summary>
    Recalled,

    /// <summary>The bot lacks what a field takes and never runs its program.</summary>
    CannotWork,

    /// <summary>The bot is down, and no program is run for it again (drone swarm spec, Decision 5).</summary>
    Down,

    /// <summary>
    /// The tactic is retreat and the bot has no target. One that has a target is <see cref="Picked"/> or <see cref="Kept"/> as ever, with
    /// <see cref="TraceEntry.Flown"/> to say that it retreats, so that a retreat called off still knows what picked it.
    /// </summary>
    Retreated,

    /// <summary>The bot is aboard after a retreat, or said retreat there, and its program is off to the end (fighter programs spec, Decision 18).</summary>
    SwitchedOff,
}

/// <summary>Which of the ends of a trip's work recalled the bots. Appended to, never reordered.</summary>
public enum RecallCause
{
    /// <summary>What is landed and carried fills the craft's hold.</summary>
    HoldFull,

    /// <summary>
    /// No rock has anything left. Where there was a swarm, none of it flies either, and no scrap is left or nobody who still flies could
    /// carry what is.
    /// </summary>
    Cleared,

    /// <summary>The site's work limit is reached.</summary>
    WorkLimit,

    /// <summary>Every bot that left the craft is down (drone swarm spec, Decision 6). It speaks to those still aboard, which stay there.</summary>
    AllDown,
}

/// <summary>
/// A target a <c>drop target</c> let go (fighter programs spec, Decision 22): what it was, by its kind and number, and the
/// <see cref="ProgramPath"/> of the action.
/// </summary>
public sealed record DroppedTarget(TargetKindId Kind, int Number, string By);

/// <summary>
/// One change in what a bot is told to do, or in why (trip simulation spec, Decision 16). <paramref name="At"/> is the
/// tick of the work, from 0, on which the decision was first made; it stands until the bot's next entry.
/// <para>
/// <paramref name="Rock"/> is the target's number, for a pick and a target kept: a rock's, a drone's, or that
/// of the drone whose scrap it is, as the action named the kind. <paramref name="Action"/> is the
/// <see cref="ProgramPath"/> of the action that set the course, for a pick, a pick that found nothing and a return: a
/// path and not the step, because two steps of one program may be equal and the reader has to find the very line.
/// <paramref name="Weighed"/> is the pick's working, for a pick and one that found nothing, and null where the target
/// is of a kind the field has none of, since nothing was weighed. <paramref name="PickedAt"/> is the tick of the entry
/// that chose a kept target, so the reader finds its action and its weighing there and neither is written twice.
/// <paramref name="Recall"/> is which recall, and <paramref name="Lack"/> what a bot that cannot work lacks.
/// </para>
/// <para>
/// <paramref name="Flown"/> is the tactic in force where one is flown, at an enemy or in a retreat, and null anywhere else.
/// <paramref name="FlownBy"/> is the action that set it, or null where the run reached none and the bot flies head on. The two stand beside
/// the cause and are no cause of their own, since one entry has to answer both why this target and why this way.
/// </para>
/// <para>
/// <paramref name="Dropped"/> is the target let go before the pick this entry is, or the last one let go of a bot that has had none since. It
/// stands beside the cause for the same reason: that a drone was picked says nothing of why the one before it was not kept.
/// </para>
/// <para>
/// A weighing holds lists, so two entries alike in every word are not equal as records; whether a decision is the same
/// one made again is the recorder's to say, by what was chosen and what refused each rock.
/// </para>
/// </summary>
public sealed record TraceEntry(
    long At, TraceCause Cause, int? Rock = null, string? Action = null, Weighing? Weighed = null,
    long? PickedAt = null, RecallCause? Recall = null, BotLack Lack = BotLack.None, Maneuver? Flown = null, string? FlownBy = null,
    DroppedTarget? Dropped = null);

/// <summary>
/// One trip with, for every bot, each change in what it was told to do and why (trip simulation spec, Decision 16).
/// <para>
/// It is made by flying the trip again with a recorder in the very code that decides, <see cref="FieldTrip"/>, each
/// branch of which writes its own cause. The alternative, a reader that takes a finished run and a program and works out
/// which rule must have fired, is a second copy of the rules a trip is flown by, and the day the two differ a replay
/// names a rule that did not act. <see cref="Run"/> is the run flown while tracing, so whoever shows a trace beside a
/// run from elsewhere can hold the two to each other and show nothing where they differ.
/// </para>
/// <para>
/// It is not part of <see cref="FieldRun"/>, the snapshot or a save: a run is asked for every tick a mission is read,
/// and a trace only while somebody looks at one trip's reasons.
/// </para>
/// </summary>
public sealed class FieldTrace
{
    private FieldTrace(FieldRun run, IReadOnlyList<IReadOnlyList<TraceEntry>> bots)
    {
        Run = run;
        Bots = bots;
    }

    /// <summary>The run flown while tracing: what <see cref="FieldRun.Of(StratumDefinition, FacilityArchetype?, IReadOnlyList{CrewMember}, ContentCatalog, ulong)"/> answers for the same trip.</summary>
    public FieldRun Run { get; }

    /// <summary>
    /// Each bot's entries in the order they were made, by its place in the crew as <see cref="FieldRun.Bots"/> is and not
    /// by its bay. Every bot decides on the first tick, so each list begins at tick 0. An entry may stand at the run's
    /// <see cref="FieldRun.WorkTicks"/>, the tick the trip is found to have ended, which is no tick of the work.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<TraceEntry>> Bots { get; }

    /// <summary>The trace of the trip <see cref="FieldRun.Of(StratumDefinition, FacilityArchetype?, IReadOnlyList{CrewMember}, ContentCatalog, ulong)"/> flies.</summary>
    public static FieldTrace Of(
        StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed)
    {
        var recorder = new TraceRecorder();
        return new FieldTrace(FieldRun.Of(site, dock, crew, catalog, seed, recorder), recorder.Bots);
    }

    /// <summary>The trace of the trip <see cref="FieldRun.Of(FieldRules, IReadOnlyList{FieldRock}, Simulation.ItemId, long, IReadOnlyList{CrewMember}, ContentCatalog, IReadOnlyList{FieldPoint})"/> flies. A crew of nobody has no bots.</summary>
    public static FieldTrace Of(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, Simulation.ItemId item, long hold, IReadOnlyList<CrewMember> crew, ContentCatalog catalog,
        IReadOnlyList<FieldPoint>? drones = null)
    {
        var recorder = new TraceRecorder();
        return new FieldTrace(FieldRun.Of(rules, rocks, item, hold, crew, catalog, drones, recorder), recorder.Bots);
    }

    /// <summary>
    /// The entry in force for a bot at a tick of the work: the latest made at or before it. The tick a decision is made
    /// answers that decision, and every tick after the last answers the last. <paramref name="bot"/> is its place in
    /// <see cref="Bots"/>, from 0.
    /// </summary>
    public TraceEntry At(int bot, long tick)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bot);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(bot, Bots.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(tick);
        var entries = Bots[bot];
        var low = 0;
        var high = entries.Count - 1;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (entries[middle].At <= tick)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return entries[low];
    }
}

/// <summary>
/// What <see cref="FieldTrip"/> writes its causes into while a trace is asked for. It keeps a decision only when it
/// differs from the bot's last, so a bot that waits forty ticks has one entry and not forty.
/// <para>
/// Two decisions are the same when they have the same cause, target, action, pick, recall, lack, tactic and action that set
/// it, and dropped target, and their weighings chose the same target and refused each candidate by the same stage. A candidate's distance and load are not compared: they
/// move every tick a flier flies or a bot cuts, and comparing them would make every tick of a wait an entry of its own.
/// </para>
/// </summary>
internal sealed class TraceRecorder
{
    private List<TraceEntry>[] _bots = Array.Empty<List<TraceEntry>>();

    public IReadOnlyList<IReadOnlyList<TraceEntry>> Bots => _bots;

    /// <summary>A trip of this many bots begins.</summary>
    public void Begin(int bots) => _bots = Enumerable.Range(0, bots).Select(_ => new List<TraceEntry>()).ToArray();

    /// <summary>Keeps the entry unless it is the bot's last decision made again.</summary>
    public void Record(int bot, TraceEntry entry)
    {
        var entries = _bots[bot];
        if (entries.Count == 0 || !Same(entries[^1], entry))
        {
            entries.Add(entry);
        }
    }

    /// <summary>
    /// A bot keeps the target it has, <paramref name="rock"/>. The pick it names is found here and not carried by the
    /// trip: a target is set by a pick and by nothing else, and every decision since has kept it, so the bot's last
    /// entry is that pick or a keeping of it, and the tick named is always an entry that is here. Anything else last
    /// is a target nobody picked, which is refused, since its rows would be another decision's.
    /// </summary>
    public void Keep(int bot, long tick, int rock, Maneuver? flown, string? flownBy)
    {
        var last = _bots[bot][^1];
        var pickedAt = last.Cause switch
        {
            TraceCause.Picked => last.At,
            TraceCause.Kept => last.PickedAt!.Value,
            _ => throw new InvalidOperationException($"A target kept at tick {tick} after {last.Cause}, which chose none."),
        };
        Record(bot, new TraceEntry(tick, TraceCause.Kept, rock, PickedAt: pickedAt, Flown: flown, FlownBy: flownBy));
    }

    private static bool Same(TraceEntry a, TraceEntry b) =>
        a.Cause == b.Cause && a.Rock == b.Rock && a.Action == b.Action && a.PickedAt == b.PickedAt && a.Recall == b.Recall
        && a.Lack == b.Lack && a.Flown == b.Flown && a.FlownBy == b.FlownBy && a.Dropped == b.Dropped && Same(a.Weighed, b.Weighed);

    private static bool Same(Weighing? a, Weighing? b)
    {
        if (a is null || b is null)
        {
            return a is null && b is null;
        }

        if (a.Chosen != b.Chosen || a.Candidates.Count != b.Candidates.Count)
        {
            return false;
        }

        for (var i = 0; i < a.Candidates.Count; i++)
        {
            if (a.Candidates[i].Number != b.Candidates[i].Number || a.Candidates[i].RefusedBy != b.Candidates[i].RefusedBy)
            {
                return false;
            }
        }

        return true;
    }
}
