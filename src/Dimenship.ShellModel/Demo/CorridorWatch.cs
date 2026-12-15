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

/// <summary>
/// What one recorded step of a walk did. Members are appended, never inserted, and
/// <see cref="HoldPosition"/> is the member that was <c>WaitForPatrol</c>, renamed in place with the
/// block it stood for.
/// </summary>
public enum WalkStepKind { MoveTo, HoldPosition, Record, Spotted, ReturnToCraft }

/// <summary>
/// One thing the bot did: the kind, where it stood afterwards, and the on-screen number of the rule
/// (list position plus one) behind it. A step the Evidence Collector took by itself (walking into
/// reach, recording) names the rule that gave the bot its target, and a spotting the rule in charge
/// of what the bot was doing, or zero when no rule was.
/// </summary>
/// <remarks>
/// A step is recorded only when the bot changes or the walk ends, so a mission animation laid out
/// from these steps shows what happened and nothing the program merely attempted.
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
/// <see cref="MissionProgram"/> along an authored corridor a day behind home and says whether the
/// night was recorded, the bot spotted, or nothing recorded at all, with the rule trace that shows why.
/// </summary>
/// <remarks>
/// <para>
/// This is the outcome resolver the demo spec (D5) throws away. It is a stand-in: the real program
/// runtime replaces it, and nothing here is that runtime or the site simulation of the programming
/// review's Stage 1. It reads a <see cref="MissionProgram"/> and never a Programs mock draft, so the
/// mock cannot quietly become the runtime. It is a pure function of the program: no clock and no
/// random source, so a mission stays a function of what was sent.
/// </para>
/// <para>
/// It speaks the general vocabulary (<c>docs/superpowers/specs/2026-12-15-general-mission-vocabulary-design.md</c>),
/// and every control the Programs mock shows is read here and changes the outcome when it should: a
/// slot this ignored would be a lever that does nothing. To honour them it holds the small amount of
/// authored truth they need and no more: the corridor's places in whole metres along one axis, their
/// classes, the bot's sensor range, the drone's sight, the recorder's reach, and the drone's one
/// sweep.
/// </para>
/// <para>
/// The rules are read at <b>moments</b>: quiet ones, with the drone at its dock; one per metre of the
/// drone's <b>sweep</b>, which finds the bot at the first place it stops at or past
/// <see cref="SweepFrom"/> (the stand-in's one authored piece of timing, the same anchor the animation
/// has always drawn); and the <b>pass</b>, once, after the sweep, when the cleaner comes out of the
/// lab and the recorder has something to record. At each moment every rule that holds offers its
/// verbs, highest <see cref="MissionRule.Priority"/> first and list position breaking a tie, and a verb
/// claims a channel of the bot (its target, or its movement): the first claim wins, and a loser is a
/// trace line naming the winner. With its movement free and a target, the bot's Evidence Collector
/// works it, walking into reach first, because a fitting works the bot's target and never picks one.
/// After the bot acts, the drone looks: within its sight, a bot that is not hidden (at cover and
/// still) is spotted.
/// </para>
/// <para>
/// The walk terminates by construction: a quiet moment that changes nothing ends it, the only things
/// a moment can change are the target, the bot's place, a hold, a recording and the end, and a walk
/// takes at most <see cref="MaxMoves"/> moves (standing in for the trip's work span).
/// </para>
/// </remarks>
public static class CorridorWatch
{
    /// <summary>The program's key in the Programs mock.</summary>
    public const string Key = "corridor_watch";

    /// <summary>The places a bot can stand, as the scene's sidecar names them.</summary>
    public const string Landing = SceneArtSerializer.Landing, Alcove = "alcove", Corner = "corner", LabDoor = "lab_door";

    /// <summary>The one cargo a bot can carry home from this site, and the id the mock's slot stores.</summary>
    public const string Recording = "recording";

    /// <summary>How far the Evidence Bot's Basic Sensor Array sees, in metres. A hostile is known only inside it.</summary>
    public const int SensorRange = 30;

    /// <summary>How far the Security Drone sees, in metres.</summary>
    public const int DroneSight = 20;

