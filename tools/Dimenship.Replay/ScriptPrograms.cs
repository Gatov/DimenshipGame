using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Replay;

/// <summary>
/// The two programs a script may set a factory on that no catalog ships
/// (<c>docs/superpowers/specs/2026-12-25-tasks-book-their-material-design.md</c>, "Tests and tools"): the design's own
/// that makes the parts of its queued work, and the same with a line for what the other facilities lack.
/// <para>
/// A demand is one job, and no shipped program makes the parts it takes, so a long replay either lists every part as a
/// demand of its own or runs on one of these. They are records and not content, because a program in the catalog is one
/// the player is given, and finding this one is the player's to do. The kernel's tests hold the same two
/// (<c>SpecPrograms</c>), which a tool cannot reference; <c>TheProgramsTheToolHolds_ReadAsTheDesignWritesThem</c> keeps
/// both to the design's text.
/// </para>
/// </summary>
public static class ScriptPrograms
{
    private static readonly ItemId Module = new("module");
    private static readonly ItemId Component = new("component");

    /// <summary>The names a script gives them, in the order an error lists them.</summary>
    public static IReadOnlyList<string> Names { get; } = new[] { "makes_its_parts", "answers_needs" };

    /// <summary>The program of a name, or null for any other.</summary>
    public static FacilityProgram? Named(string name) => name switch
    {
        "makes_its_parts" => new(new ProgramId(name), "Makes its parts", FacilityType.Factory, new[]
        {
            QueueFirst,
            new ProgramRule("Modules", new RuleStep[] { MakeIf(Fact.JobLacksMaterial, Module) }),
            new ProgramRule("Components", new RuleStep[] { MakeIf(Fact.JobLacksMaterial, Component) }),
            LoadForIt,
        }),
        "answers_needs" => new(new ProgramId(name), "Answers needs", FacilityType.Factory, new[]
        {
            QueueFirst,
            new ProgramRule("Modules", new RuleStep[] { MakeIf(Fact.JobLacksMaterial, Module), MakeIf(Fact.HasNoJob, Module) }),
            new ProgramRule("Components", new RuleStep[] { MakeIf(Fact.JobLacksMaterial, Component), MakeIf(Fact.HasNoJob, Component) }),
            LoadForIt,
        }),
        _ => null,
    };

    private static ProgramRule QueueFirst => new("Queue", new RuleStep[]
    {
        If(new FactHolds(Fact.HasNoJob), If(new FactHolds(Fact.HasOrderedWork), new TakeOrderedWork(JobSize.FullRuns(1)))),
    });

    private static ProgramRule LoadForIt => new("Load for it", new RuleStep[]
    {
        If(new FactHolds(Fact.JobNeedsMaterial), new LoadJob(null)),
    });

    /// <summary>What is needed of a part, five full runs at the most, while the fact holds.</summary>
    private static Branch MakeIf(Fact fact, ItemId part) => If(new FactHolds(fact),
        If(new NeedIs(part, Comparison.GreaterThan, 0), new SetJob(part, new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 5))));

    private static Branch If(RuleCondition condition, RuleStep then) => new(condition, new[] { then }, null);
}
