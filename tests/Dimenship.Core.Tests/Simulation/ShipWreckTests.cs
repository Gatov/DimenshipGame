using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The fight that ships (drone swarm spec, step 5 of <i>What is built, in order</i>). Nothing here asks who wins, which is
/// <c>FightNumbersTests</c>'s: what is held is what no retune may break.
/// </summary>
public class ShipWreckTests
{
    private static readonly PurposeId Fighting = new("combat");
    private static readonly StratumDefinition Site = Shipped.Catalog.Stratum(new StratumId("ship_wreck"))!;
    private static readonly FacilityArchetype Pad = Shipped.Catalog.Facilities.First(f => f.CraftBays > 0);
    private static readonly FacilityProgram Fighter = Shipped.Catalog.Program(new ProgramId("basic_fighter"))!;

    /// <summary>Take the nearest and never go home, so a crew alone among enough drones is lost.</summary>
    private static readonly ProgramRule[] ToTheEnd = { SwarmVessel.Attack };

    private static IReadOnlyList<string> Report(FieldRun run, IReadOnlyDictionary<int, string> crew) => run.Report.Select(n => RunNoteText.Of(n, crew)).ToList();

    [Test]
    public void TheShipWreck_IsOneSwarmAndNoRocks_AndYieldsNothingByItself()
    {
        Assert.That((Site.Kind, Site.Purpose, Site.Field!.HasRocks), Is.EqualTo((MissionKind.Combat, (PurposeId?)Fighting, false)));
        Assert.That(Site.Field.Swarm, Is.Not.Null);
        Assert.That(Site.Brings, Is.Empty);
        Assert.That(Site.Yields.Single().Item, Is.EqualTo(Shipped.Catalog.Scrap), "what lands is what the reactor recycles");
        Assert.That(Shipped.Catalog.Schematics.All.Any(s => s.Inputs.Any(i => i.Item == Shipped.Catalog.Scrap)), Is.True);
    }

    [Test]
    public void TheSwarmsProgram_IsNotInTheLibrary()
    {
        var swarm = Site.Field!.Swarm!.Program;

        Assert.That(Shipped.Catalog.SwarmProgram(swarm), Is.Not.Null);
        Assert.That(Shipped.Catalog.Program(swarm), Is.Null);
        Assert.That(Shipped.StockedEngine().Snapshot.Programs.Select(p => p.Id), Has.None.EqualTo(swarm));
    }

    /// <summary>
    /// Two, so that range against following is a choice from the first build, and one plate, which either frame can carry (Decision 8). The
    /// long gun is the Hauler's alone (frame sizes spec, Decision 3).
    /// </summary>
    [Test]
    public void TwoWeaponsShip_AndOnePlate_AndEitherFrameCarriesThePlateAndAWeapon()
    {
        var weapons = Shipped.Catalog.Fittings.Where(f => f.Tool?.Weapon is not null).ToList();
        var plate = Shipped.Catalog.Fittings.Single(f => f.Part == PartKind.Armour);

        Assert.That(weapons, Has.Count.EqualTo(2));
        Assert.That(weapons.Select(w => w.Tool!.Purpose), Is.All.EqualTo(Fighting));
        foreach (var frame in new[] { DefaultVessel.Hauler, DefaultVessel.Surveyor })
        {
            var set = Shipped.Catalog.Purpose(Fighting)!.BasicSet(frame)!;
            Assert.That(set.Sockets.Single(s => s.Socket == "defense").Fitting, Is.EqualTo(plate.Id), "the shipped program keeps a bot without armour at the craft");
            var carried = weapons.Where(w => BotBuilds.Fault(Shipped.Catalog, set.With("tool", w.Id)) is null).ToList();
            Assert.That(carried, Has.Count.EqualTo(frame == DefaultVessel.Hauler ? 2 : 1), $"{frame}");
            foreach (var weapon in carried)
            {
                var build = set.With("tool", weapon.Id);
                Assert.That(BotReading.Of(Shipped.Catalog, build).Lack(Site.Field!), Is.EqualTo(BotLack.None), $"{weapon.Id} on {frame}");
            }
        }
    }

