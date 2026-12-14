using Dimenship.Shell;

namespace Dimenship.ShellModel.Demo;

/// <summary>How a walk ended. Members are appended, never inserted.</summary>
public enum OutcomeKind { Recorded, Spotted, Stalled }

/// <summary>
/// What a walk found: the kind, a headline, and the rule trace that explains it.
/// </summary>
/// <remarks>
/// A record compares a list by reference, so the compiler's own equality would call two identical
/// walks different and make "the resolver is a pure function" untestable. Equality is overridden
/// to compare <see cref="Trace"/> by sequence.
/// </remarks>
public sealed record MissionOutcome(OutcomeKind Kind, string Headline, IReadOnlyList<string> Trace)
{
    public bool Equals(MissionOutcome? other) =>
        other is not null
        && Kind == other.Kind
        && Headline == other.Headline
        && Trace.SequenceEqual(other.Trace);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(Headline);
        foreach (var line in Trace) hash.Add(line);
        return hash.ToHashCode();
    }
}

/// <summary>What one recorded step of a walk did. Members are appended, never inserted.</summary>
public enum WalkStepKind { MoveTo, WaitForPatrol, Record, Spotted, ReturnToCraft }

/// <summary>
/// One thing the bot did: the kind, where it stood afterwards, and the on-screen number of the rule
/// (list position plus one) whose firing did it.
/// </summary>
/// <remarks>
/// A step is recorded only when an action changes the bot or ends the walk, so a mission animation
/// laid out from these steps shows what happened and nothing the program merely attempted.
/// </remarks>
public sealed record WalkStep(WalkStepKind Kind, string Waypoint, int Rule);

/// <summary>
/// A walk's outcome and the steps behind it. The steps are what the animation plays and the outcome
/// is what the debrief reads, both from one walk, so the two can never disagree.
/// </summary>
/// <remarks>
/// It holds a list, so two walks compare by reference under <c>==</c>; compare
/// <see cref="Steps"/> by sequence and <see cref="Outcome"/> by its own equality.
/// </remarks>
public sealed record MissionWalk(MissionOutcome Outcome, IReadOnlyList<WalkStep> Steps);

/// <summary>
/// The outcome resolver of the publisher demo's Corridor Watch mission: it walks a bot's
/// <see cref="MissionProgram"/> over an authored corridor a day behind home and says whether the
/// night was recorded, the bot spotted, or nothing recorded at all, with the rule trace that shows why.
/// </summary>
/// <remarks>
/// This is the outcome resolver the demo spec (D5) throws away. It is a stand-in: the real program
/// runtime replaces it, and nothing here is that runtime. It reads a <see cref="MissionProgram"/>
/// and never a Programs mock draft, so the mock cannot quietly become the runtime. It is a pure
/// function of the program: no clock and no random source, so a mission stays a function of what
/// was sent.
/// <para>
/// The walk terminates by construction. A rule fires at most once per waypoint, counted per (rule,
/// waypoint) pair across the whole walk, so a program of two rules sending the bot back and forth
/// runs out of firings rather than looping. A program that wanders onto a waypoint the vocabulary
/// lacks still ends, because the pairs are finite.
/// </para>
/// <para>
/// The next rule to fire is the one with the highest <see cref="MissionRule.Priority"/> among
/// those that hold and have not yet fired here, and the earlier in the list wins a tie; after each
/// firing the scan starts again. The canvas puts a priority on every rule and cannot reorder
/// rules, so priority is the only way a player can make a rule added at the bottom run first, and
/// a number the canvas offers must not be a lever that does nothing. A rule is still named in the
/// trace by its on-screen number, which is its list position plus one, whatever its priority.
/// </para>
/// </remarks>
public static class CorridorWatch
{
    /// <summary>The program's key in the Programs mock.</summary>
    public const string Key = "corridor_watch";

    public const string Landing = SceneArtSerializer.Landing, Alcove = "alcove", Corner = "corner";

    /// <summary>The waypoints a program can name, in the order the mock offers them.</summary>
    public static IReadOnlyList<(string Id, string Label)> Waypoints { get; } = new[]
    {
        (Landing, "Landing Zone"),
        (Alcove, "Alcove"),
        (Corner, "Corridor Corner"),
    };

