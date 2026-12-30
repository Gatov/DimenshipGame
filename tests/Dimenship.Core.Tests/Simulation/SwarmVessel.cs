using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A test site with a swarm on it (drone swarm spec, step 2 of <i>What is built, in order</i>). Nothing of a fight ships yet,
/// so its kinds, purpose, programs and numbers are written here, and every number is made up.
/// <para>
/// Both sides shoot, and unless a test says otherwise a shot does next to nothing to fliers that take a great deal, so that a
/// test of who flies where is not cut short by somebody's end.
/// </para>
/// </summary>
internal static class SwarmVessel
{
    public static readonly TargetKindId Enemy = new("enemy");
    public static readonly TargetKindId Scrap = new("scrap");
    public static readonly ProgramId Guard = new("guard");

    /// <summary>More than any trip's shots of 1 come to.</summary>
    public const long Tough = 1_000_000;

    public static readonly SwarmRules Swarm = new(
        Enemy, Guard, Distance: 250_000, Ring: 120_000, Fewest: 3, Most: 5, Near: 20_000, Far: 40_000, SprintTicks: 3,
        Scrap, LoadsPerTick: 100_000,
        new DroneDefinition(Acceleration: 8_000, Weapon(bestRange: 40_000), Strength: Tough, Scrap: 200_000));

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

    /// <summary>The tactic most of these tests are flown by, the guard's own: two that circle are the hardest pair to steer.</summary>
    public static readonly RuleStep Circling = new SetTactics(new TacticId("circle"));

    public static readonly RuleStep Retreating = new SetTactics(new TacticId("retreat"));

    /// <summary>With no target, take one, and hold it, going round it: a crew on this alone fights to the work limit.</summary>
    public static readonly ProgramRule Attack = Rule("Attack", IfNoTarget(new SetTarget(Enemy, new[] { Nearest })), Circling);

    /// <summary>With no target, go for the nearest scrap.</summary>
    public static readonly ProgramRule Gather = Rule("Gather", IfNoTarget(new SetTarget(Scrap, new[] { Nearest })));

    /// <summary>Home once there is room for no more.</summary>
    public static readonly ProgramRule Full = Rule("Full",
        SpecPrograms.If(new CargoFillIs(Comparison.GreaterOrEqual, 100), new RuleStep[] { new ReturnToCraft() }));

    /// <summary>
    /// The spec's program for a swarm (Decision 10), which the drones run unless a test says otherwise: the weakest it sees, circled, and home when it
    /// sees none.
    /// </summary>
    public static readonly ProgramRule[] GuardRules =
    {
        Rule("Guard", IfNoTarget(new SetTarget(Enemy, new[] { new SortBy("strength", SortOrder.Low), Nearest }))),
        Rule("Fly", Circling),
        Rule("Home", IfNoTarget(new ReturnToCraft())),
    };

    /// <summary>
    /// The program a fighter starts on (drone swarm spec, Decision 13, with the retreat of fighter programs spec, Decision 18). It sets no tactic
    /// for its fight, so it flies head on.
    /// </summary>
    public static readonly ProgramRule[] FighterRules =
    {
        Rule("Go home", RetreatIf(new ArmourIs(Comparison.LessThan, 30)), RetreatIf(new FactHolds(Fact.CannotFire))),
        Rule("Fight", IfNoTarget(new SetTarget(Enemy, new[] { Nearest }))),
        Rule("Gather", Gather.Body.Concat(Full.Body).ToArray()),
    };

    /// <summary><see cref="FighterRules"/> less the first, for a bot with no whole armour: its armour reads 0, and that rule would keep it at the craft.</summary>
    public static readonly ProgramRule[] Gatherers = FighterRules.Skip(1).ToArray();

    /// <summary>The two kinds of thing a fight has to target.</summary>
    public static readonly TargetKind[] Kinds =
    {
        new(Enemy, "Enemy", new[]
        {
            new TargetProperty("strength", "strength", PropertyType.Number, "count", Array.Empty<string>()),
            new TargetProperty("aims", "aims", PropertyType.Tag, null, SwarmRules.AimsValues),
        }),
        new(Scrap, "Scrap", new[] { new TargetProperty("load", "load", PropertyType.Number, "kg", Array.Empty<string>()) }),
    };

    /// <summary>A gun that reaches twice its best range and hardly scratches what it hits.</summary>
    public static WeaponPart Weapon(long bestRange, long damage = 1) =>
        new(bestRange, Math.Min(2 * bestRange, FieldRules.LongestDistance), damage, FireTicks: 4, TurnSpeed: 200_000);

    public static ProgramRule Rule(string name, params RuleStep[] body) => new(name, body);

    public static RuleStep IfNoTarget(RuleStep step) => SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new[] { step });

    private static RuleStep RetreatIf(RuleCondition condition) => SpecPrograms.If(condition, new[] { Retreating, new ExitProgram() });

    public static FacilityProgram Program(params ProgramRule[] rules) => new(new ProgramId("test"), "Test", Combat, rules);

    /// <summary>What the drones run.</summary>
    public static FacilityProgram GuardProgram(IReadOnlyList<ProgramRule> rules) => Program(rules.ToArray()) with { Id = Guard, Label = "Guard" };

    /// <summary>A builder with a fighter, the guard program and the kinds of a fight.</summary>
    public static WorldBuilder Builder(
        IReadOnlyList<ProgramRule>? guard = null, long acceleration = Acceleration, long bestRange = BestRange, long carries = 0, long cutsPerTick = 0,
        WeaponPart? weapon = null, long strength = Tough) =>
        new WorldBuilder()
            .Fighter(Fighter, acceleration, weapon ?? Weapon(bestRange), strength, carries, cutsPerTick)
            .Item(FieldVessel.MatterMix, holdCapacity: 100_000_000)
            .TargetKind(Kinds[0])
            .TargetKind(Kinds[1])
            .SwarmProgram(GuardProgram(guard ?? GuardRules));
}