    /// <summary>
    /// <see cref="FieldRun.Of(StratumDefinition, FacilityArchetype?, IReadOnlyList{CrewMember}, ContentCatalog, ulong)"/> throws on a crew that
    /// has no weapon at a swarm. Every build the shipped parts allow, whole and with each part broken, is asked: those the launch takes fly.
    /// </summary>
    [Test]
    public void NoCrewALaunchAccepts_MakesTheRunThrow()
    {
        var parts = Shipped.Catalog.Fittings;
        var taken = 0;
        foreach (var frame in new[] { DefaultVessel.Hauler, DefaultVessel.Surveyor })
        {
            var empty = BotBuilds.Empty(Shipped.Catalog, frame);
            IEnumerable<BotBuild> builds = new[] { empty };
            foreach (var socket in new[] { "tool", "thruster", "power", "defense" })
            {
                var kind = Shipped.Catalog.Item(frame)!.Frame!.Sockets.Single(s => s.Name == socket).Kind;
                builds = builds.SelectMany(b => parts.Where(f => f.Kind == kind).Select(f => (FittingId?)f.Id).Prepend(null).Select(f => b.With(socket, f))).ToList();
            }

            foreach (var build in builds.Where(b => BotBuilds.Fault(Shipped.Catalog, b) is null))
            {
                foreach (var bot in build.Sockets.Where(s => s.Fitting is not null).Select(s => build.WithBroken(s.Socket)).Prepend(build))
                {
                    if (!SiteWork.Takes(Site, BotReading.Of(Shipped.Catalog, bot)))
                    {
                        continue;
                    }

                    taken++;
                    Assert.DoesNotThrow(() => FieldRun.Of(Site, Pad, new[] { new CrewMember(bot, Fighter) }, Shipped.Catalog, (ulong)taken), $"{bot}");
                }
            }
        }

        Assert.That(taken, Is.GreaterThan(100), "fixture: hardly anything was asked");
    }

    [Test]
    public void AMiner_IsNotTakenToTheShipWreck()
    {
        var engine = Engine(ShippedFight.Miner);
        Assert.That(engine.Snapshot.Location!.Standing, Is.EqualTo(LocationStanding.Good), "fixture");

        Assert.That(engine.Execute(new LaunchExpedition(DefaultVessel.DockA, Site.Id, new[] { new BotId(1) })), Is.InstanceOf<CommandRefused>());
    }

    /// <summary>
    /// The first anti-goal: a lost fight says what broke, when and to whom. Each part of the bot that the run says broke has its line with its
    /// tick, the fall has one, and the last says that nobody came home.
    /// </summary>
    [Test]
    public void ALostFight_SaysWhatBroke_WhenAndToWhom()
    {
        var (engine, trip) = Lost();
        var told = engine.Snapshot.Missions.Single(m => m.Id == trip.Id);
        var run = told.Run!;
        var name = CrewNames.Of(told, engine.Snapshot)[1];
        var report = Report(run, CrewNames.Of(told, engine.Snapshot));
        var plate = run.Outcomes[0].Broken.Any(b => b.Socket == "defense");

        Assert.That(report, Has.One.Contains($"{name} IS DOWN"));
        Assert.That(report.Any(line => line == $"{name} LOST ITS ARMOUR"), Is.EqualTo(plate));
        Assert.That(run.Report.Where(n => n.Kind is RunNoteKind.ArmourLost or RunNoteKind.PartBroken or RunNoteKind.BotDown or RunNoteKind.DroneDown).Select(n => n.At),
            Has.All.Not.Null);
        Assert.That(run.Report.Count(n => n.Kind == RunNoteKind.DroneDown), Is.EqualTo(Enumerable.Range(0, run.Drones.Count).Count(d => run.DroneDownAt(d) is not null)));
        Assert.That(report[^1], Is.EqualTo("EVERY BOT IS DOWN: THE CRAFT CAME HOME EMPTY"));
    }

