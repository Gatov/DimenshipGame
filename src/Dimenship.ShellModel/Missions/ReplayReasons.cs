using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Trips;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Why each bot of a replay is doing what it is doing, at any tick of the work (trip simulation spec, Decisions 16 and
/// 17): one sentence, <c>HM-K8 · WAITING AT ROCK 3 · FIND: where locks &lt; 1 refused all 4 rocks left</c>, and at
/// VERBOSE the rows behind it.
/// <para>
/// <b>It works no cause out.</b> The doing is the lane's span and the run's leg under the tick, and the cause is the
/// entry of the kernel's <see cref="FieldTrace"/> in force there, which the trip's own deciding wrote. This class only
/// finds the three and asks <see cref="ReasonWords"/> for the words; it reads the program for the line an entry's path
/// points at and for nothing else. A reader that took the run and the program and worked out which rule must have
/// fired was rejected (the spec's Anti-goals): it is a second copy of the rules a trip is flown by.
/// </para>
/// <para>
/// <b>A trace that is not the trip's shows nothing.</b> The trace is flown again from the crew and the seed, and
/// <see cref="Of"/> answers null unless the run it flew is the run handed in: a sentence beside a replay of another
/// run would explain a trip that did not happen. The programs read are the crew's, the copies the mission kept or the
/// simulation flew, so a program edited or deleted since is still the one the words come from.
/// </para>
/// <para>
/// <b>A drone's sentence says what it does and never why</b> (drone swarm spec, Decision 16): the swarm's program is a find of a later
/// step, and a line of it printed here would give it away. The tactic it flies by is what anybody watching could see, and is named. What its last shot lost to range and to turning is what it did, and is said.
/// </para>
/// </summary>
public sealed class ReplayReasons
{
    private readonly ReplayLanes _lanes;
    private readonly FieldTrace _trace;
    private readonly IReadOnlyList<CrewMember> _crew;
    private readonly ContentCatalog _catalog;
    private readonly SwarmRules? _swarm;

    private ReplayReasons(ReplayLanes lanes, FieldTrace trace, IReadOnlyList<CrewMember> crew, ContentCatalog catalog, SwarmRules? swarm)
    {
        _lanes = lanes;
        _trace = trace;
        _crew = crew;
        _catalog = catalog;
        _swarm = swarm;
    }

    /// <summary>
    /// The reasons of the trip <paramref name="lanes"/> were made from, whose run is <paramref name="run"/>.
    /// <paramref name="crew"/> is in bay order, each with the build it flew and the program the mission kept or the copy
    /// flew. Null for a trip with no lanes, at a site that is no field, and where the run flown while tracing is not
    /// <paramref name="run"/>.
    /// </summary>
    public static ReplayReasons? Of(
        ReplayLanes lanes, FieldRun run, StratumDefinition site, FacilityArchetype? dock,
        IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed)
    {
        ArgumentNullException.ThrowIfNull(lanes);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(catalog);
        if (lanes.Bots.Count == 0 || lanes.Bots.Count != crew.Count || site.Field is not { } field)
        {
            return null;
        }

        var trace = FieldTrace.Of(site, dock, crew, catalog, seed);
        return trace.Run.Equals(run) ? new ReplayReasons(lanes, trace, crew, catalog, field.Swarm) : null;
    }

    /// <summary>
    /// What the bot of <paramref name="lane"/> is doing at <paramref name="ticksFromLaunch"/> and why, and in a fight what its last shot was
    /// worth (fighter programs spec, Decision 4), which is how a player asks about a shot: a lane, and a moment. Empty outside the
    /// work, where the craft is in transit and no program runs, and for a lane the trip has not.
    /// </summary>
    public string Sentence(int lane, long ticksFromLaunch)
    {
        if (!InTheWork(lane, ticksFromLaunch))
        {
            return "";
        }

        var (name, doing) = (_lanes.All[lane].Name, Doing(lane, ticksFromLaunch));

        // Before the cause: a narrow view cuts the line at its end, and the cause is one for the whole span.
        if (LastShot(lane, ticksFromLaunch) is { } shot)
        {
            doing += ReasonWords.Dot + ReasonWords.LastShot(shot);
        }

        return IsDrone(lane)
            ? ReasonWords.Told(name, doing)
            : ReasonWords.Sentence(name, doing, Cause(lane, _trace.At(lane, ticksFromLaunch - _lanes.WorkStart)) + LetGo(lane, _trace.At(lane, ticksFromLaunch - _lanes.WorkStart)));
    }

    /// <summary>
    /// The target let go before the one the bot has now, or before it had none, and the rule that let it go (fighter programs spec, Decision 22). It is told as long as
    /// the pick that followed stands, since in the tick it happened nobody is looking, and the question asked of the replay is why the drone it had is not the drone it has.
    /// </summary>
    private string LetGo(int lane, TraceEntry entry) =>
        PickOf(lane, entry).Dropped is { } dropped
            ? ReasonWords.Dot + ReasonWords.LetGo(What(dropped.Kind), dropped.Number, RuleOf(_crew[lane].Program.Rules, dropped.By))
            : "";

    /// <summary>
    /// The last shot the lane's flier had fired by <paramref name="tick"/> at the target it is fighting there, or null: one at an earlier target,
    /// told beside this one's name, would be taken for a shot at it. One that retreats shoots on the way, and is asked the same.
    /// </summary>
    private Shot? LastShot(int lane, long tick)
    {
        if (_lanes.SpanAt(lane, tick) is not { Kind: LaneKind.Fighting or LaneKind.Retreating, Whom: not null } span)
        {
            return null;
        }

        var (byDrone, number) = IsDrone(lane) ? (true, lane - _lanes.Bots.Count + 1) : (false, lane + 1);
        var shots = _trace.Run.Shots;
        for (var i = shots.Count - 1; i >= 0 && _lanes.WorkStart + shots[i].At >= span.Start; i--)
        {
            if (shots[i].ByDrone == byDrone && shots[i].Shooter == number && _lanes.WorkStart + shots[i].At <= tick)
            {
                return shots[i];
            }
        }

        return null;
    }

    /// <summary>
    /// The verbose rows under the sentence: when the decision in force was made, then one row for each rock its pick
    /// weighed, in number order. A target kept shows the rocks as its pick weighed them, and a cause with no pick has
    /// the first row alone. None outside the work.
    /// <para>
    /// Each says what it is (<see cref="ReasonRow.Tone"/>), for a view to light it by. Sixteen rows of one tone make the player
    /// read every one for the rock that was chosen, and a view that told them apart by their words would decide what the words mean.
    /// </para>
    /// </summary>
    public IReadOnlyList<ReasonRow> Listed(int lane, long ticksFromLaunch)
    {
        var rows = new List<ReasonRow>();
        if (!InTheWork(lane, ticksFromLaunch) || IsDrone(lane))
        {
            return rows;
        }

        var entry = _trace.At(lane, ticksFromLaunch - _lanes.WorkStart);
        var pick = PickOf(lane, entry);
        rows.Add(new ReasonRow(
            ReasonWords.Decided(
                ticksFromLaunch, _lanes.WorkStart + entry.At, entry.Cause == TraceCause.Kept ? _lanes.WorkStart + pick.At : null),
            RowTone.Heading));
        if (pick.Weighed is { } weighed && Target(lane, pick) is { } target)
        {
            var kind = _catalog.TargetKind(target.Kind);
            var what = What(target.Kind);

            // A tag only where the target asks it: a row that said how each drone aims would tell of a word the vessel has yet to find.
            var tags = target.Stages.OfType<WhereTag>().Select(tag => tag.Property).Distinct().Select(tag => TargetProperties.Find(kind, tag)!).ToList();
            rows.AddRange(weighed.Candidates.Select(rock => new ReasonRow(
                ReasonWords.Row(
                    rock.Number,
                    TargetProperties.Of(kind).Where(p => rock.Numbers.ContainsKey(p.Id)).Select(p => Reading(kind, p, rock.Numbers[p.Id]))
                        .Concat(tags.Where(p => rock.Tags.ContainsKey(p.Id)).Select(p => ReasonWords.Reading(p, rock.Tags[p.Id]))),
                    rock.RefusedBy is { } stage
                        ? ReasonWords.RefusedBy(RuleText.Words(target.Stages[stage], kind))
                        : ReasonWords.Place(rock.Place!.Value),
                    what),
                rock.RefusedBy is not null ? RowTone.Refused : rock.Place == 1 ? RowTone.Chosen : RowTone.Left,
                what)));
        }

        return rows;
    }

    /// <summary>
    /// The cells a view draws of <paramref name="rows"/> where they stand as <paramref name="plan"/> has them
    /// (<see cref="ReplayLaneLayout.Verbose"/>): the rows kept, and after them, where some were left out, one cell that
    /// counts those and reads as the heading does, being about the list and not a rock. None for a plan with no room.
    /// </summary>
    public static IReadOnlyList<ReasonRow> Shown(IReadOnlyList<ReasonRow> rows, VerboseRows plan)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var cells = rows.Take(plan.Kept).ToList();
        if (plan.More > 0)
        {
            cells.Add(new ReasonRow(ReasonWords.More(plan.More, rows[^1].What), RowTone.Heading));
        }

        return cells;
    }

    private bool InTheWork(int lane, long tick) =>
        lane >= 0 && lane < _lanes.All.Count && tick >= _lanes.WorkStart && tick < _lanes.WorkEnd;

    private bool IsDrone(int lane) => lane >= _lanes.Bots.Count;

    /// <summary>The lane's span under the tick, worded with where the run's leg there leads or stands.</summary>
    private string Doing(int lane, long tick)
    {
        var span = _lanes.SpanAt(lane, tick)!;
        var kind = span.Kind;
        var drone = IsDrone(lane);
        var moment = (tick - _lanes.WorkStart) * Units.MilliPerTick;
        var leg = drone ? _trace.Run.DroneLegAt(lane - _lanes.Bots.Count, moment) : _trace.Run.LegAt(lane, moment);

        return kind switch
        {
            LaneKind.Flying => ReasonWords.Flying(leg.Rock, At(leg)),
            LaneKind.Cutting => ReasonWords.Cutting(leg.Rock),
            LaneKind.Unloading => ReasonWords.Unloading,
            LaneKind.Fighting => ReasonWords.Fighting(span.Whom!, drone ? ReasonWords.Flown(Tactic(leg)) : ReasonWords.Flown(Tactic(leg), leg.RangePercent, SetBy(lane, tick))),
            LaneKind.Retreating => ReasonWords.Retreating(span.Whom),
            LaneKind.Loading => ReasonWords.Loading(leg.Rock),
            LaneKind.Patrolling => ReasonWords.Patrolling,
            _ => ReasonWords.Standing(kind, leg.Rock, At(leg), atHome: drone),
        };

        static TargetNoun At(BotLeg leg) => leg.IsScrap ? TargetNoun.Scrap : TargetNoun.Rock;
    }

    /// <summary>What the content calls the way a fight was flown.</summary>
    private string Tactic(BotLeg leg) => _catalog.Tactic(leg.Flown!.Value)!.Label;

    /// <summary>The rule whose action set the tactic a bot flies at <paramref name="tick"/>, or null where none did.</summary>
    private string? SetBy(int lane, long tick) =>
        _trace.At(lane, tick - _lanes.WorkStart).FlownBy is { } action ? RuleOf(_crew[lane].Program.Rules, action) : null;

    private string Cause(int lane, TraceEntry entry)
    {
        var rules = _crew[lane].Program.Rules;
        if (entry is { Flown: Maneuver.Retreat, Cause: not TraceCause.SwitchedOff })
        {
            // Whatever the bot has as its target, what sends it in is the tactic, and the line over that is the reason.
            return Returned(rules, entry.FlownBy!);
        }

        switch (entry.Cause)
        {
            case TraceCause.Picked or TraceCause.Kept:
                var pick = PickOf(lane, entry);
                var chosen = Target(lane, pick)!;
                var sort = chosen.Stages.OfType<SortBy>().FirstOrDefault();
                return ReasonWords.Picked(
                    RuleOf(rules, pick.Action!), sort is null ? RuleText.Words(chosen) : Words(chosen, sort),
                    pick.Weighed!.Candidates.Count(rock => rock.RefusedBy is null));
            case TraceCause.FoundNothing:
                var target = Target(lane, entry)!;
                var rule = RuleOf(rules, entry.Action!);
                if (entry.Weighed is not { } weighed)
                {
                    return ReasonWords.MatchesNothing(rule, RuleText.Words(target));
                }

                var what = What(target.Kind);
                if (weighed.Candidates.Count == 0)
                {
                    return ReasonWords.NoneLeft(rule, what);
                }

                var stages = weighed.Candidates.Select(rock => rock.RefusedBy).Distinct().ToList();
                return stages is [{ } only]
                    ? ReasonWords.Refused(rule, Words(target, target.Stages[only]), weighed.Candidates.Count, what)
                    : ReasonWords.Filtered(rule, weighed.Candidates.Count, what);
            case TraceCause.Returned:
                return Returned(rules, entry.Action!);
            case TraceCause.NoTargetLine:
                return ReasonWords.NoTargetLine;
            case TraceCause.Recalled:
                return ReasonWords.Recalled(entry.Recall!.Value);
            case TraceCause.CannotWork:
                return ReasonWords.CannotWork(BotLackText.Of(entry.Lack, BotReading.Of(_catalog, _crew[lane].Build)));
            case TraceCause.Down:
                return ReasonWords.Down;
            case TraceCause.SwitchedOff:
                return ReasonWords.SwitchedOff;
            default:
                throw new ArgumentOutOfRangeException(nameof(entry), entry.Cause, "A cause with no words.");
        }
    }

    /// <summary>A return or a retreat by what stands over it: the <c>if</c> it is under, the <c>else</c> of one, or nothing but its rule.</summary>
    private string Returned(IReadOnlyList<ProgramRule> rules, string action)
    {
        var rule = RuleOf(rules, action);
        var list = ProgramPath.Split(action)!.Value.List;
        return ProgramPath.Step(rules, ProgramPath.OwnerOf(list)) is Branch over
            ? ProgramPath.IsElse(list)
                ? ReasonWords.ReturnedElse(rule, RuleText.Words(over.If, _catalog))
                : ReasonWords.ReturnedIf(rule, RuleText.Words(over.If, _catalog))
            : ReasonWords.Returned(rule, RuleText.Words(ProgramPath.Step(rules, action)!, _catalog));
    }

    /// <summary>The entry that chose a target: a pick is its own, and a target kept names the tick of the one that chose it.</summary>
    private TraceEntry PickOf(int lane, TraceEntry entry) =>
        entry.Cause == TraceCause.Kept ? _trace.At(lane, entry.PickedAt!.Value) : entry;

    /// <summary>The <c>target</c> action an entry's path points at in the program its bot flew, or null for an entry with none.</summary>
    private SetTarget? Target(int lane, TraceEntry entry) =>
        entry.Action is { } action ? ProgramPath.Step(_crew[lane].Program.Rules, action) as SetTarget : null;

    private static string RuleOf(IReadOnlyList<ProgramRule> rules, string action) => rules[ProgramPath.RuleOf(action)!.Value].Name;

    /// <summary>A stage's line, read with the kind of the target it stands in: a field may hold more than one.</summary>
    private string Words(SetTarget target, TargetStage stage) => RuleText.Words(stage, _catalog.TargetKind(target.Kind));

    /// <summary>What a target of this kind is in this field: the swarm's fliers, what they leave, or a rock.</summary>
    private TargetNoun What(TargetKindId kind) =>
        kind == _swarm?.Kind ? TargetNoun.Drone : kind == _swarm?.ScrapKind ? TargetNoun.Scrap : TargetNoun.Rock;

    /// <summary>
    /// A number of a rock as the program's text writes one of that property, so <c>120 m</c> here is the <c>120 m</c> of
    /// a <c>where distance</c> line. It is taken from the line <see cref="RuleText"/> prints for a where on the property,
    /// after its comparison: the kernel's text keeps its amounts to itself, and a formatter here would be a second one.
    /// A line with no comparison in it is refused, since a cut taken from wherever it fell would show as a reading.
    /// </summary>
    private static string Reading(TargetKind? kind, TargetProperty property, long value)
    {
        var line = RuleText.Words(new WhereNumber(property.Id, Comparison.Equal, value), kind);
        var symbol = $" {RuleText.Symbol(Comparison.Equal)} ";
        var at = line.IndexOf(symbol, StringComparison.Ordinal);
        return at < 0
            ? throw new InvalidOperationException($"The line of a where on {property.Id} has no comparison to read its amount after: '{line}'.")
            : ReasonWords.Reading(property, value, line[(at + symbol.Length)..]);
    }
}

/// <summary>
/// One of a replay's verbose rows (<see cref="ReplayReasons.Listed"/>): its words, what it is, and what sort of thing it is about, by which
/// the cell that counts the rows left out names them.
/// </summary>
public readonly record struct ReasonRow(string Text, RowTone Tone, TargetNoun What = TargetNoun.Rock);

/// <summary>
/// What one of a replay's verbose rows is (<see cref="ReplayReasons.Listed"/>): the heading that gives the ticks, the
/// rock the pick chose, a rock it left in the order behind that one, or a rock a stage refused. A view lights a row by
/// this and never by reading its words.
/// </summary>
public enum RowTone
{
    Heading,
    Chosen,
    Left,
    Refused,
}
