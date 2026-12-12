namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What a rule's condition asks of the field. <see cref="Other"/> is every block the Programs mock
/// can author that has no meaning at a mission site (a power or production condition, say), and
/// it is its own member so that a program mixing domains still resolves: the resolver treats it as
/// a condition that never holds, rather than throwing on a block it was never taught. Members are
/// appended, never inserted.
/// </summary>
public enum MissionConditionKind { AtWaypoint, PatrolInRange, HoldingSample, Other }

/// <summary>
/// What a rule's action does in the field. <see cref="Other"/> is every action with no meaning at
/// a mission site; it does nothing, and says so in the trace. Members are appended, never inserted.
/// </summary>
public enum MissionActionKind { MoveTo, WaitForPatrol, TakeSample, ReturnToCraft, Other }

/// <summary>
/// One condition, neutral of the mock that authored it. <see cref="Waypoint"/> is a waypoint id and
/// is meaningful only to <see cref="MissionConditionKind.AtWaypoint"/>; null there is a condition
/// that never holds, so a half-filled block cannot match by accident.
/// </summary>
public sealed record MissionCondition(MissionConditionKind Kind, string? Waypoint = null);

/// <summary>
/// One thing a rule does, or a branch between several. The base type is closed in practice to
/// <see cref="MissionAction"/> and <see cref="MissionBranch"/>, so the resolver's switch over them
/// is exhaustive.
/// </summary>
public abstract record MissionStatement;

/// <summary>One action. <see cref="Waypoint"/> is the destination of a <see cref="MissionActionKind.MoveTo"/> and unused by every other kind.</summary>
public sealed record MissionAction(MissionActionKind Kind, string? Waypoint = null) : MissionStatement;

/// <summary>One <c>IF</c> or <c>ELSE IF</c> arm of a branch: a condition and what runs when it holds.</summary>
public sealed record MissionArm(MissionCondition When, IReadOnlyList<MissionStatement> Then);

/// <summary>
/// A branch: the first arm whose condition holds runs, else <see cref="Otherwise"/> (null when the
/// branch has no <c>ELSE</c>, which then does nothing).
/// </summary>
public sealed record MissionBranch(IReadOnlyList<MissionArm> Arms, IReadOnlyList<MissionStatement>? Otherwise) : MissionStatement;

/// <summary>
/// One rule of a program. A null <see cref="When"/> always holds, which is how an unconditional
/// rule is written without inventing a fifth condition kind.
/// <para>
/// <see cref="Priority"/> is the number on the rule's header in the Programs mock, and a higher one
/// is considered first (<see cref="ArchiveRetrieval"/> breaks a tie by list position). It is
/// appended last and defaults to zero so every program written before it keeps its meaning. The
/// canvas offers the field on every rule, and a field that offered a lever the resolver ignored
/// would let a player raise a patrol rule to 100, watch the sample burn anyway, and be told by the
/// trace that nothing was done about the patrol.
/// </para>
/// </summary>
public sealed record MissionRule(
    MissionCondition? When,
    IReadOnlyList<MissionStatement> Then,
    int Priority = 0);

/// <summary>
/// A bot's mission program as the resolver reads it: an ordered list of rules and nothing else.
/// It is deliberately not the Programs mock's draft. The mock's model lives in the Godot assembly
/// and is mutable; the real program runtime will move to the kernel as records, and a resolver
/// that read the draft would make the mock the runtime by the back door.
/// </summary>
public sealed record MissionProgram(IReadOnlyList<MissionRule> Rules);