    /// <summary>How far the Evidence Collector reaches, in metres: what lets it take the lab door from the pillar's shadow.</summary>
    public const int RecorderReach = 25;

    /// <summary>Where the drone rests and where it holds its watch, in metres from the craft.</summary>
    public const int DroneDock = 80, DroneWatch = 52;

    /// <summary>The drone's sweep finds the bot at the first place the bot stops at or past this many metres.</summary>
    public const int SweepFrom = 30;

    /// <summary>How many readings the drone holds its watch for, between coming and going.</summary>
    public const int WatchReadings = 10;

    /// <summary>The most moves one walk takes, standing in for the trip's work span.</summary>
    public const int MaxMoves = 12;

    private const string Drone = "security_drone", DroneName = "Security Drone", Collector = "Evidence Collector";

    /// <summary>One place along the corridor: where a bot can stand, how far from the craft, and what it is.</summary>
    public sealed record Place(string Id, string Label, int Metres, ContactClass? Class);

    /// <summary>The places of the corridor, west to east, in the order a tie between them goes.</summary>
    public static IReadOnlyList<Place> Places { get; } = new[]
    {
        new Place(Landing, "Landing Zone", 0, null),
        new Place(Alcove, "Alcove", 10, ContactClass.Cover),
        new Place(Corner, "Corridor Corner", 36, ContactClass.Cover),
        new Place(LabDoor, "Lab Door", 58, ContactClass.Objective),
    };

    /// <summary>The selectors a subject can use, in the order the mock offers them.</summary>
    public static IReadOnlyList<(MissionSelector Id, string Label)> Selectors { get; } = new[]
    {
        (MissionSelector.Nearest, "Nearest"),
        (MissionSelector.Farthest, "Farthest"),
    };

    /// <summary>The closed list of classes, in the order the mock offers them.</summary>
    public static IReadOnlyList<(ContactClass Id, string Label)> Classes { get; } = new[]
    {
        (ContactClass.Hostile, "Hostile"),
        (ContactClass.Resource, "Resource"),
        (ContactClass.Objective, "Objective"),
        (ContactClass.Cover, "Cover"),
        (ContactClass.Crew, "Crew"),
    };

    /// <summary>What a bot can carry home from this site, for the mock's cargo slot.</summary>
    public static IReadOnlyList<(string Id, string Label)> Cargo { get; } = new[] { (Recording, "Recording") };

    /// <summary>
    /// The program the player starts from: target the objective, and come home holding a recording.
    /// The Evidence Collector walks the bot into reach and records, and nothing reacts to a hostile,
    /// which is the whole point of the demo.
    /// </summary>
    public static MissionProgram Preset { get; } = new(new[]
    {
        new MissionRule(null, new MissionStatement[] { new MissionAction(MissionActionKind.Target, Subject(ContactClass.Objective)) }, 10),
        new MissionRule(
            new MissionCondition(MissionConditionKind.SelfHolds, Comparison: MissionComparison.GreaterOrEqual, Value: 1, Cargo: Recording),
            new MissionStatement[] { new MissionAction(MissionActionKind.ReturnToCraft) },
            50),
    });

    /// <summary>
    /// The card the demo's debrief points at: hold position while the nearest hostile is within
    /// 25 m. It holds before the drone, which sees 20 m, can see the bot in the pillar's shadow.
    /// </summary>
    public static MissionRule HoldWhileHostileNear { get; } = new(
        new MissionCondition(MissionConditionKind.ContactDistance, Subject(ContactClass.Hostile), MissionComparison.LessThan, 25),
        new MissionStatement[] { new MissionAction(MissionActionKind.HoldPosition) });

    private static MissionSubject Subject(ContactClass of) => new(MissionSelector.Nearest, of);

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

    /// <summary>The words of a comparison, as the trace reads it.</summary>
    public static string Words(MissionComparison comparison) => comparison switch
    {
        MissionComparison.LessThan => "less than",
        MissionComparison.LessOrEqual => "at most",
        MissionComparison.Equal => "equals",
        MissionComparison.NotEqual => "not equals",
        MissionComparison.GreaterOrEqual => "at least",
        _ => "greater than",
    };

