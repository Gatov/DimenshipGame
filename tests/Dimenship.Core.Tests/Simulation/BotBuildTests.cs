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
/// A bot has a build, and a mission keeps what its bots carried (bot equipment spec, Decisions 2 and 7). The rule the rest
/// stands on is that a trip already flown reads the same after its bot is changed: nothing about a trip is saved but its
/// seed, programs and builds, so one looked up on the roster would be flown again by the bot that stands there now.
/// </summary>
public class BotBuildTests
{
    private static readonly FittingId SlowThruster = new("slow_thruster");
    private static readonly FittingId QuickLaser = new("quick_laser");
    private static readonly FittingId Tank = new("tank");

    /// <summary>A bot that flies at a tenth of the miner's acceleration, cuts twice as fast, and has 1,000 kg of hold left.</summary>
    private static readonly BotBuild Other = FieldVessel.MinerBuild
        .With("tool", QuickLaser).With("thruster", SlowThruster).With("power", Tank);

    /// <summary>The Rift's vessel with the parts <see cref="Other"/> is made of beside the miner's own.</summary>
    private static WorldBuilder Vessel() => FieldVessel.Builder()
        .Fitting(WorldBuilder.Tool(QuickLaser, new PurposeId("mining"), cutsPerTick: 400_000))
        .Fitting(WorldBuilder.Thruster(SlowThruster, force: 4_000, turnTicks: 6))
        .Fitting(WorldBuilder.Core(Tank, power: 0, volume: 600_000));

    private static MissionState Trip(SimulationEngine engine, MissionId id) => engine.Snapshot.Missions.Single(m => m.Id == id);

    /// <summary>Everything a report, a replay or a picture of a trip is drawn from, in one line to compare.</summary>
    private static string Reading(SimulationEngine engine, MissionId id)
    {
        var trip = Trip(engine, id);
        var run = trip.Run!;
        var moments = Enumerable.Range(0, (int)run.WorkTicks + 1).Select(t => t * 1000L);
        return string.Join("\n",
            new[] { $"{trip.Work}", string.Join(' ', trip.Builds.SelectMany(b => b.Sockets)), string.Join(' ', trip.Manifest) }
                .Concat(run.Bots.SelectMany(b => b).Select(l => l.ToString()))
                .Concat(run.Report.Select(FieldVessel.Text))
                .Concat(moments.Select(m => string.Join(' ', Enumerable.Range(0, run.Bots.Count).Select(bot => $"{run.Place(bot, m)} {run.Carried(bot, m)} {run.TurnTicks(bot)} {run.Carries(bot)}")) + $" {run.LandedAt(m)}")));
    }

    [Test]
    public void ABotIsEnrolled_WithEverySocketOfItsFrame_EmptyOnesToo()
    {
        var state = Shipped.State();
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Surveyor, 1);

        foreach (var bot in state.Bots.Bots)
        {
            var frame = Shipped.Catalog.Item(bot.Kind)!.Frame!;
            Assert.That(bot.Build.Frame, Is.EqualTo(bot.Kind));
            Assert.That(bot.Build.Sockets.Select(s => s.Socket), Is.EqualTo(frame.Sockets.Select(s => s.Name)));
            Assert.That(bot.Build.Sockets.Any(s => s.Fitting is null), Is.True, "fixture: no socket is empty");
            Assert.That(bot.Build, Is.EqualTo(Shipped.BasicSet(bot.Kind)));
        }

