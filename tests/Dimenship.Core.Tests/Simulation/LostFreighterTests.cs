using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The second fight that ships (fighter programs spec, Decisions 12 and 13), and the turn in which scans find the two. What its drones and the two
/// presets do is looked for over many swarms, and nothing here asks who wins: that is <c>FightNumbersTests</c>'s.
/// </summary>
public class LostFreighterTests
{
    private static readonly StratumId Wreck = new("ship_wreck");
    private static readonly StratumId Freighter = new("lost_freighter");
    private static readonly StratumDefinition Site = Shipped.Catalog.Stratum(Freighter)!;
    private static readonly FacilityArchetype Pad = Shipped.Catalog.Facilities.First(f => f.CraftBays > 0);
    private static readonly PurposeId Fighting = new("combat");
    private static readonly ProgramFor Fighters = ProgramFor.OfPurpose(Fighting);

    private static FacilityProgram Program(string id) => Shipped.Catalog.Program(new ProgramId(id))!;

    private static FieldRun Fly(ulong seed, StratumDefinition site, params FacilityProgram[] crew) => FieldRun.Of(
        site, Pad, crew.Select(p => new CrewMember(Shipped.BasicSet("combat", DefaultVessel.Hauler), p)).ToList(), Shipped.Catalog, seed);

    private static IReadOnlyList<FieldRun> Trips(StratumDefinition site, params FacilityProgram[] crew) =>
        Enumerable.Range(1, 30).Select(seed => Fly((ulong)seed, site, crew)).ToList();

