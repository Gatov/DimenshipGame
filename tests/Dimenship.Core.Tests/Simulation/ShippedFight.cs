using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The shipped vessel with somewhere to fight and something to fight with, for what a trip leaves behind: a bot that is broken is mended,
/// and one that is lost is replaced, by the factories and the lines of a whole vessel. Nothing of a fight ships yet, so the sites, the
/// gun, the armour and every strength are written here, over the shipped frames and fittings, and every number is made up.
/// </summary>
internal static class ShippedFight
{
    /// <summary>Few drones that shoot little: a crew comes home from it, mostly with something broken.</summary>
    public static readonly StratumId Skirmish = new("skirmish");

    /// <summary>More drones than any crew gets away from.</summary>
    public static readonly StratumId Nest = new("nest");

    public static readonly PurposeId Fighting = SwarmVessel.Combat.Purpose!.Value;
    public static readonly FittingId Gun = new("gun");
    public static readonly FittingId Plate = new("plate");

    /// <summary>Fight, and gather: a fighter's program less its rule for going home, since one with no whole armour would never leave on it.</summary>
    public static readonly ProgramId Fight = new("fight");

    public static ContentCatalog Catalog { get; } = Made();

    /// <summary>What each kind of fitting takes before it breaks.</summary>
    public const long Strength = 200;

    public static BotBuild Fighter => Catalog.Purpose(Fighting)!.BasicSets.Single(s => s.Frame == DefaultVessel.Hauler);

    public static BotBuild Miner => Shipped.BasicSet("mining", DefaultVessel.Hauler);

    /// <summary>The stocked vessel over this catalog, with both pads built and a bot of each of these builds in the hangar.</summary>
    public static SimulationEngine Engine(params BotBuild[] bots)
    {
        var state = ScenarioSeeder.Seed(Catalog, Shipped.StockedVessel);
        foreach (var pad in state.Vessel.Facilities.Where(f => f.Id == DefaultVessel.DockA || f.Id == DefaultVessel.DockB))
        {
            pad.Built = true;
        }

        foreach (var build in bots)
        {
            Roster.Put(state, Catalog, DefaultVessel.Hangar, build);
        }

        return new SimulationEngine(Catalog, state);
    }

    /// <summary>Sends these bots from Launch Pad Alpha, which must be accepted, and answers the mission.</summary>
    public static Mission Send(SimulationEngine engine, StratumId site, params BotId[] bots)
    {
        var result = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, site, bots));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Missions.Missions[^1];
    }

    /// <summary>These bots aboard, and a next mission whose seed breaks something of a crew of two at the skirmish and does not lose them.</summary>
    public static SimulationEngine WithABadDayAhead(params BotBuild[] bots)
    {
        var engine = Engine(bots);
        engine.State.Random.Next(RngDomain.Mission);
        engine.State.Random.Next(RngDomain.Mission);
        return engine;
    }

    private static ContentCatalog Made()
    {
        var shipped = Shipped.Catalog;
        var gun = shipped.Fitting(new FittingId("mining_laser_mk1"))! with
        {
            Id = Gun, Label = "Gun", Tool = new ToolPart(Fighting, 0, Weapon(damage: 60)),
        };
        var plate = shipped.Fitting(new FittingId("power_core_mk1"))! with
        {
            Id = Plate, Label = "Plate", Kind = SocketKind.Defense, Power = 0, Volume = 100_000, Mass = 100_000,
        };
        var fighter = Shipped.BasicSet("mining", DefaultVessel.Hauler).With("tool", Gun).With("defense", Plate);
        var small = Shipped.BasicSet("mining", DefaultVessel.Surveyor).With("tool", Gun);
        return shipped with
        {
            Fittings = shipped.Fittings.Append(gun).Append(plate).Select(f => f with { Strength = Strength }).ToList(),
            TargetKinds = shipped.TargetKinds.Append(Kind(SwarmVessel.Enemy, "strength", "count")).Append(Kind(SwarmVessel.Scrap, "load", "kg")).ToList(),
            Purposes = shipped.Purposes
                .Append(new PurposeDefinition(Fighting, "Fighting", 'F', new[] { SwarmVessel.Enemy, SwarmVessel.Scrap }, new[] { fighter, small })).ToList(),
            Programs = shipped.Programs
                .Append(new FacilityProgram(Fight, "Fight", SwarmVessel.Combat, SwarmVessel.FighterRules.Skip(1).ToArray())).ToList(),
            SwarmPrograms = new[] { SwarmVessel.Program(SwarmVessel.GuardRules) with { Id = SwarmVessel.Guard, Label = "Guard" } },
            Strata = shipped.Strata
                .Append(Site(Skirmish, Swarm(1, 2, damage: 80, strength: 300)))
                .Append(Site(Nest, Swarm(6, 8, damage: 600, strength: 3_000)))
                .ToList(),
        };
    }

    private static StratumDefinition Site(StratumId id, SwarmRules swarm) => Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)! with
    {
        Id = id, Label = id.Value, Purpose = Fighting, Field = FieldRules.WithoutRocks(2, 600, swarm), Yields = new[] { new ItemAmount(DefaultVessel.MatterMix, 0) },
    };

    private static SwarmRules Swarm(int fewest, int most, long damage, long strength) => SwarmVessel.Swarm with
    {
        Distance = 200_000, Fewest = fewest, Most = most, Drone = SwarmVessel.Swarm.Drone with { Weapon = Weapon(damage), Strength = strength },
    };

    private static WeaponPart Weapon(long damage) => new(40_000, 80_000, damage, FireTicks: 4, TurnSpeed: 200_000);

    private static TargetKind Kind(TargetKindId id, string property, string unit) =>
        new(id, id.Value, new[] { new TargetProperty(property, property, PropertyType.Number, unit, Array.Empty<string>()) });
}