    /// <summary>
    /// The program the player starts from: it walks to the corner, records and comes home,
    /// and never checks for the patrol, which is the whole point of the demo.
    /// </summary>
    public static MissionProgram Preset { get; } = new(new[]
    {
        Rule(At(Landing), Move(Alcove)),
        Rule(At(Alcove), Move(Corner)),
        Rule(At(Corner), new MissionAction(MissionActionKind.Record)),
        Rule(new MissionCondition(MissionConditionKind.HoldingRecording), new MissionAction(MissionActionKind.ReturnToCraft)),
    });

    private static MissionCondition At(string waypoint) => new(MissionConditionKind.AtWaypoint, waypoint);

    private static MissionAction Move(string waypoint) => new(MissionActionKind.MoveTo, waypoint);

    private static MissionRule Rule(MissionCondition? when, params MissionStatement[] then) => new(when, then);

    /// <summary>
    /// Walks <paramref name="program"/> and reports how it ended. Never throws, whatever the shape
    /// of the program: a block with no meaning in the field does nothing.
    /// </summary>
    public static MissionOutcome Resolve(MissionProgram program) => Walk(program).Outcome;

    /// <summary>
    /// Walks <paramref name="program"/> and reports both how it ended and each step the bot took.
    /// Same rules as <see cref="Resolve"/>, which is this walk's outcome and nothing else.
    /// </summary>
    public static MissionWalk Walk(MissionProgram program) => new Walker(program).Run();

    /// <summary>
    /// Whether any rule's condition, any branch arm's condition at any depth, or any action anywhere
    /// is a patrol condition or a wait for the patrol: the program mentions the patrol, whether or
    /// not it ran in time.
    /// </summary>
    private static bool ChecksForThePatrol(MissionProgram program) =>
        program.Rules.Any(rule => rule.When?.Kind == MissionConditionKind.PatrolInRange
            || MentionsThePatrol(rule.Then));

    private static bool MentionsThePatrol(IReadOnlyList<MissionStatement> statements) =>
        statements.Any(statement => statement switch
        {
            MissionAction action => action.Kind == MissionActionKind.WaitForPatrol,
            MissionBranch branch =>
                branch.Arms.Any(arm => arm.When.Kind == MissionConditionKind.PatrolInRange
                    || MentionsThePatrol(arm.Then))
                || (branch.Otherwise is not null && MentionsThePatrol(branch.Otherwise)),
            _ => false,
        });

    private static string LabelOf(string? waypoint)
    {
        if (waypoint is null) return "[?]";
        foreach (var (id, label) in Waypoints)
            if (id == waypoint) return label;
        return $"[{waypoint}]";
    }

    private static string Describe(MissionCondition? condition) => condition is null
        ? "always"
        : condition.Kind switch
        {
            MissionConditionKind.AtWaypoint => $"at {LabelOf(condition.Waypoint)}",
            MissionConditionKind.PatrolInRange => "patrol in range",
            MissionConditionKind.HoldingRecording => "holding a recording",
            _ => "(not a field condition)",
        };

    private static string Describe(IReadOnlyList<MissionStatement> statements) =>
        statements.Count == 0
            ? "(does nothing in the field)"
            : string.Join(", ", statements.Select(Describe));

    private static string Describe(MissionStatement statement) => statement switch
    {
        MissionAction action => action.Kind switch
        {
            MissionActionKind.MoveTo => $"move to {LabelOf(action.Waypoint)}",
            MissionActionKind.WaitForPatrol => "wait until the patrol is out of range",
            MissionActionKind.Record => "record",
            MissionActionKind.ReturnToCraft => "return to the craft",
            _ => "(does nothing in the field)",
        },
        MissionBranch branch => DescribeBranch(branch),
        _ => "(does nothing in the field)",
    };

    private static string DescribeBranch(MissionBranch branch)
    {
        var parts = branch.Arms.Select(arm => $"if {Describe(arm.When)} → {Describe(arm.Then)}").ToList();
        if (branch.Otherwise is not null) parts.Add($"otherwise → {Describe(branch.Otherwise)}");
        return $"({string.Join("; ", parts)})";
    }

    /// <summary>One walk: the bot's state, the firings already spent, the trace and the steps so far.</summary>
    private sealed class Walker
    {
        private readonly MissionProgram _program;
        private readonly List<string> _trace = new();
        private readonly List<WalkStep> _steps = new();
        private readonly HashSet<(int Rule, string At)> _fired = new();
        private string _at = Landing;
        private bool _waited;
        private bool _recording;
        private bool _reachedCorner;
        private bool _returnedEmpty;
        private OutcomeKind? _ended;
        private int _endingRule;

        public Walker(MissionProgram program) => _program = program;