    /// <summary>A campaign, or Sandbox, whose story has told of scans and fights, with every micro-core free for a scan.</summary>
    private static SimulationEngine Vessel(string scenario, bool learned = false)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.Scenarios.Single(s => s.Id == scenario));
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        state.StoryFlags.UnionWith(new[] { "recon", "ship_wreck" });
        if (learned)
        {
            state.Finds.Add(new Find(ProgramFinds.Of(new TacticId("circle")), new MissionId(1)));
        }

        return new SimulationEngine(Shipped.Catalog, state);
    }

    private static string ScanOnce(SimulationEngine engine)
    {
        Assert.That(engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        engine.Advance(700);
        Assert.That(engine.State.Vessel.Computer!.ScanDone, Is.Null, "fixture: the scan stood still");
        return engine.Snapshot.Location!.Site.Value;
    }

    [Test]
    public void InTheCampaign_ScansFindTheShipWreckAlone_UntilItsDronesWereLearnedFrom()
    {
        var engine = Vessel("campaign");

        Assert.That(engine.Snapshot.SitesToFind, Is.EqualTo(new[] { Wreck }));
        Assert.That(new[] { ScanOnce(engine), ScanOnce(engine) }, Is.All.EqualTo("ship_wreck"));
        Assert.That(
            engine.Execute(new LaunchExpedition(DefaultVessel.DockA, Freighter, new[] { new BotId(1) })),
            Is.InstanceOf<CommandRefused>().With.Property("Reason").EqualTo("Lost Freighter is closed until the story reaches it."), "nobody is told to scan for it");
    }

    [TestCase("campaign")]
    [TestCase("default_vessel")]
    public void OnceBothCanBeFound_ScansFindThemInTurn(string scenario)
    {
        var engine = Vessel(scenario, learned: scenario == "campaign");

        Assert.That(engine.Snapshot.SitesToFind, Is.EqualTo(new[] { Wreck, Freighter }));
        Assert.That(Enumerable.Range(0, 3).Select(_ => ScanOnce(engine)).ToList(), Is.EqualTo(new[] { "ship_wreck", "lost_freighter", "ship_wreck" }));
        Assert.That(
            engine.Execute(new LaunchExpedition(DefaultVessel.DockA, Freighter, new[] { new BotId(1) })),
            Is.InstanceOf<CommandRefused>().With.Property("Reason").EqualTo("The Lost Freighter has not been found. Scan for it on Central Computing."));
    }

    [Test]
    public void ASaveThatFoundItTooSoon_IsRefusedByPath()
    {
        var engine = Vessel("campaign");
        engine.State.Vessel.Computer!.Found = new FoundSite(Freighter, 0);

        var read = WorldSave.Read(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog, Shipped.Scenarios);

        Assert.That(read.Errors.Select(e => e.Path), Is.EqualTo(new[] { "vessel.computer.found.site" }));
    }

    /// <summary>Its label, its drones and what the two sites teach: the first fight circle alone, and the second the rest, all at once.</summary>
    [Test]
    public void TheTwoSites_TeachAllThereIsToFind()
    {
        var catalog = Shipped.Catalog;
        IEnumerable<string> Taught(StratumId site) => ProgramFinds.TaughtBy(catalog.Stratum(site), catalog).Select(id => ProgramFinds.Label(id, catalog));

        Assert.That((Site.Label, Site.Purpose, Site.Field!.HasRocks), Is.EqualTo(("Lost Freighter", (PurposeId?)Fighting, false)));
        Assert.That(Taught(Wreck), Is.EqualTo(new[] { "circle" }));
        Assert.That(Taught(Freighter), Is.EqualTo(new[] { "circle", "break distance", "aims", "if any", "target distance", "drop target", "at % of best range" }));
        Assert.That(ProgramFinds.All(catalog), Is.EqualTo(ProgramFinds.TaughtBy(Site, catalog)));
    }

    /// <summary>Seen in what they fly: one that is hurt flies from who shoots it, and one goes for another bot than the one that got away.</summary>
    [Test]
    public void ItsDrones_GiveGround_AndTurnToAnotherBot()
    {
        var trips = Trips(Site, Program("basic_fighter"), Program("basic_fighter"));

        Assert.That(trips.SelectMany(r => r.Drones).Any(legs => legs.Any(l => l.Flown == Maneuver.BreakDistance)), Is.True, "none gave ground");
        Assert.That(trips.SelectMany(r => r.Drones).Any(legs => legs.Any(l => l.Flown == Maneuver.Circle)), Is.True);
        Assert.That(
            Trips(Shipped.Catalog.Stratum(Wreck)!, Program("basic_fighter")).SelectMany(r => r.Drones).SelectMany(l => l).Select(l => l.Flown),
            Has.None.EqualTo(Maneuver.BreakDistance), "the first site's stand their ground");
    }

    /// <summary>
    /// The number the player is to find is seen before it is found: a drone under half its strength circles further off than one that is whole. Said for the
    /// whole ones too, it would undo what the two sites were tuned to (balance.md).
    /// </summary>
    [Test]
    public void ItsHurtDrones_CircleFurtherOff_ThanItsWholeOnes()
    {
        var hurt = 0;
        foreach (var run in Trips(Site, Program("basic_fighter"), Program("basic_fighter")))
        {
            for (var drone = 0; drone < run.Drones.Count; drone++)
            {
                foreach (var leg in run.Drones[drone].Where(l => l.Flown == Maneuver.Circle))
                {
                    var taken = run.Shots.Where(s => !s.ByDrone && s.Target == drone + 1 && s.At < leg.Start).Sum(s => s.Damage);
                    var strength = Site.Field!.Swarm!.Drone.Strength;
                    Assert.That(leg.RangePercent, (strength - taken) * 100 / strength < 50 ? Is.EqualTo(110) : Is.Null, $"{leg}, {taken} of {strength} taken");
                    hurt += leg.RangePercent is null ? 0 : 1;
                }
            }
        }

        Assert.That(hurt, Is.Positive, "fixture: none was hurt and flew on");
    }

    /// <summary>
    /// What the ticket asks of a pair that swaps places: the one that is shot at leaves, the drone lets it go and turns to the other, and the first comes back to the
    /// fight.
    /// </summary>
    [Test]
    public void APairThatTakesTurns_IsLetGoInTurn_AndComesBack()
    {
        var trips = Trips(Site, Program("take_turns"), Program("take_turns"));

        Assert.That(trips.Any(r => r.Bots.Any(legs =>
        {
            var left = legs.ToList().FindIndex(l => l.Flown == Maneuver.BreakDistance);
            return left >= 0 && legs.Skip(left).Any(l => l.Kind == LegKind.Engage && l.Flown == Maneuver.Circle);
        })), Is.True, "no bot gave way and came back");
        Assert.That(trips.Any(r => r.Drones.Any(legs => legs.Where(l => l.Kind == LegKind.Engage).Select(l => l.Rock).Distinct().Count() > 1)), Is.True, "no drone turned to the other");
    }

    /// <summary>A pair's locks are on the drone they fight, which made the one just dropped the first to be picked again (Decision 22).</summary>
    [Test]
    public void APairOnFocusFire_LeavesTheDroneItLetGo_ForAnother()
    {
        var dropped = 0;
        for (ulong seed = 1; seed <= 30; seed++)
        {
            var crew = new[] { "focus_fire", "focus_fire" }.Select(p => new CrewMember(Shipped.BasicSet("combat", DefaultVessel.Hauler), Program(p))).ToList();
            foreach (var entry in FieldTrace.Of(Site, Pad, crew, Shipped.Catalog, seed).Bots.SelectMany(b => b).Where(e => e.Dropped is not null))
            {
                Assert.That((entry.Cause, entry.Rock == entry.Dropped!.Number), Is.EqualTo((TraceCause.Picked, false)), $"seed {seed}, tick {entry.At}: {entry}");
                dropped++;
            }
        }

        Assert.That(dropped, Is.Positive, "fixture: it let nothing go");
    }

    /// <summary>
    /// A preset that kept its bot aboard, or out for good, would teach nothing. Nearly every trip and not each: two that take turns with drones that give ground too may
    /// go on until the craft recalls them, which is what the site's limit is for.
    /// </summary>
    [Test]
    public void EveryPreset_Fights_AndComesToAnEnd([Values("take_turns", "focus_fire", "stand_off")] string preset, [Values("ship_wreck", "lost_freighter")] string site)
    {
        var trips = Trips(Shipped.Catalog.Stratum(new StratumId(site))!, Program(preset), Program(preset));

        Assert.That(trips.SelectMany(r => r.Outcomes).Select(o => o.Left), Is.All.True);
        Assert.That(trips.Select(r => r.Shots.Count), Is.All.Positive);
        Assert.That(trips.Count(r => r.WorkTicks < Site.Field!.WorkLimit), Is.GreaterThan(trips.Count * 3 / 4), "they are recalled");
    }

    [Test]
    public void APreset_IsListedOnceAllItSaysWasFound()
    {
        string[] Listed(SimulationEngine engine) => engine.Snapshot.Programs.Where(p => p.For == Fighters).Select(p => p.Id.Value).ToArray();
        var campaign = Vessel("campaign", learned: true);

        Assert.That(Listed(campaign), Is.EqualTo(new[] { "basic_fighter" }));
        campaign.State.Finds.AddRange(ProgramFinds.All(Shipped.Catalog).Skip(1).Select(id => new Find(id, new MissionId(2))));
        campaign.Advance(1);
        Assert.That(Listed(campaign), Is.EqualTo(new[] { "basic_fighter", "take_turns", "focus_fire", "stand_off" }));
        Assert.That(Listed(Vessel("default_vessel")), Is.EqualTo(new[] { "basic_fighter", "take_turns", "focus_fire", "stand_off" }));
    }

    /// <summary>What a player who does not program learns from: each tactic and each word is in some program that ships (Decision 13).</summary>
    [Test]
    public void EverythingToBeFound_IsInAPresetThatUsesIt() =>
        Assert.That(
            Shipped.Catalog.Programs.Where(p => p.For == Fighters).SelectMany(p => ProgramFinds.UsedBy(p.Rules, Shipped.Catalog)).Distinct(),
            Is.EquivalentTo(ProgramFinds.All(Shipped.Catalog)));
}
