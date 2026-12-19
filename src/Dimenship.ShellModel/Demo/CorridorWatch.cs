using Dimenship.Core.Programs;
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
/// One thing the bot did: the kind, where it stood afterwards (the place and its metres from the
/// craft, so the animation can size a walk without a second copy of the corridor's map), and the
/// on-screen number of the rule (list position plus one) behind it. A step the Evidence Collector took by itself (walking into
/// reach, recording) names the rule that gave the bot its target, and a spotting the rule in charge
/// of what the bot was doing, or zero when no rule was.
/// </summary>
/// <remarks>
/// A step is recorded only when the bot changes or the walk ends, so a mission animation laid out
/// from these steps shows what happened and nothing the program merely attempted.
/// <para>
/// A <see cref="WalkStepKind.HoldPosition"/> carries <see cref="DroneReleasedAt"/>, where the drone
/// was, in metres from the craft, when the hold let go during its sweep: null for a hold still held
/// when the walk ended, or let go while the drone was at its dock, which the sweep does not time. The animation ends the wait there, on the drone's way home, so the bot comes out of hiding
/// once the drone has gone as far as the program waited for and not as the drone turns to go. A
/// wait drawn to end as the drone left its watch had the bot record with the drone still a few
/// pixels off, and a viewer could not see why the second trip was not spotted.
/// </para>
/// </remarks>
public sealed record WalkStep(WalkStepKind Kind, string Waypoint, int Rule, int Metres, int? DroneReleasedAt = null);

