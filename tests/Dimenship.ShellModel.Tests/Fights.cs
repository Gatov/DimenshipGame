using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Fights at the shipped ship wreck, worked out by the kernel's own rules, as <see cref="Runs"/> has trips to the Rift. The numbers there are
/// placeholders, so a test looks through <see cref="Trips"/> for the fight that shows what it asks about and fails by name when none does.
/// </summary>
internal static class Fights
{
    public static readonly StratumId ShipWreck = new("ship_wreck");
    public static readonly PurposeId Fighting = new("combat");

    public static StratumDefinition Site => Vessel.Catalog.Stratum(ShipWreck)!;

    public static FacilityProgram Fighter => Vessel.Catalog.Program(new ProgramId("basic_fighter"))!;

    /// <summary>The shipped fighter less its first rule, so it never leaves a fight for the craft.</summary>
    public static FacilityProgram ToTheEnd { get; } = Fighter with { Id = new ProgramId("user:8"), Label = "To The End", Rules = Fighter.Rules.Skip(1).ToArray() };

    public static BotBuild Build { get; } = Runs.Set(Fighting, Runs.Miner);

    /// <summary>The same bot with a rail gun, which lets the drones come nearer than it likes: of two such one may fall and the other fight on.</summary>
    public static BotBuild Far { get; } = Build with
    {
        Sockets = Build.Sockets.Select(s => s.Socket == "tool" ? s with { Fitting = new FittingId("rail_gun_mk1") } : s).ToArray(),
    };

    public static CrewMember[] Crew(params FacilityProgram[] programs) => programs.Select(p => new CrewMember(Build, p)).ToArray();

    public static FieldRun Fly(ulong seed, params CrewMember[] crew) => FieldRun.Of(Site, Runs.Dock, crew, Vessel.Catalog, seed);

    /// <summary>One bot and two, on the shipped program and on the one that never leaves, and two with rail guns, over a dozen fields.</summary>
    public static IReadOnlyList<(FieldRun Run, CrewMember[] Crew, ulong Seed)> Trips { get; } =
        new[] { Crew(Fighter), Crew(Fighter, Fighter), Crew(ToTheEnd), Crew(ToTheEnd, ToTheEnd), new CrewMember[] { new(Far, ToTheEnd), new(Far, ToTheEnd) } }
            .SelectMany(crew => Enumerable.Range(1, 12).Select(seed => (Fly((ulong)seed, crew), crew, (ulong)seed)))
            .ToList();

    /// <summary>A trip that is home, or whose crew is lost, as a snapshot carries one, with <paramref name="run"/> for its run.</summary>
    public static MissionState Over(FieldRun run) => new(
        new MissionId(7), ShipWreck, new ExecutorId("dock_a"), MissionKind.Combat, run.Lost ? MissionPhase.Lost : MissionPhase.Delivered,
        DepartedAtTick: 40, PhaseEndsAtTick: null, Manifest: Array.Empty<ItemAmount>(), Bays: run.Bays.ToList(),
        Destination: new StorageId("pad_a_hold"), Work: SiteWork.Of(Site, run), Run: run);

    public static IReadOnlyDictionary<int, string> Names(FieldRun run) => run.Bays.ToDictionary(bay => bay, bay => $"HF-{bay}");

    public static ReplayLanes Lanes(FieldRun run) => ReplayLanes.Of(Over(run), Site, Names(run))!;

    public static ReplayReasons Reasons(FieldRun run, IReadOnlyList<CrewMember> crew, ulong seed) =>
        ReplayReasons.Of(Lanes(run), run, Site, Runs.Dock, crew, Vessel.Catalog, seed)!;
}
