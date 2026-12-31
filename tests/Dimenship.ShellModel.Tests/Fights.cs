using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Fights at the shipped ship wreck, worked out by the kernel's own rules, as <see cref="Runs"/> has trips to the Rift. The numbers there are
/// tuned and will be again, so a test looks through <see cref="Trips"/> for the fight that shows what it asks about and fails by name when none does.
/// </summary>
internal static class Fights
{
    public static readonly StratumId ShipWreck = new("ship_wreck");
    public static readonly PurposeId Fighting = new("combat");

    public static StratumDefinition Site => Vessel.Catalog.Stratum(ShipWreck)!;

    public static FacilityProgram Fighter => Vessel.Catalog.Program(new ProgramId("basic_fighter"))!;

    /// <summary>The shipped fighter less its first rule, so it never leaves a fight for the craft.</summary>
    public static FacilityProgram ToTheEnd { get; } = Fighter with { Id = new ProgramId("user:8"), Label = "To The End", Rules = Fighter.Rules.Skip(1).ToArray() };

    /// <summary><paramref name="program"/> with the number of its own lines on armour changed, and nothing else: the lesson of the demo.</summary>
    public static FacilityProgram FleeingUnder(FacilityProgram program, int percent) => program with
    {
        Rules = program.Rules.Select(r => r with
        {
            Body = r.Body.Select(s => s is Branch { If: ArmourIs armour } line ? line with { If = armour with { Percent = percent } } : s).ToArray(),
        }).ToArray(),
    };

    public static BotBuild Build { get; } = Runs.Set(Fighting, Runs.Miner);

    /// <summary>The same bot with a rail gun.</summary>
    public static BotBuild Far { get; } = Build with
    {
        Sockets = Build.Sockets.Select(s => s.Socket == "tool" ? s with { Fitting = new FittingId("rail_gun_mk1") } : s).ToArray(),
    };

    /// <summary>That bot sent out with its plate broken: beside a whole one it may fall, and the other fights on.</summary>
    private static BotBuild Worn { get; } = Far.WithBroken("defense");

    public static CrewMember[] Crew(params FacilityProgram[] programs) => programs.Select(p => new CrewMember(Build, p)).ToArray();

    public static FieldRun Fly(ulong seed, params CrewMember[] crew) => FieldRun.Of(Site, Runs.Dock, crew, Vessel.Catalog, seed);

    /// <summary>One bot and two, on the shipped program and on the one that never leaves, and two with rail guns of which one has no plate left, over a dozen fields.</summary>
    public static IReadOnlyList<(FieldRun Run, CrewMember[] Crew, ulong Seed)> Trips { get; } =
        new[] { Crew(Fighter), Crew(Fighter, Fighter), Crew(ToTheEnd), Crew(ToTheEnd, ToTheEnd), new CrewMember[] { new(Worn, ToTheEnd), new(Far, ToTheEnd) } }
            .SelectMany(crew => Enumerable.Range(1, 12).Select(seed => (Fly((ulong)seed, crew), crew, (ulong)seed)))
            .ToList();

    /// <summary>
    /// A fighter that says each of its tactics: it circles once its armour is under 95 %, and retreats under 70 %. Where neither holds it
    /// says none.
    /// </summary>
    public static FacilityProgram Tactical { get; } = Fighter with
    {
        Id = new ProgramId("user:7"),
        Label = "Tactical",
        Rules = new[]
        {
            Fighter.Rules.Single(r => r.Name == "Fight"),
            new ProgramRule("Dodge", new RuleStep[] { Under(95, Maneuver.Circle) }),
            new ProgramRule("Leave", new RuleStep[] { Under(70, Maneuver.Retreat) }),
        },
    };

    private static Branch Under(int percent, Maneuver flown) =>
        new(new ArmourIs(Comparison.LessThan, percent), new RuleStep[] { new SetTactics(Vessel.Catalog.Tactic(flown)!.Id) }, null);

    /// <summary>The first of its trips on which it circles whom it had flown head on to, and then retreats.</summary>
    public static (FieldRun Run, CrewMember[] Crew, ulong Seed) Changing { get; } = Enumerable.Range(1, 60)
        .Select(seed => (Run: Fly((ulong)seed, Crew(Tactical)), Crew: Crew(Tactical), Seed: (ulong)seed))
        .First(t => t.Run.Bots[0].Any(l => l.Kind == LegKind.Retreat && l.Rock > 0)
            && t.Run.Bots[0].Zip(t.Run.Bots[0].Skip(1)).Any(p => p.First.Flown == Maneuver.HeadOn && p.Second.Flown == Maneuver.Circle && p.First.Rock == p.Second.Rock));

