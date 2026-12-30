using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The shipped vessel with somewhere to fight and something to fight with, for what a trip leaves behind: a bot that is broken is mended,
/// and one that is lost is replaced, by the factories and the lines of a whole vessel. The fight that ships is taken out and one is written
/// here over the shipped frames and fittings, its every number made up: the shipped numbers are the owner's to tune, and a test that leaned on
/// who wins there would have to be written again with each of them.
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

    /// <summary>The shipped catalog with nobody to fight and nothing to fight with, for play whose bots are never shot at.</summary>
    public static ContentCatalog Peace { get; } = WithoutItsFight(Shipped.Catalog);

    public static ContentCatalog Catalog { get; } = Made();

    /// <summary>What each kind of fitting takes before it breaks.</summary>
    private const long Strength = 200;

    public static BotBuild Fighter => Catalog.Purpose(Fighting)!.BasicSet(DefaultVessel.Hauler)!;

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
        return engine;
    }

    private static ContentCatalog Made()
    {
        var shipped = WithoutCamouflage(Peace);
        var gun = shipped.Fitting(new FittingId("mining_laser_mk1"))! with
        {
            Id = Gun, Label = "Gun", Tool = new ToolPart(Fighting, 0, SwarmVessel.Weapon(bestRange: 40_000, damage: 60)),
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
            TargetKinds = shipped.TargetKinds.Concat(SwarmVessel.Kinds).ToList(),
            Purposes = shipped.Purposes
                .Append(new PurposeDefinition(Fighting, "Fighting", 'F', new[] { SwarmVessel.Enemy, SwarmVessel.Scrap }, new[] { fighter, small }) { Tactics = shipped.Tactics.Select(t => t.Id).ToList() }).ToList(),
            Programs = shipped.Programs
                .Append(new FacilityProgram(Fight, "Fight", SwarmVessel.Combat, SwarmVessel.Gatherers.Append(SwarmVessel.Rule("Fly", SwarmVessel.Circling)).ToArray())).ToList(),
            SwarmPrograms = new[] { SwarmVessel.GuardProgram(SwarmVessel.GuardRules) },
            Strata = shipped.Strata
                .Append(Site(Skirmish, Swarm(1, 2, damage: 80, strength: 300)))
                .Append(Site(Nest, Swarm(6, 8, damage: 600, strength: 3_000)))
                .ToList(),
        };
    }

    /// <summary>
    /// A catalog with nothing to hide in and no site that asks for it. The made fight's plate is then the one thing for a defense socket, so what
    /// a random player fits there is armour, and its sessions break and lose the bots they are asked about.
    /// </summary>
    private static ContentCatalog WithoutCamouflage(ContentCatalog catalog) => catalog with
    {
        Fittings = catalog.Fittings.Where(f => !f.IsCamouflage).ToList(),
        Purposes = catalog.Purposes.Select(p => p with { BasicSets = p.BasicSets.Select(s => s.With("defense", null)).ToList() }).ToList(),
        Strata = catalog.Strata.Select(s => s with { Disguise = null }).ToList(),
    };

    /// <summary>A catalog less all that serves the purpose of fighting: its site, its tools and armour, its kinds and its programs.</summary>
    private static ContentCatalog WithoutItsFight(ContentCatalog catalog)
    {
        var purpose = catalog.Purpose(Fighting)!;
        return catalog with
        {
            Fittings = catalog.Fittings.Where(f => f.Tool?.Purpose != Fighting && f.Part != PartKind.Armour).ToList(),
            TargetKinds = catalog.TargetKinds.Where(k => !purpose.Targets.Contains(k.Id)).ToList(),
            Purposes = catalog.Purposes.Where(p => p != purpose).ToList(),
            Programs = catalog.Programs.Where(p => p.For != SwarmVessel.Combat).ToList(),
            SwarmPrograms = Array.Empty<FacilityProgram>(),
            Strata = catalog.Strata.Where(s => s.Purpose != Fighting).ToList(),
        };
    }

    private static StratumDefinition Site(StratumId id, SwarmRules swarm) => Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)! with
    {
        Id = id, Label = id.Value, Purpose = Fighting, Field = FieldRules.WithoutRocks(2, 600, swarm), Yields = new[] { new ItemAmount(DefaultVessel.MatterMix, 0) },
    };

    private static SwarmRules Swarm(int fewest, int most, long damage, long strength) => SwarmVessel.Swarm with
    {
        Distance = 200_000, Fewest = fewest, Most = most, Drone = SwarmVessel.Swarm.Drone with { Weapon = SwarmVessel.Weapon(bestRange: 40_000, damage), Strength = strength },
    };
}