    private static bool Compare(int reading, MissionComparison comparison, int value) => comparison switch
    {
        MissionComparison.LessThan => reading < value,
        MissionComparison.LessOrEqual => reading <= value,
        MissionComparison.Equal => reading == value,
        MissionComparison.NotEqual => reading != value,
        MissionComparison.GreaterOrEqual => reading >= value,
        _ => reading > value,
    };

    private static string Describe(MissionSubject? subject) => subject is null
        ? "[?]"
        : $"{Selectors.First(s => s.Id == subject.Selector).Label} {Classes.First(c => c.Id == subject.Class).Label}".ToLowerInvariant();

    private static string CargoLabel(string? cargo)
    {
        if (cargo is null) return "[?]";
        foreach (var (id, label) in Cargo)
            if (id == cargo) return label.ToLowerInvariant();
        return $"[{cargo}]";
    }

    private static string Describe(MissionCondition? condition) => condition is null
        ? "always"
        : condition.Kind switch
        {
            MissionConditionKind.ContactDistance =>
                $"{Describe(condition.Subject)} distance {Words(condition.Comparison)} {condition.Value} m",
            MissionConditionKind.SelfHolds =>
                $"holds {CargoLabel(condition.Cargo)} {Words(condition.Comparison)} {condition.Value}",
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
            MissionActionKind.Target => $"target {Describe(action.Subject)}",
            MissionActionKind.MoveToward => $"move toward {Describe(action.Subject)}",
            MissionActionKind.HoldPosition => "hold position",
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

    /// <summary>A contact a subject picked: a place, or the drone, with its distance from the bot.</summary>
    private sealed record Contact(string Id, string Label, int Distance, ContactClass Class);

    /// <summary>A verb a holding rule offers at this moment, and the rule's list index.</summary>
    private sealed record Offer(int Rule, MissionAction Action);

    /// <summary>One walk: the bot's state, the trace and the steps so far.</summary>
    private sealed class Walker
    {
        private readonly MissionProgram _program;
        private readonly int[] _order;
        private readonly List<string> _trace = new();
        private readonly List<WalkStep> _steps = new();
        private readonly HashSet<string> _said = new();
        private Place _at = Places[0];
        private string? _target;
        private int _targetRule;
        private bool _recording;
        private bool _swept;
        private bool _passing;
        private bool _holding;
        private bool _droneKnown;
        private bool _firedOnHostile;
        private bool _returnedEmpty;
        private bool _ranOut;
        private int _moves;
        private int _drone = DroneDock;
        private OutcomeKind? _ended;
        private int _endingRule;
        private string? _spotted;

        public Walker(MissionProgram program)
        {
            _program = program;
            // Highest priority first; OrderBy is stable, so list order breaks a tie.
            _order = Enumerable.Range(0, program.Rules.Count)
                .OrderByDescending(i => program.Rules[i].Priority)
                .ToArray();
        }

        public MissionWalk Run()
        {
            // A bound no program reaches; the moves cap and the quiet-moment rule end every walk first.
            for (var guard = 0; _ended is null && guard < 10_000; guard++)
            {
                if (!_swept && _at.Metres >= SweepFrom)
                {
                    foreach (var position in Sweep())
                    {
                        Moment(position, sweep: true);
                        if (_ended is not null) break;
                    }

                    _swept = true;
                    _droneKnown = false;
                    if (_ended is not null) break;

                    _passing = true;
                    Moment(DroneDock, sweep: false);
                    _passing = false;
                    continue;
                }

                if (!Moment(DroneDock, sweep: false) && _ended is null)
                    _ended = OutcomeKind.Stalled;
            }

            _ended ??= OutcomeKind.Stalled;
            return new MissionWalk(Finish(), _steps);
        }

        /// <summary>The drone's sweep, one reading per metre: dock to watch, the watch held, and home.</summary>
        private static IEnumerable<int> Sweep()
        {
            for (var p = DroneDock; p >= DroneWatch; p--) yield return p;
            for (var i = 0; i < WatchReadings; i++) yield return DroneWatch;
            for (var p = DroneWatch + 1; p <= DroneDock; p++) yield return p;
        }

        private int DroneDistance => Math.Abs(_drone - _at.Metres);

        private bool DroneDetected => DroneDistance <= SensorRange;

        private void Say(string line) => _trace.Add(line);

        private void SayOnce(string line)
        {
            if (_said.Add(line)) _trace.Add(line);
        }

        private void Note(WalkStepKind kind, int rule) => _steps.Add(new WalkStep(kind, _at.Id, rule));

        private string RuleLine(int index, string? reading = null)
        {
            var rule = _program.Rules[index];
            var line = $"Rule {index + 1} · {Describe(rule.When)} → {Describe(rule.Then)}";
            return reading is null ? line : $"{line}: {reading}";
        }

        /// <summary>One moment: the bot reads, its rules claim its channels, it acts, and in a sweep the drone looks. Answers whether anything changed.</summary>
        private bool Moment(int drone, bool sweep)
        {
            _drone = drone;
            var changed = false;

            if (DroneDetected && !_droneKnown) Say($"{DroneName} detected at {DroneDistance} m.");
            _droneKnown = DroneDetected;

            if (_target == Drone && !DroneDetected)
            {
                _target = null;
                Say($"{DroneName} out of sensor range: the target is lost.");
                changed = true;
            }

            var offers = new List<Offer>();
            foreach (var index in _order)
            {
                var rule = _program.Rules[index];
                if (Holds(rule.When)) Collect(rule.Then, index, offers);
            }

            foreach (var offer in offers.Where(o => o.Action.Kind == MissionActionKind.Other))
                SayOnce($"{RuleLine(offer.Rule)}: nothing to do in the field.");

            changed |= TargetChannel(offers);

            // The movement channel: the first move, hold or return that can act wins it.
            Offer? winner = null;
            Contact? toward = null;
            foreach (var offer in offers)
            {
                if (offer.Action.Kind is not (MissionActionKind.MoveToward or MissionActionKind.HoldPosition or MissionActionKind.ReturnToCraft))
                    continue;

                Contact? subject = null;
                if (offer.Action.Kind == MissionActionKind.MoveToward)
                {
                    subject = Pick(offer.Action.Subject);
                    if (subject is null)
                    {
                        SayOnce($"{RuleLine(offer.Rule)}: no {Describe(offer.Action.Subject)} known.");
                        continue;
                    }

                    // Toward where it already stands is nothing to do, and leaves the channel free.
                    if (subject.Distance == 0) continue;
                }

                if (winner is null)
                {
                    winner = offer;
                    toward = subject;
                }
                else if (offer.Rule != winner.Rule)
                {
                    SayOnce($"Rule {offer.Rule + 1} wanted to {Verb(offer.Action)}; rule {winner.Rule + 1} had the bot {Doing(winner.Action)}.");
                }
            }

            var holds = winner?.Action.Kind == MissionActionKind.HoldPosition;
            if (_holding && !holds)
            {
                Say(DroneDetected
                    ? $"Hold released with the {DroneName} at {DroneDistance} m."
                    : "Hold released.");
                _holding = false;
                changed = true;
            }

            if (holds && !_holding)
            {
                Say(RuleLine(winner!.Rule, Reading(_program.Rules[winner.Rule].When)));
                _holding = true;
                Note(WalkStepKind.HoldPosition, winner.Rule + 1);
                changed = true;
            }

            // What the bot does with the channel: its rule's move or return, or, free and not
            // holding, its Evidence Collector working the target.
            Place? closeTo = null;
            var recorder = false;
            var targetPlace = Places.FirstOrDefault(p => p.Id == _target);
            if (winner is null && _target is not null)
            {
                if (targetPlace is not null && Math.Abs(targetPlace.Metres - _at.Metres) > RecorderReach)
                    closeTo = Places
                        .Where(p => Math.Abs(p.Metres - targetPlace.Metres) <= RecorderReach)
                        .OrderBy(p => Math.Abs(p.Metres - _at.Metres))
                        .FirstOrDefault();
                else
                    recorder = true;
            }

            var walksIntoDrone = toward?.Class == ContactClass.Hostile;
            var moving = winner?.Action.Kind is MissionActionKind.MoveToward or MissionActionKind.ReturnToCraft
                || closeTo is not null;

            if (walksIntoDrone || (sweep && DroneDistance <= DroneSight && !(_at.Class == ContactClass.Cover && !moving && !recorder)))
            {
                var doing = walksIntoDrone ? "walking toward it"
                    : moving ? "as it moved"
                    : recorder ? (targetPlace?.Class == ContactClass.Objective
                        ? $"while the {Collector} was recording"
                        : $"while the {Collector} worked {LabelOf(_target)}")
                    : "in the open";
                var distance = walksIntoDrone ? Math.Min(DroneDistance, DroneSight) : DroneDistance;
                _spotted = $"Spotted by the {DroneName} at {distance} m, at {_at.Label}, {doing}.";
                _endingRule = winner is not null ? winner.Rule + 1 : recorder || closeTo is not null ? _targetRule : 0;
                Note(WalkStepKind.Spotted, _endingRule);
                _ended = OutcomeKind.Spotted;
                return true;
            }

            switch (winner?.Action.Kind)
            {
                case MissionActionKind.ReturnToCraft:
                    Say(RuleLine(winner.Rule));
                    _endingRule = winner.Rule + 1;
                    _returnedEmpty = !_recording;
                    Note(WalkStepKind.ReturnToCraft, _endingRule);
                    _ended = _recording ? OutcomeKind.Recorded : OutcomeKind.Stalled;
                    return true;
                case MissionActionKind.MoveToward when toward is not null:
                    var place = Places.First(p => p.Id == toward.Id);
                    if (!Spend()) return true;
                    Say(RuleLine(winner.Rule, place.Label));
                    _at = place;
                    Note(WalkStepKind.MoveTo, winner.Rule + 1);
                    return true;
            }

            if (closeTo is not null)
            {
                if (!Spend()) return true;
                Say($"{Collector} closes on {LabelOf(_target)}: the bot walks to {closeTo.Label}.");
                _at = closeTo;
                Note(WalkStepKind.MoveTo, _targetRule);
                return true;
            }

            if (recorder && _passing && !_recording && targetPlace?.Class == ContactClass.Objective)
            {
                Say($"{Collector} recorded {targetPlace.Label}.");
                _recording = true;
                Note(WalkStepKind.Record, _targetRule);
                return true;
            }

            return changed;
        }

        /// <summary>Takes one move from the walk's allowance, or ends the walk when it is spent.</summary>
        private bool Spend()
        {
            if (_moves < MaxMoves)
            {
                _moves++;
                return true;
            }

            _ranOut = true;
            _ended = OutcomeKind.Stalled;
            return false;
        }

        /// <summary>The target channel: the first TARGET that names something present takes it.</summary>
        private bool TargetChannel(List<Offer> offers)
        {
            Offer? winner = null;
            foreach (var offer in offers.Where(o => o.Action.Kind == MissionActionKind.Target))
            {
                var picked = Pick(offer.Action.Subject);
                if (picked is null)
                {
                    SayOnce($"{RuleLine(offer.Rule)}: no {Describe(offer.Action.Subject)} known.");
                    continue;
                }

                if (winner is null)
                {
                    winner = offer;
                    if (picked.Id == _target) continue;
                    _target = picked.Id;
                    _targetRule = offer.Rule + 1;
                    Say(RuleLine(offer.Rule, picked.Label));
                    return true;
                }

                if (offer.Rule != winner.Rule)
                    SayOnce($"Rule {offer.Rule + 1} wanted the target; rule {winner.Rule + 1} had it.");
            }

            return false;
        }

        private static string Verb(MissionAction action) => action.Kind switch
        {
            MissionActionKind.MoveToward => "move",
            MissionActionKind.HoldPosition => "hold position",
            _ => "return to the craft",
        };

        private static string Doing(MissionAction action) => action.Kind switch
        {
            MissionActionKind.MoveToward => "moving",
            MissionActionKind.HoldPosition => "holding position",
            _ => "returning",
        };

        private string LabelOf(string? id) =>
            id == Drone ? DroneName : Places.FirstOrDefault(p => p.Id == id)?.Label ?? $"[{id}]";

        /// <summary>The reading behind a distance condition, for its trace line, or null for any other.</summary>
        private string? Reading(MissionCondition? condition) =>
            condition is { Kind: MissionConditionKind.ContactDistance } && Pick(condition.Subject) is { } contact
                ? $"{contact.Label} at {contact.Distance} m"
                : null;

        /// <summary>
        /// The contact a subject picks from where the bot stands now, or null when nothing of its
        /// class is known. Places are on the site's map and always known; the drone only inside the
        /// sensor's range; this site has no resource and no other crew.
        /// </summary>
        private Contact? Pick(MissionSubject? subject)
        {
            if (subject is null) return null;

            var candidates = subject.Class == ContactClass.Hostile
                ? DroneDetected ? new[] { new Contact(Drone, DroneName, DroneDistance, ContactClass.Hostile) } : Array.Empty<Contact>()
                : Places
                    .Where(p => p.Class == subject.Class)
                    .Select(p => new Contact(p.Id, p.Label, Math.Abs(p.Metres - _at.Metres), subject.Class))
                    .ToArray();

            Contact? best = null;
            foreach (var one in candidates)
            {
                // Strictly better only, so of equal distances the first in the list is kept.
                if (best is null
                    || (subject.Selector == MissionSelector.Nearest ? one.Distance < best.Distance : one.Distance > best.Distance))
                    best = one;
            }

            return best;
        }

        private bool Holds(MissionCondition? condition)
        {
            if (condition is null) return true;
            switch (condition.Kind)
            {
                case MissionConditionKind.ContactDistance:
                    if (Pick(condition.Subject) is not { } contact) return false;
                    var holds = Compare(contact.Distance, condition.Comparison, condition.Value);
                    if (holds && contact.Class == ContactClass.Hostile) _firedOnHostile = true;
                    return holds;
                case MissionConditionKind.SelfHolds:
                    var count = condition.Cargo == Recording && _recording ? 1 : 0;
                    return condition.Cargo is not null && Compare(count, condition.Comparison, condition.Value);
                default:
                    return false;
            }
        }

        private void Collect(IReadOnlyList<MissionStatement> statements, int rule, List<Offer> offers)
        {
            foreach (var statement in statements)
            {
                switch (statement)
                {
                    case MissionAction action:
                        offers.Add(new Offer(rule, action));
                        break;
                    case MissionBranch branch:
                        var arm = branch.Arms.FirstOrDefault(a => Holds(a.When));
                        if (arm is not null) Collect(arm.Then, rule, offers);
                        else if (branch.Otherwise is not null) Collect(branch.Otherwise, rule, offers);
                        break;
                }
            }
        }

        private MissionOutcome Finish()
        {
            var kind = _ended!.Value;
            switch (kind)
            {
                case OutcomeKind.Spotted:
                    // Who saw the bot, from how far, where and doing what: the instruments, never the
                    // answer. The second sentence is true only of a program that did not react at
                    // all; one that did has its hold and its letting go in the lines above.
                    Say(_firedOnHostile ? _spotted! : $"{_spotted} No rule fired on a hostile.");
                    return new MissionOutcome(kind, $"Spotted by the {DroneName}: nothing recorded", _trace);
                case OutcomeKind.Recorded:
                    Say("Recorded clean and carried home.");
                    return new MissionOutcome(kind, "Recording made", _trace);
                default:
                    // Home without a recording is a rule's doing and names it; the rest are a walk
                    // that stopped, worded by what the bot was doing when it did.
                    var target = Places.FirstOrDefault(p => p.Id == _target);
                    if (_ranOut)
                        Say($"The work span ran out after {MaxMoves} moves.");
                    else if (_returnedEmpty)
                        Say($"Rule {_endingRule} sent the bot home without a recording.");
                    else if (_recording)
                        Say("The bot held the recording and no rule brought it home.");
                    else if (_holding)
                        Say($"The bot held position at {_at.Label}, and nothing was recorded.");
                    else if (_target is null)
                        Say($"No rule gave the bot a target, and the {Collector} recorded nothing.");
                    else if (target?.Class != ContactClass.Objective)
                        Say($"The {Collector} worked {LabelOf(_target)}, which is not an objective, and recorded nothing.");
                    else
                        Say($"Nothing passed {target.Label} while the {Collector} was on it.");
                    return new MissionOutcome(kind, "Nothing recorded", _trace);
            }
        }
    }
}