    /// <summary>
    /// The last anti-goal: whatever a fight takes, a miner can be made again and flown. From the shipped opening's hangar with one fighter and
    /// nobody else, on the stock a vessel mines with.
    /// </summary>
    [Test]
    public void NoFightStrandsAVessel()
    {
        var (engine, _) = Lost();
        Assert.That(engine.State.Bots.Bots, Is.Empty);

        var order = OrderEngine.Place(engine, engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(ShippedFight.Miner, null))));
        OrderEngine.Until(engine, () => order.IsFinished && engine.State.Bots.Bots.Any(b => b.Hangar is not null));

        engine.Execute(new UnloadPad(DefaultVessel.DockA));
        Assert.That(engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift, new[] { engine.State.Bots.Bots.Single().Id })),
            Is.InstanceOf<CommandAccepted>());
    }

    /// <summary>The shipped set and program, at many swarms: a trip of theirs always ends, and says something of itself.</summary>
    [Test]
    public void EveryTripOfTheShippedSet_Ends_AndSaysHow()
    {
        var crew = Enumerable.Repeat(new CrewMember(Shipped.BasicSet("combat", DefaultVessel.Hauler), Fighter), 2).ToList();
        foreach (var seed in Enumerable.Range(1, 40))
        {
            var run = FieldRun.Of(Site, Pad, crew, Shipped.Catalog, (ulong)seed);

            Assert.That(run.WorkTicks, Is.Positive, $"seed {seed}: the set never left the craft");
            Assert.That(run.Report, Is.Not.Empty, $"seed {seed}");
            Assert.That(run.Landed, Is.LessThanOrEqualTo(FieldRun.MostLanded(Site, Pad)), $"seed {seed}");
        }
    }

    /// <summary>
    /// The demo runs on the campaign, and Robotics, Programs and the launch screen list what the catalog and the snapshot hold. One fighter waits aboard
    /// (demo fights spec, Decision 1), and it is the whole of what a campaign shows of a fight before the story opens one.
    /// </summary>
    [Test]
    public void TheCampaign_StartsWithNothingOfAFight_ButOneFighter()
    {
        var campaign = Shipped.Scenarios.Single(s => s.Id == "campaign");
        Assert.That(campaign.StoryLocks, Is.True);

        var engine = SimulationEngine.NewGame(Shipped.Catalog, campaign);
        Assert.That(engine.Snapshot.Programs.Where(p => p.For == ProgramFor.OfPurpose(Fighting)), Is.Empty);
        Assert.That(
            engine.State.Bots.Bots.Where(b => StoryLock.FirstClosed(b.Build, Shipped.Catalog, true, engine.State.StoryFlags) is not null).Select(b => b.Build),
            Is.EqualTo(new[] { Shipped.Catalog.Purpose(Fighting)!.BasicSet(DefaultVessel.Hauler)! }));
    }

    /// <summary>These bots aboard, and the ship wreck found, which is good for one trip.</summary>
    private static SimulationEngine Engine(params BotBuild[] bots)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.StockedVessel);
        state.Vessel.Computer!.Found = new FoundSite(Site.Id, state.Clock.Tick);
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        foreach (var build in bots)
        {
            Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, build);
        }

        return new SimulationEngine(Shipped.Catalog, state);
    }

    /// <summary>A lone surveyor with no armour, told to fight to the end: the first seed it is lost at, flown and docked.</summary>
    private static (SimulationEngine Engine, Mission Trip) Lost()
    {
        for (var skipped = 0; skipped < 40; skipped++)
        {
            var engine = Engine(Shipped.BasicSet("combat", DefaultVessel.Surveyor).With("defense", null));
            for (var i = 0; i < skipped; i++)
            {
                engine.State.Random.Next(RngDomain.Mission);
            }

            var program = ((CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfPurpose(Fighting), "To the end", ToTheEnd))).Program!.Value;
            Assert.That(engine.Execute(new SetBotProgram(new BotId(1), program)), Is.InstanceOf<CommandAccepted>());
            Assert.That(engine.Execute(new LaunchExpedition(DefaultVessel.DockA, Site.Id, new[] { new BotId(1) })), Is.InstanceOf<CommandAccepted>());
            var trip = engine.State.Missions.Missions[^1];
            for (var tick = 0; trip.IsUnderWay; tick++)
            {
                Assert.That(tick, Is.LessThan(2_000), "the craft never came home");
                engine.Advance(1);
                Roster.AssertHolds(engine);
            }

            if (trip.Phase == MissionPhase.Lost)
            {
                return (engine, trip);
            }
        }

        throw new InvalidOperationException("fixture: a bare bot told to fight to the end was lost at none of 40 swarms.");
    }
}
