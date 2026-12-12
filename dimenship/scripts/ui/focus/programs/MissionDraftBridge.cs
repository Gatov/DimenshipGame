using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.ShellModel.Demo;

namespace Dimenship.Ui;

/// <summary>
/// The one place a Programs mock draft and a <see cref="MissionProgram"/> are converted into each
/// other, and the only code that knows both shapes.
/// <para>
/// The bridge exists so the mock can stay a mock. <see cref="ArchiveRetrieval.Resolve"/> reads a
/// neutral <see cref="MissionProgram"/> and never a <see cref="ProgramDraft"/>, because a resolver
/// that read the draft would make the mutable, unsaved editor model the runtime by the back door.
/// The draft lives in the Godot assembly and the neutral records in <c>Dimenship.ShellModel</c>,
/// and this static class is the whole of the coupling between them. It executes nothing.
/// </para>
/// </summary>
public static class MissionDraftBridge
{
    /// <summary>
    /// A draft of <paramref name="program"/>, every slot at the value the program names. The
    /// descriptive fields the mock carries (<c>Tier</c>, <c>Reliability</c>, <c>Version</c>) get
    /// neutral defaults the caller overwrites: a neutral program has no such things to convert.
    /// <para>
    /// Refuses a program holding an <c>Other</c> kind. <c>Other</c> is what <see cref="ToMission"/>
    /// writes for a block with no meaning at a site, and it has no block to come back as; guessing
    /// one would turn a program into a different program in silence.
    /// </para>
    /// </summary>
    public static ProgramDraft ToDraft(
        MissionProgram program,
        string name = "Mission Program",
        string description = "",
        string scope = "Evidence Bot",
        string? key = null)
    {
        var draft = new ProgramDraft
        {
            Key = key,
            Name = name,
            Description = description,
            Scope = scope,
            Tier = "Basic",
            Reliability = "Experimental",
            Version = "v0.1",
            RuleLimit = 6,
        };

        foreach (var rule in program.Rules)
        {
            var made = new RuleDraft(rule.When is null ? null : DraftOf(rule.When)) { Priority = rule.Priority };
            made.Then.AddRange(rule.Then.Select(DraftOf));
            draft.Rules.Add(made);
        }

        return draft;
    }

    /// <summary>
    /// The neutral program a draft stands for, as it is right now. Built fresh on every call: every
    /// list is a new array, never a view of the draft's own mutable list. The director captures the
    /// program the craft launches with, and a captured program that aliased a draft list would
    /// change when the presenter edited the draft after the launch, so the outcome would stop being
    /// a function of what was sent.
    /// <para>
    /// A kind with no meaning at a mission site (a power or production block) becomes
    /// <see cref="MissionConditionKind.Other"/> or <see cref="MissionActionKind.Other"/>, which the
    /// resolver treats as never holding and as doing nothing.
    /// </para>
    /// </summary>
    public static MissionProgram ToMission(ProgramDraft draft) => new(
        draft.Rules
            .Select(rule => new MissionRule(
                rule.When is null ? null : MissionOf(rule.When),
                MissionOf(rule.Then),
                rule.Priority))
            .ToArray());

    private static IReadOnlyList<MissionStatement> MissionOf(IEnumerable<StatementDraft> body) =>
        body.Select(MissionOf).ToArray();

    private static MissionStatement MissionOf(StatementDraft statement) => statement switch
    {
        CommandDraft command => MissionOf(command),
        BranchDraft branch => new MissionBranch(
            branch.Arms
                .Select(arm => new MissionArm(MissionOf(arm.When), MissionOf(arm.Then)))
                .ToArray(),
            branch.Otherwise is null ? null : MissionOf(branch.Otherwise)),
        _ => new MissionAction(MissionActionKind.Other),
    };

