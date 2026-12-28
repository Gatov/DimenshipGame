using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A test site with a swarm on it (drone swarm spec, step 2 of <i>What is built, in order</i>). Nothing of a fight ships yet,
/// so its kinds, purpose, programs and numbers are written here, and every number is made up.
/// </summary>
internal static class SwarmVessel
{
    public static readonly TargetKindId Enemy = new("enemy");
    public static readonly ProgramId Guard = new("guard");

    public static readonly SwarmRules Swarm = new(
        Enemy, Guard, Distance: 250_000, Ring: 120_000, Fewest: 3, Most: 5, Near: 20_000, Far: 40_000, SprintTicks: 3,
        new DroneDefinition(Acceleration: 8_000, new WeaponPart(BestRange: 40_000)));

    /// <summary>The swarm and nothing to cut.</summary>
    public static readonly FieldRules Field = FieldRules.WithoutRocks(unloadTicks: 2, workLimit: 600, Swarm);

    /// <summary>The swarm among the rocks of a mining field.</summary>
    public static readonly FieldRules Mixed = FieldVessel.Field with { Swarm = Swarm };

    public static readonly ItemId Fighter = new("fighter");
    public static readonly ProgramFor Combat = ProgramFor.OfPurpose(new PurposeId("combat"));
    public static readonly BotBuild FighterBuild = WorldBuilder.MinerBuild(Fighter);

    /// <summary>What a fighter can do: 10 m a tick every tick, and a range of 60 m.</summary>
    public const long Acceleration = 10_000;

    public const long BestRange = 60_000;

    public static readonly TargetStage Nearest = new SortBy("distance", SortOrder.Low);

    /// <summary>With no target, take one, and hold it: a crew on this alone fights to the work limit.</summary>
    public static readonly ProgramRule Attack = Rule("Attack", IfNoTarget(new SetTarget(Enemy, new[] { Nearest })));

    /// <summary>What the drones run unless a test says otherwise: the nearest bot it sees, and home when there is none.</summary>
    public static readonly ProgramRule[] GuardRules = { Attack, Rule("Home", IfNoTarget(new ReturnToCraft())) };

    public static ProgramRule Rule(string name, params RuleStep[] body) => new(name, body);

    public static RuleStep IfNoTarget(RuleStep step) => SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new[] { step });

    public static FacilityProgram Program(params ProgramRule[] rules) => new(new ProgramId("test"), "Test", Combat, rules);

    /// <summary>A builder with a fighter, the guard program and the kind they are to each other.</summary>
    public static WorldBuilder Builder(
        IReadOnlyList<ProgramRule>? guard = null, long acceleration = Acceleration, long bestRange = BestRange, long carries = 0, long cutsPerTick = 0) =>
        new WorldBuilder()
            .Fighter(Fighter, acceleration, bestRange, carries, cutsPerTick)
            .Item(FieldVessel.MatterMix, holdCapacity: 100_000_000)
            .TargetKind(new TargetKind(Enemy, "Enemy", Array.Empty<TargetProperty>()))
            .SwarmProgram(Program((guard ?? GuardRules).ToArray()) with { Id = Guard, Label = "Guard" });
}
