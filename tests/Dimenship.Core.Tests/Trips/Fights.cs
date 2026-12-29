using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// Fights in which somebody falls, for the tests of what comes of it. The numbers are made up and are each test's own: a gun
/// that never misses for its turning unless one is asked for that does, so that a test can say how many shots it takes. A record,
/// so that a test that changes one thing of a fight says that one thing.
/// </summary>
internal sealed record Fights
{
    public static readonly FittingId Plate = new("plate");

    /// <summary>A gun and a thruster that break at different times, where <see cref="WorldBuilder.Fighter"/>'s break at one strength.</summary>
    public static readonly FittingId FragileGun = new("fragile_gun");

    public static readonly BotBuild Bare = SwarmVessel.FighterBuild;
    public static readonly BotBuild Plated = Bare.With("defense", Plate);

    /// <summary>A program no rule of which does anything, for a drone that is to stand where it is and be shot at.</summary>
    public static readonly ProgramRule[] Idle = Array.Empty<ProgramRule>();

    public static readonly FacilityProgram Attack = SwarmVessel.Program(SwarmVessel.Attack);
    public static readonly FacilityProgram Fighter = SwarmVessel.Program(SwarmVessel.FighterRules);
    public static readonly FacilityProgram Stay = SwarmVessel.Program(SwarmVessel.Rule("Stay", new ReturnToCraft()));

    public static readonly FieldPoint[] OneDrone = { SwarmVessel.Swarm.Ship };

    /// <summary>Two near enough to each other that whoever robs the one is shot by the other.</summary>
    public static readonly FieldPoint[] TwoNear = { new(180_000, 0), new(180_000, 60_000) };

    /// <summary>A gun that follows anything that flies here.</summary>
    public static WeaponPart Gun(long damage, long best = 60_000, long far = 90_000, long ticks = 4) => new(best, far, damage, ticks, BotPartLimits.MostTurnSpeed);

    /// <summary>
    /// One gun on both sides, and a plated bot that takes what the drone does. Nearly all of it is the plate's, since a bot's gun
    /// breaks before its thruster, and one that lost it early would shoot less than the drone.
    /// </summary>
    public static Fights Even => new()
    {
        BotGun = SwarmVessel.Weapon(60_000, 300), DroneGun = SwarmVessel.Weapon(60_000, 300), Armour = 998, BotStrength = 1, DroneStrength = 1_000,
    };

    public ProgramRule[]? Guard { get; init; }

    public WeaponPart BotGun { get; init; } = Gun(100);

    public long BotStrength { get; init; } = 1_000;

    public long Armour { get; init; } = 1_000;

    public long Carries { get; init; }

    public long Cuts { get; init; }

    public WeaponPart DroneGun { get; init; } = Gun(100, best: 40_000, far: 80_000);

    public long DroneStrength { get; init; } = 1_000;

    public long Scrap { get; init; } = 200_000;

    public long LoadsPerTick { get; init; } = 100_000;

    public long WorkLimit { get; init; } = SwarmVessel.Field.WorkLimit;

    public long Hold { get; init; } = 8_000_000;

    public IReadOnlyList<FieldRock> Rocks { get; init; } = Array.Empty<FieldRock>();

    public FieldPoint[] Drones { get; init; } = OneDrone;

    public SwarmRules Swarm => SwarmVessel.Swarm with
    {
        LoadsPerTick = LoadsPerTick, Drone = SwarmVessel.Swarm.Drone with { Weapon = DroneGun, Strength = DroneStrength, Scrap = Scrap },
    };

    public FieldRules Rules => (Rocks.Count > 0 ? SwarmVessel.Mixed with { Swarm = Swarm } : FieldRules.WithoutRocks(2, WorkLimit, Swarm)) with { WorkLimit = WorkLimit };

    public WorldBuilder Builder() =>
        SwarmVessel.Builder(Guard, carries: Carries, cutsPerTick: Cuts, weapon: BotGun, strength: BotStrength)
            .Fitting(WorldBuilder.Armour(Plate, Armour))
            .Fitting(WorldBuilder.Tool(FragileGun, SwarmVessel.Combat.Purpose!.Value) with { Tool = new ToolPart(SwarmVessel.Combat.Purpose.Value, Cuts, BotGun), Strength = 1 });

    public FieldRun Fly(params (BotBuild Build, FacilityProgram Program)[] crew) =>
        Fly(Builder().Catalog(), crew);

    /// <summary>The same over a catalog with more in it than every fight has.</summary>
    public FieldRun Fly(ContentCatalog catalog, params (BotBuild Build, FacilityProgram Program)[] crew) =>
        FieldRun.Of(Rules, Rocks, FieldVessel.MatterMix, Hold, Crew(crew), catalog, Drones);

    public FieldTrace Trace(params (BotBuild Build, FacilityProgram Program)[] crew) =>
        FieldTrace.Of(Rules, Rocks, FieldVessel.MatterMix, Hold, Crew(crew), Builder().Catalog(), Drones);

    private static CrewMember[] Crew((BotBuild Build, FacilityProgram Program)[] crew) => crew.Select(c => new CrewMember(c.Build, c.Program)).ToArray();

    /// <summary>What the drones' shots did to a bot, by its place from 0, before a tick.</summary>
    public static long Hurt(FieldRun run, int bot, long before) => run.Shots.Where(s => s.ByDrone && s.Target == bot + 1 && s.At < before).Sum(s => s.Damage);

    public static BotLeg LegAt(IReadOnlyList<BotLeg> legs, int tick) => legs.Single(l => l.Start <= tick && tick < l.End);

    /// <summary>The ticks on which every bot is inside the ring, so that a drone has them all to pick from.</summary>
    public static List<int> TicksAllAreSeen(FieldRun run) => Enumerable.Range(0, (int)run.WorkTicks)
        .Where(t => run.Bots.Select((_, b) => run.BotPath(b)[t].At).All(SwarmVessel.Swarm.Guards)).ToList();

    public static LegKind[] Kinds(IReadOnlyList<BotLeg> legs) => legs.Select(l => l.Kind).ToArray();
}