    private static MissionAction MissionOf(CommandDraft command) => command.Kind switch
    {
        ActionKind.MoveTo => new MissionAction(MissionActionKind.MoveTo, WaypointOf(command.Slots)),
        ActionKind.WaitForPatrol => new MissionAction(MissionActionKind.WaitForPatrol),
        ActionKind.TakeSample => new MissionAction(MissionActionKind.TakeSample),
        ActionKind.ReturnToCraft => new MissionAction(MissionActionKind.ReturnToCraft),
        _ => new MissionAction(MissionActionKind.Other),
    };

    private static MissionCondition MissionOf(ConditionDraft condition) => condition.Kind switch
    {
        ConditionKind.AtWaypoint => new MissionCondition(
            MissionConditionKind.AtWaypoint, WaypointOf(condition.Slots)),
        ConditionKind.PatrolInRange => new MissionCondition(MissionConditionKind.PatrolInRange),
        ConditionKind.HoldingSample => new MissionCondition(MissionConditionKind.HoldingSample),
        _ => new MissionCondition(MissionConditionKind.Other),
    };

    /// <summary>
    /// The waypoint a block's first slot names, or null when it names none. Null rather than an
    /// empty string, so the resolver's "a half-filled block cannot match by accident" holds.
    /// </summary>
    private static string? WaypointOf(IReadOnlyList<SlotValue> slots) =>
        slots.Count > 0 && slots[0].Id.Length > 0 ? slots[0].Id : null;

    private static StatementDraft DraftOf(MissionStatement statement) => statement switch
    {
        MissionAction action => DraftOf(action),
        MissionBranch branch => DraftOf(branch),
        _ => throw new ArgumentException(
            $"A {statement.GetType().Name} has no block in the Programs mock.", nameof(statement)),
    };

    private static CommandDraft DraftOf(MissionAction action)
    {
        var kind = action.Kind switch
        {
            MissionActionKind.MoveTo => ActionKind.MoveTo,
            MissionActionKind.WaitForPatrol => ActionKind.WaitForPatrol,
            MissionActionKind.TakeSample => ActionKind.TakeSample,
            MissionActionKind.ReturnToCraft => ActionKind.ReturnToCraft,
            _ => throw new ArgumentException(
                $"A mission action of kind {action.Kind} has no block in the Programs mock.",
                nameof(action)),
        };

        var command = ProgramVocabulary.NewCommand(kind);
        if (kind == ActionKind.MoveTo && action.Waypoint is not null)
        {
            command.Slots[0].Id = action.Waypoint;
        }

        return command;
    }

    private static BranchDraft DraftOf(MissionBranch branch)
    {
        if (branch.Arms.Count == 0)
        {
            throw new ArgumentException("A branch with no arms has no IF to lead it.", nameof(branch));
        }

        var made = new BranchDraft(DraftOf(branch.Arms[0].When));
        made.Arms[0].Then.AddRange(branch.Arms[0].Then.Select(DraftOf));

        foreach (var arm in branch.Arms.Skip(1))
        {
            var next = new BranchArmDraft(DraftOf(arm.When));
            next.Then.AddRange(arm.Then.Select(DraftOf));
            made.Arms.Add(next);
        }

        if (branch.Otherwise is not null)
        {
            made.Otherwise = branch.Otherwise.Select(DraftOf).ToList();
        }

        return made;
    }

    private static ConditionDraft DraftOf(MissionCondition condition)
    {
        var kind = condition.Kind switch
        {
            MissionConditionKind.AtWaypoint => ConditionKind.AtWaypoint,
            MissionConditionKind.PatrolInRange => ConditionKind.PatrolInRange,
            MissionConditionKind.HoldingSample => ConditionKind.HoldingSample,
            _ => throw new ArgumentException(
                $"A mission condition of kind {condition.Kind} has no block in the Programs mock.",
                nameof(condition)),
        };

        var made = ProgramVocabulary.NewCondition(kind);
        if (kind == ConditionKind.AtWaypoint && condition.Waypoint is not null)
        {
            made.Slots[0].Id = condition.Waypoint;
        }

        return made;
    }
}