        Assert.That(state.Bots.Bots.Select(b => b.Kind), Is.EqualTo(new[] { DefaultVessel.Hauler, DefaultVessel.Surveyor }));
    }

    /// <summary>A catalog that has no set for a frame still has a bot of it: the frame, with nothing in any socket.</summary>
    [Test]
    public void ABot_NoPurposeHasASetFor_IsEnrolledEmpty()
    {
        var crate = new ItemId("crate");
        var engine = FieldVessel.Builder().Item(crate, bot: true).Engine();
        Roster.Put(engine.State, engine.Catalog, FieldVessel.Hangar, crate, 1);

        Assert.That(engine.State.Bots.Bots[^1].Build, Is.EqualTo(BotBuilds.Empty(engine.Catalog, crate)));
    }

    [Test]
    public void ALaunch_CopiesEachBotsBuild_InBayOrder()
    {
        var engine = Vessel().Engine();
        var (first, second) = (engine.State.Bots.Bots[0], engine.State.Bots.Bots[1]);
        second.Build = Other;

        var result = engine.Execute(new LaunchExpedition(FieldVessel.Pad, FieldVessel.Rift, new[] { second.Id, first.Id }));

        Assert.That(result, Is.InstanceOf<CommandAccepted>());
        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Bots, Is.EqualTo(new[] { second.Id, first.Id }));
        Assert.That(mission.Builds, Is.EqualTo(new[] { Other, FieldVessel.MinerBuild }), "bay 1's bot is the first named, whoever was enrolled first");
        Assert.That(Trip(engine, mission.Id).Builds, Is.EqualTo(mission.Builds));
    }

    /// <summary>
    /// One trip is over and one is at the site when both bots are given another build. Each is read again by an engine that
    /// has worked nothing out yet, as after a load, because the engine that flew them would answer out of what it kept.
    /// </summary>
    [Test]
    public void ATripUnderWay_AFinishedReport_AndAReplay_AreUnchanged_WhenTheBotsBuildIsChangedAfter()
    {
        var builder = Vessel();
        SimulationEngine Flown()
        {
            var flown = builder.Engine();
            Launches.Send(flown, FieldVessel.Pad, FieldVessel.Rift, 2);
            FieldVessel.UntilDelivered(flown);
            Launches.Send(flown, FieldVessel.Pad, FieldVessel.Rift, 2);
            flown.Advance(SimulationEngine.LaunchPreparationTicks + FieldVessel.Transit + 40);
            return flown;
        }

        var engine = Flown();
        var (over, away) = (engine.State.Missions.Missions[0], engine.State.Missions.Missions[1]);
        Assert.That((over.Phase, away.Phase), Is.EqualTo((MissionPhase.Delivered, MissionPhase.Working)), "fixture");
        var before = (Over: Reading(engine, over.Id), Away: Reading(engine, away.Id));

        // Loaded before the change, because no play refits a bot that is away and a save that says one was is refused.
        var loaded = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { builder.Scenario() });
        Assert.That(loaded.Errors, Is.Empty);
        foreach (var bot in engine.State.Bots.Bots.Concat(loaded.State!.Bots.Bots))
        {
            bot.Build = Other;
        }

        void Unchanged(SimulationEngine read, string when) => Assert.Multiple(() =>
        {
            Assert.That(Reading(read, over.Id), Is.EqualTo(before.Over), $"the trip that is over, {when}");
            Assert.That(Reading(read, away.Id), Is.EqualTo(before.Away), $"the trip under way, {when}");
        });

        Unchanged(new SimulationEngine(engine.Catalog, engine.State), "read afresh");
        var resumed = new SimulationEngine(engine.Catalog, loaded.State);
        Unchanged(resumed, "after a load");

        // And it comes home as it would have: on the tick, and with the load, of a bot nobody touched.
        var untouched = Flown();
        Assert.That(FieldVessel.UntilDelivered(resumed), Is.EqualTo(FieldVessel.UntilDelivered(untouched)));
        Assert.That(resumed.Available(FieldVessel.PadHold, FieldVessel.MatterMix), Is.EqualTo(untouched.Available(FieldVessel.PadHold, FieldVessel.MatterMix)));
        Unchanged(resumed, "once it is home");

        // The next one flies as the bots are now, or the fixture's other build would prove nothing.
        Launches.Send(resumed, FieldVessel.Pad, FieldVessel.Rift, 2);
        Launches.Send(untouched, FieldVessel.Pad, FieldVessel.Rift, 2);
        Assert.That(FieldVessel.UntilDelivered(resumed), Is.Not.EqualTo(FieldVessel.UntilDelivered(untouched)));
    }

    [Test]
    public void TwoBuildsInOneCrew_FlyAndCarryByTheirOwn()
    {
        var catalog = Vessel().Catalog();
        var program = catalog.Program(new ProgramId("nearest_rock"))!;
        var run = FieldRun.Of(
            catalog.Stratum(FieldVessel.Rift)!, catalog.Facility(new FacilityArchetypeId("pad_kind")),
            new[] { new CrewMember(FieldVessel.MinerBuild, program), new CrewMember(Other, program) }, catalog, seed: 7);

        Assert.Multiple(() =>
        {
            foreach (var (bay, build, cuts) in new[] { (1, FieldVessel.MinerBuild, 200_000L), (2, Other, 400_000L) })
            {
                var can = BotReading.Of(catalog, build);
                var legs = run.Bots[bay - 1];
                foreach (var leg in legs.Where(l => l.Kind == LegKind.Fly))
                {
                    Assert.That(leg.End - leg.Start, Is.EqualTo(Flight.Ticks(leg.From.DistanceTo(leg.To), can.Acceleration, can.TurnTicks)), $"bay {bay}: {leg}");
                }

                // A cut that filled the bot took its whole hold, at its own laser's rate, whatever its neighbour was doing.
                var full = legs.First(l => l.Kind == LegKind.Cut && run.Carried(bay - 1, l.End * 1000) == can.Hold);
                Assert.That(full.End - full.Start, Is.EqualTo((can.Hold + cuts - 1) / cuts), $"bay {bay}: {full}");
                Assert.That(legs.Max(l => run.Carried(bay - 1, l.End * 1000)), Is.EqualTo(can.Hold), $"bay {bay}");
            }
        });
        Assert.That((BotReading.Of(catalog, FieldVessel.MinerBuild).Hold, BotReading.Of(catalog, Other).Hold), Is.EqualTo((1_600_000L, 1_000_000L)), "fixture");
    }

    /// <summary>
    /// The first trips of a new game, as <c>ShippedExpeditionTests</c> pins them: a build that reads as the item once did
    /// moves no tick. The bots are looked at first, so what flew was the shipped set.
    /// </summary>
    [Test]
    public void ABotAlone_FliesAsItDid()
    {
        foreach (var (bots, work) in new[] { (1, FieldVessel.FirstWork), (2, FieldVessel.FirstWorkOfTwo) })
        {
            var state = Shipped.ReadyState();
            state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
            Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, bots);
            var engine = new SimulationEngine(Shipped.Catalog, state);
            Assert.That(state.Bots.Bots.Select(b => b.Build), Is.All.EqualTo(Shipped.BasicSet(DefaultVessel.Hauler)));

            Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift, bots);

            Assert.That(FieldVessel.UntilDelivered(engine), Is.EqualTo(FieldVessel.Trip(work)), $"{bots} flying");
            Assert.That(engine.Snapshot.Missions.Single().Work!.Amount, Is.EqualTo(8_000_000));
        }
    }
}