/// <summary>
/// A walk's outcome and the steps behind it. The steps are what the animation plays and the outcome
/// is what it came to, both from one walk, so the two can never disagree.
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

    /// <summary>
    /// The kernel's comparisons with the words a block shows them in. The Programs mock's comparison
    /// dropdown is built from this list and the trace reads it lowercased, so a block and the debrief
    /// cannot word one comparison two ways.
    /// </summary>
    public static IReadOnlyList<(Comparison Id, string Label)> Comparisons { get; } = new[]
    {
        (Comparison.LessThan, "Less Than"),
        (Comparison.LessOrEqual, "At Most"),
        (Comparison.Equal, "Equals"),
        (Comparison.NotEqual, "Not Equals"),
        (Comparison.GreaterOrEqual, "At Least"),
        (Comparison.GreaterThan, "Greater Than"),
    };

    /// <summary>The place an id names, or null for one the corridor does not have.</summary>
    public static Place? PlaceOf(string? id) => Places.FirstOrDefault(p => p.Id == id);

    /// <summary>What a bot can carry home from this site, for the mock's cargo slot.</summary>
    public static IReadOnlyList<(string Id, string Label)> Cargo { get; } = new[] { (Recording, "Recording") };

    /// <summary>
    /// A program that reads no hostile: target the objective, and come home holding a recording. The
    /// Evidence Collector walks the bot into reach and records, and the drone sees it do so. Kept as
    /// the case <see cref="Uploaded"/> is measured against; no trip flies it.
    /// </summary>
    public static MissionProgram Preset { get; } = new(new[]
    {
        new MissionRule(null, new MissionStatement[] { new MissionAction(MissionActionKind.Target, Subject(ContactClass.Objective)) }, 10),
        new MissionRule(
            new MissionCondition(MissionConditionKind.SelfHolds, Comparison: Comparison.GreaterOrEqual, Value: 1, Cargo: Recording),
            new MissionStatement[] { new MissionAction(MissionActionKind.ReturnToCraft) },
            50),
    });

    /// <summary>
    /// Hold position while the nearest hostile is within 25 m. It holds before the drone, which sees
    /// 20 m, can see the bot in the pillar's shadow.
    /// </summary>
    public static MissionRule HoldWhileHostileNear { get; } = new(
        new MissionCondition(MissionConditionKind.ContactDistance, Subject(ContactClass.Hostile), Comparison.LessThan, 25),
        new MissionStatement[] { new MissionAction(MissionActionKind.HoldPosition) });

    /// <summary>
    /// The mission every evidence bot is sent with: <see cref="Preset"/> and
    /// <see cref="HoldWhileHostileNear"/>. The bot hides while the Security Drone passes, records the
    /// cleaner and comes home, every time (<c>2026-12-19-demo-wins-mara-over-design.md</c>, Decision 6).
    /// Evidence missions are pre-coded, so nothing offers the player another; issue #95 replaces this
    /// and the walk behind it with one authored trip.
    /// </summary>
    public static MissionProgram Uploaded { get; } = new(Preset.Rules.Append(HoldWhileHostileNear).ToList());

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

    private static string Words(Comparison comparison) =>
        Comparisons.First(c => c.Id == comparison).Label.ToLowerInvariant();

    private static bool Compare(int reading, Comparison comparison, int value) => comparison switch
    {
        Comparison.LessThan => reading < value,
        Comparison.LessOrEqual => reading <= value,
        Comparison.Equal => reading == value,
        Comparison.NotEqual => reading != value,
        Comparison.GreaterOrEqual => reading >= value,
        _ => reading > value,
    };

    private static string Describe(MissionSubject? subject) => subject is null
        ? "[?]"
        : $"{Selectors.First(s => s.Id == subject.Selector).Label} {Classes.First(c => c.Id == subject.Class).Label}".ToLowerInvariant();

    private static string CargoLabel(string? cargo) => cargo is null
        ? "[?]"
        : Cargo.FirstOrDefault(c => c.Id == cargo).Label?.ToLowerInvariant() ?? $"[{cargo}]";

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

    /// <summary>Which of the three kinds of moment the rules are read at.</summary>
    private enum MomentKind { Quiet, Sweep, Pass }

    /// <summary>
    /// A contact the bot knows at this moment, with its distance from the bot: a place on the map
    /// (<see cref="Place"/> set), or the drone inside the sensor's range (no place, because it moves).
    /// One list of these is what every subject picks from, so no reading asks which kind it has.
    /// </summary>
    private sealed record Contact(string Id, string Label, int Distance, ContactClass Class, Place? Place);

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
        private string _targetLabel = "";
        private int _targetRule;
        private bool _recording;
        private bool _swept;
        private bool _holding;
        private bool _droneKnown;
        private bool _firedOnHostile;
        private int _moves;
        private int _drone = DroneDock;
        private OutcomeKind? _ended;

        /// <summary>The trace's last line, written where the walk ended; null for a walk that ran out of things to do.</summary>
        private string? _closing;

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
                        Moment(MomentKind.Sweep, position);
                        if (_ended is not null) break;
                    }

                    _swept = true;
                    _droneKnown = false;
                    if (_ended is not null) break;

                    Moment(MomentKind.Pass);
                    continue;
                }

                if (!Moment(MomentKind.Quiet)) _ended = OutcomeKind.Stalled;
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

        private void Note(WalkStepKind kind, int rule) => _steps.Add(new WalkStep(kind, _at.Id, rule, _at.Metres));

        /// <summary>Marks the latest hold with where the drone is as it lets go.</summary>
        private void Released()
        {
            var hold = _steps.FindLastIndex(s => s.Kind == WalkStepKind.HoldPosition);
            if (hold >= 0)
            {
                _steps[hold] = _steps[hold] with { DroneReleasedAt = _drone };
            }
        }

        private string RuleLine(int index, string? reading = null)
        {
            var rule = _program.Rules[index];
            var line = $"Rule {index + 1} · {Describe(rule.When)} → {Describe(rule.Then)}";
            return reading is null ? line : $"{line}: {reading}";
        }

        /// <summary>Every contact the bot knows now: the classed places of the map, always, and the drone while the sensor has it.</summary>
        private IEnumerable<Contact> Known()
        {
            foreach (var place in Places)
                if (place.Class is { } of)
                    yield return new Contact(place.Id, place.Label, Math.Abs(place.Metres - _at.Metres), of, place);

            if (DroneDetected)
                yield return new Contact(Drone, DroneName, DroneDistance, ContactClass.Hostile, null);
        }

        /// <summary>One moment: the bot reads, its rules claim its channels, it acts, and in a sweep the drone looks. Answers whether anything changed.</summary>
        private bool Moment(MomentKind kind, int drone = DroneDock)
        {
            _drone = drone;
            var changed = false;

            if (DroneDetected && !_droneKnown) Say($"{DroneName} detected at {DroneDistance} m.");
            _droneKnown = DroneDetected;

            if (_target is not null && Known().All(c => c.Id != _target))
            {
                Say($"{_targetLabel} out of sensor range: the target is lost.");
                _target = null;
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
                    // Toward where it already stands is nothing to do, and leaves the channel free.
                    subject = Claimant(offer);
                    if (subject is null || subject.Distance == 0) continue;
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
                if (kind == MomentKind.Sweep) Released();
                changed = true;
            }

            if (holds && !_holding)
            {
                Say(RuleLine(winner!.Rule, Reading(_program.Rules[winner.Rule].When)));
                _holding = true;
                Note(WalkStepKind.HoldPosition, winner.Rule + 1);
                changed = true;
            }

            // With its movement free and not holding, the bot's Evidence Collector works the target:
            // it walks the bot to the nearest place in reach first (there always is one, the target
            // itself), then records.
            var collecting = winner is null && _target is not null;
            var targetPlace = PlaceOf(_target);
            var closeTo = collecting && targetPlace is not null && Math.Abs(targetPlace.Metres - _at.Metres) > RecorderReach
                ? Places
                    .Where(p => Math.Abs(p.Metres - targetPlace.Metres) <= RecorderReach)
                    .OrderBy(p => Math.Abs(p.Metres - _at.Metres))
                    .First()
                : null;
            var recorder = collecting && closeTo is null;

            // A contact with no place moves, so walking toward it is walking into its sight.
            var walksIntoIt = toward is { Place: null };
            var moving = winner?.Action.Kind is MissionActionKind.MoveToward or MissionActionKind.ReturnToCraft
                || closeTo is not null;
            var hidden = _at.Class == ContactClass.Cover && !moving && !recorder;

            if (walksIntoIt || (kind == MomentKind.Sweep && DroneDistance <= DroneSight && !hidden))
            {
                var doing = walksIntoIt ? "walking toward it"
                    : moving ? "as it moved"
                    : recorder ? (targetPlace?.Class == ContactClass.Objective
                        ? $"while the {Collector} was recording"
                        : $"while the {Collector} worked {_targetLabel}")
                    : "in the open";
                var distance = walksIntoIt ? Math.Min(toward!.Distance, DroneSight) : DroneDistance;
                var spotted = $"Spotted by the {DroneName} at {distance} m, at {_at.Label}, {doing}.";
                // The second sentence is true only of a program that did not react at all; one that
                // did has its hold and its letting go in the lines above.
                _closing = _firedOnHostile ? spotted : $"{spotted} No rule fired on a hostile.";
                Note(WalkStepKind.Spotted, winner is not null ? winner.Rule + 1 : collecting ? _targetRule : 0);
                _ended = OutcomeKind.Spotted;
                return true;
            }

            switch (winner?.Action.Kind)
            {
                case MissionActionKind.ReturnToCraft:
                    Say(RuleLine(winner.Rule));
                    Note(WalkStepKind.ReturnToCraft, winner.Rule + 1);
                    _closing = _recording
                        ? "Recorded clean and carried home."
                        : $"Rule {winner.Rule + 1} sent the bot home without a recording.";
                    _ended = _recording ? OutcomeKind.Recorded : OutcomeKind.Stalled;
                    return true;
                case MissionActionKind.MoveToward:
                    if (!Spend()) return true;
                    Say(RuleLine(winner.Rule, toward!.Label));
                    _at = toward.Place!;
                    Note(WalkStepKind.MoveTo, winner.Rule + 1);
                    return true;
            }

            if (closeTo is not null)
            {
                if (!Spend()) return true;
                Say($"{Collector} closes on {_targetLabel}: the bot walks to {closeTo.Label}.");
                _at = closeTo;
                Note(WalkStepKind.MoveTo, _targetRule);
                return true;
            }

            if (recorder && kind == MomentKind.Pass && !_recording && targetPlace?.Class == ContactClass.Objective)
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

            _closing = $"The work span ran out after {MaxMoves} moves.";
            _ended = OutcomeKind.Stalled;
            return false;
        }

        /// <summary>
        /// What an offer's subject picks, or null, said once in the trace, when nothing of its class
        /// is known. Both channels ask it, so a claim is checked one way.
        /// </summary>
        private Contact? Claimant(Offer offer)
        {
            var picked = Pick(offer.Action.Subject);
            if (picked is null) SayOnce($"{RuleLine(offer.Rule)}: no {Describe(offer.Action.Subject)} known.");
            return picked;
        }

        /// <summary>The target channel: the first TARGET that names something known takes it.</summary>
        private bool TargetChannel(List<Offer> offers)
        {
            int? winner = null;
            foreach (var offer in offers.Where(o => o.Action.Kind == MissionActionKind.Target))
            {
                if (Claimant(offer) is not { } picked) continue;

                if (winner is null)
                {
                    winner = offer.Rule;
                    if (picked.Id == _target) continue;
                    _target = picked.Id;
                    _targetLabel = picked.Label;
                    _targetRule = offer.Rule + 1;
                    Say(RuleLine(offer.Rule, picked.Label));
                    return true;
                }

                if (offer.Rule != winner)
                    SayOnce($"Rule {offer.Rule + 1} wanted the target; rule {winner + 1} had it.");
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

        /// <summary>The reading behind a distance condition, for its trace line, or null for any other.</summary>
        private string? Reading(MissionCondition? condition) =>
            condition is { Kind: MissionConditionKind.ContactDistance } && Pick(condition.Subject) is { } contact
                ? $"{contact.Label} at {contact.Distance} m"
                : null;

        /// <summary>
        /// The known contact a subject picks from where the bot stands now, or null when nothing of
        /// its class is known (this site has no resource and no other crew).
        /// </summary>
        private Contact? Pick(MissionSubject? subject)
        {
            if (subject is null) return null;

            Contact? best = null;
            foreach (var one in Known().Where(c => c.Class == subject.Class))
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
            Say(_closing ?? Stall());
            return new MissionOutcome(kind, kind switch
            {
                OutcomeKind.Spotted => $"Spotted by the {DroneName}: nothing recorded",
                OutcomeKind.Recorded => "Recording made",
                _ => "Nothing recorded",
            }, _trace);
        }

        /// <summary>A walk that stopped by itself, worded by what the bot was doing when it did.</summary>
        private string Stall()
        {
            if (_recording) return "The bot held the recording and no rule brought it home.";
            if (_holding) return $"The bot held position at {_at.Label}, and nothing was recorded.";
            if (_target is null) return $"No rule gave the bot a target, and the {Collector} recorded nothing.";
            var target = PlaceOf(_target);
            return target?.Class != ContactClass.Objective
                ? $"The {Collector} worked {_targetLabel}, which is not an objective, and recorded nothing."
                : $"Nothing passed {target.Label} while the {Collector} was on it.";
        }
    }
}