    /// <summary>
    /// A fighter that says how far off it flies: head on at 120 % of its best range by its rule Hold, and at 60 % once its armour is under 95 %, by its rule Close in.
    /// </summary>
    public static FacilityProgram Holding { get; } = Fighter with
    {
        Id = new ProgramId("user:9"),
        Label = "Holding",
        Rules = new[]
        {
            Fighter.Rules.Single(r => r.Name == "Fight"),
            new ProgramRule("Hold", new RuleStep[] { HeadOnAt(120) }),
            new ProgramRule("Close in", new RuleStep[] { new Branch(new ArmourIs(Comparison.LessThan, 95), new RuleStep[] { HeadOnAt(60) }, null) }),
        },
    };

    private static SetTactics HeadOnAt(int percent) => new(Vessel.Catalog.Tactic(Maneuver.HeadOn)!.Id, percent);

    /// <summary>The first of its trips on which the number alone changes in the middle of a fight with one drone.</summary>
    public static (FieldRun Run, CrewMember[] Crew, ulong Seed) ClosingIn { get; } = Enumerable.Range(1, 60)
        .Select(seed => (Run: Fly((ulong)seed, Crew(Holding)), Crew: Crew(Holding), Seed: (ulong)seed))
        .First(t => t.Run.Bots[0].Zip(t.Run.Bots[0].Skip(1)).Any(p => p.First.RangePercent == 120 && p.Second.RangePercent == 60 && p.First.Rock == p.Second.Rock));

    /// <summary>A trip of a bot that breaks distance for good beside one that fights on, long enough for the first to leave the picture, and one of the first alone.</summary>
    public static (FieldRun Pair, FieldRun Alone) Leaving { get; } =
        (Enumerable.Range(1, 60).Select(seed => Fly((ulong)seed, Crew(Away, ToTheEnd))).First(r => r.Bots[1].Any(l => l.Kind == LegKind.Engage && l.End > 50)),
            Fly(1, Crew(Away)));

    private static FacilityProgram Away => Fighter with
    {
        Id = new ProgramId("user:8"),
        Label = "Away",
        Rules = new[] { Fighter.Rules.Single(r => r.Name == "Fight"), new ProgramRule("Leave", new RuleStep[] { new SetTactics(Vessel.Catalog.Tactic(Maneuver.BreakDistance)!.Id) }) },
    };

    /// <summary>A trip that is home, or whose crew is lost, as a snapshot carries one, with <paramref name="run"/> for its run.</summary>
    public static MissionState Over(FieldRun run) => new(
        new MissionId(7), ShipWreck, new ExecutorId("dock_a"), MissionKind.Combat, run.Lost ? MissionPhase.Lost : MissionPhase.Delivered,
        DepartedAtTick: 40, PhaseEndsAtTick: null, Manifest: Array.Empty<ItemAmount>(), Bays: run.Bays.ToList(),
        Destination: new StorageId("pad_a_hold"), Work: SiteWork.Of(Site, run), Run: run);

    /// <summary>The shipped vessel with these bots home from a fight at the wreck a scan found, on the programs they came with, and the field it left on offer.</summary>
    public static (SimulationEngine Engine, PastField Field) Home(params BotBuild[] bots)
    {
        var vessel = new Vessel();
        var engine = vessel.Engine;
        var dock = new ExecutorId("dock_a");
        vessel.Commission(dock);
        foreach (var bot in bots)
        {
            vessel.PutInHangar(bot);
        }

        engine.Advance(1);
        Assert.That(engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        while (engine.Snapshot.Location is null)
        {
            engine.Advance(1);
        }

        Launches.Send(engine, dock, ShipWreck, bots.Length);
        Missions.AdvanceUntilAllHome(engine);
        return (engine, PastFields.Of(engine.Snapshot, Vessel.Catalog).Single());
    }

    public static IReadOnlyDictionary<int, string> Names(FieldRun run) => run.Bays.ToDictionary(bay => bay, bay => $"HF-{bay}");

    public static ReplayLanes Lanes(FieldRun run) => ReplayLanes.Of(Over(run), Site, Names(run))!;

    public static ReplayReasons Reasons(FieldRun run, IReadOnlyList<CrewMember> crew, ulong seed) =>
        ReplayReasons.Of(Lanes(run), run, Site, Runs.Dock, crew, Vessel.Catalog, seed)!;
}
