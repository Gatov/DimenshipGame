namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What a rule's condition reads at a mission site, in the general vocabulary of the programming
/// review (<c>docs/reviews/2026-12-15-programming-conditions-and-actions-review.md</c>): a condition
/// reads an instrument and never names an actor of the scenario. <see cref="Other"/> is every block
/// the Programs mock can author that has no meaning at a mission site (a power or production
/// condition, say), and it is its own member so that a program mixing domains still resolves: the
/// resolver treats it as a condition that never holds, rather than throwing on a block it was never
/// taught.
/// <para>
/// Written by name, never by number (<see cref="DemoCheckpointFile"/>), and the file that writes it is
/// versioned, which is why the situation-specific members this replaced (<c>PatrolInRange</c> and its
/// kin) were removed rather than kept as words a file could read and no block could author. New
/// members are appended.
/// </para>
/// </summary>
public enum MissionConditionKind
{
    /// <summary><c>&lt;selector&gt; &lt;class&gt; distance &lt;comparison&gt; &lt;n&gt; m</c>.</summary>
    ContactDistance,

    /// <summary><c>SELF holds &lt;cargo&gt; &lt;comparison&gt; &lt;n&gt;</c>.</summary>
    SelfHolds,

    Other,
}

/// <summary>
/// What a rule's action does in the field: each verb operates a capability, and none names a
/// fitting's effect. There is no <c>Record</c>: the Evidence Collector records whatever the bot
/// targets, because a fitting works the bot's target and never picks one (the review's owner's
/// answer 7). <see cref="Other"/> is every action with no meaning at a mission site; it does nothing,
/// and says so in the trace. Written by name, as <see cref="MissionConditionKind"/> is; new members
/// are appended.
/// </summary>
public enum MissionActionKind { Target, MoveToward, HoldPosition, ReturnToCraft, Other }

/// <summary>Which of the contacts of a class a subject picks. Appended to, never inserted into.</summary>
public enum MissionSelector { Nearest, Farthest }

/// <summary>
/// The closed list of contact classes. A site assigns each of its contacts one class and cannot
/// invent one, which is what keeps content from adding a block (the review's Proposal 1).
/// Appended to, never inserted into.
/// </summary>
public enum ContactClass { Hostile, Resource, Objective, Cover, Crew }

/// <summary>How a reading is compared with a rule's number. The six the vessel blocks offer.</summary>
public enum MissionComparison { LessThan, LessOrEqual, Equal, NotEqual, GreaterOrEqual, GreaterThan }

/// <summary>
/// One subject of a sentence: a selector over a class (<c>NEAREST HOSTILE</c>). A subject with
/// nothing of its class present has no answer, and the condition reading it is false and the verb
/// naming it does nothing (the review's admission check 3).
/// </summary>
public sealed record MissionSubject(MissionSelector Selector, ContactClass Class);

/// <summary>
/// One condition, neutral of the mock that authored it. <see cref="Subject"/> is read by
/// <see cref="MissionConditionKind.ContactDistance"/> and <see cref="Cargo"/> by
/// <see cref="MissionConditionKind.SelfHolds"/>; null where read is a condition that never holds, so
/// a half-filled block cannot match by accident. <see cref="Value"/> is whole metres for a distance and
/// a count for a cargo.
/// </summary>
public sealed record MissionCondition(
    MissionConditionKind Kind,
    MissionSubject? Subject = null,
    MissionComparison Comparison = MissionComparison.LessThan,
    int Value = 0,
    string? Cargo = null);

/// <summary>
/// One thing a rule does, or a branch between several. The base type is closed in practice to
/// <see cref="MissionAction"/> and <see cref="MissionBranch"/>, so the resolver's switch over them
/// is exhaustive.
/// </summary>
public abstract record MissionStatement;

/// <summary>
/// One action. <see cref="Subject"/> is what a <see cref="MissionActionKind.Target"/> or a
/// <see cref="MissionActionKind.MoveToward"/> names, and unused by every other kind.
/// </summary>
public sealed record MissionAction(MissionActionKind Kind, MissionSubject? Subject = null) : MissionStatement;

/// <summary>One <c>IF</c> or <c>ELSE IF</c> arm of a branch: a condition and what runs when it holds.</summary>
public sealed record MissionArm(MissionCondition When, IReadOnlyList<MissionStatement> Then);

/// <summary>
/// A branch: the first arm whose condition holds runs, else <see cref="Otherwise"/> (null when the
/// branch has no <c>ELSE</c>, which then does nothing).
/// </summary>
public sealed record MissionBranch(IReadOnlyList<MissionArm> Arms, IReadOnlyList<MissionStatement>? Otherwise) : MissionStatement;

/// <summary>
/// One rule of a program. A null <see cref="When"/> always holds, which is how an unconditional
/// rule is written without inventing a condition kind.
/// <para>
/// <see cref="Priority"/> is the number on the rule's header in the Programs mock. When two rules
/// that hold both want one channel of the bot (its target, or its movement), the higher priority
/// wins it, and list position breaks a tie (<see cref="CorridorWatch"/>). The canvas offers the field
/// on every rule, and a field that offered a lever the resolver ignored would let a player raise a
/// hold rule above a rule that walks the bot away, watch it walk away anyway, and be told by the
/// trace that nothing held it.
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