        public MissionWalk Run()
        {
            while (_ended is null)
            {
                var index = NextRule();
                if (index < 0)
                {
                    _ended = OutcomeKind.Stalled;
                    break;
                }

                var rule = _program.Rules[index];
                _fired.Add((index, _at));
                _trace.Add($"Rule {index + 1} · {Describe(rule.When)} → {Describe(rule.Then)}");
                _endingRule = index + 1;
                Execute(rule.Then);
            }

            return new MissionWalk(Finish(), _steps);
        }

        private void Note(WalkStepKind kind) => _steps.Add(new WalkStep(kind, _at, _endingRule));

        private int NextRule()
        {
            // Strictly greater only, so of equal priorities the first in list order is kept.
            var best = -1;
            for (var i = 0; i < _program.Rules.Count; i++)
            {
                if (_fired.Contains((i, _at)) || !Holds(_program.Rules[i].When)) continue;
                if (best < 0 || _program.Rules[i].Priority > _program.Rules[best].Priority) best = i;
            }
            return best;
        }

        private bool Holds(MissionCondition? condition)
        {
            if (condition is null) return true;
            return condition.Kind switch
            {
                MissionConditionKind.AtWaypoint => condition.Waypoint is not null && _at == condition.Waypoint,
                MissionConditionKind.PatrolInRange => _at == Corner && !_waited,
                MissionConditionKind.HoldingRecording => _recording,
                _ => false,
            };
        }

        private void Execute(IReadOnlyList<MissionStatement> statements)
        {
            foreach (var statement in statements)
            {
                if (_ended is not null) return;
                switch (statement)
                {
                    case MissionAction action:
                        Perform(action);
                        break;
                    case MissionBranch branch:
                        var arm = branch.Arms.FirstOrDefault(a => Holds(a.When));
                        if (arm is not null) Execute(arm.Then);
                        else if (branch.Otherwise is not null) Execute(branch.Otherwise);
                        break;
                }
            }
        }

        private void Perform(MissionAction action)
        {
            switch (action.Kind)
            {
                case MissionActionKind.MoveTo:
                    if (action.Waypoint is not null)
                    {
                        _at = action.Waypoint;
                        if (_at == Corner) _reachedCorner = true;
                        Note(WalkStepKind.MoveTo);
                    }
                    break;
                case MissionActionKind.WaitForPatrol:
                    _waited = true;
                    Note(WalkStepKind.WaitForPatrol);
                    break;
                case MissionActionKind.Record:
                    if (_recording || _at != Corner) break;
                    if (!_waited) _ended = OutcomeKind.Spotted;
                    else _recording = true;
                    Note(_recording ? WalkStepKind.Record : WalkStepKind.Spotted);
                    break;
                case MissionActionKind.ReturnToCraft:
                    _returnedEmpty = !_recording;
                    Note(WalkStepKind.ReturnToCraft);
                    _ended = _recording ? OutcomeKind.Recorded : OutcomeKind.Stalled;
                    break;
            }
        }

        private MissionOutcome Finish()
        {
            var kind = _ended!.Value;
            switch (kind)
            {
                case OutcomeKind.Spotted:
                    // Which sentence is true depends on whether the program looks at the patrol at all:
                    // saying "nothing checks" of a program that does would send a player who tried
                    // the obvious fix away believing the game ignored it.
                    _trace.Add(ChecksForThePatrol(_program)
                        ? $"Rule {_endingRule} fired with the patrol in range, before any rule waited for it."
                        : $"Rule {_endingRule} fired with the patrol in range. Nothing in the program checks for the patrol.");
                    return new MissionOutcome(kind, "Spotted: the drone saw the bot, and nothing was recorded", _trace);
                case OutcomeKind.Recorded:
                    _trace.Add("Recorded clean and carried home.");
                    return new MissionOutcome(kind, "Recording made", _trace);
                default:
                    // Home without a recording is a rule's doing and names it; the rest are a walk
                    // that ran out of rules, worded by how far the bot got.
                    if (_returnedEmpty)
                        _trace.Add($"Rule {_endingRule} sent the bot home without a recording.");
                    else if (_recording)
                        _trace.Add("The bot held the recording and no rule brought it home.");
                    else if (_reachedCorner)
                        _trace.Add("The bot reached the corridor corner and no rule recorded.");
                    else
                        _trace.Add("The bot never reached the corridor corner.");
                    return new MissionOutcome(kind, "Nothing recorded", _trace);
            }
        }
    }
}
