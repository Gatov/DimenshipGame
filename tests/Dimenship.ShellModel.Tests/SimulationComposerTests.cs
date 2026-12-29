using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The simulation's setup on the shipped vessel (trip simulation spec, Decisions 5 to 8, 10 and 11), driven the way the
/// launch screen drives any setup: a choice, then a refresh against the latest snapshot.
/// </summary>
[TestFixture]
public sealed class SimulationComposerTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly BotId First = new(1);
    private static readonly BotId Second = new(2);
    private static readonly BotId Third = new(3);

    private static ProgramId NearestRock => Runs.NearestRock.Id;

    /// <summary>The shipped vessel with one trip of two miners home from the Rift.</summary>
    private static Vessel Home()
    {
        var vessel = new Vessel();
        vessel.Commission(DockA);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.Engine.Advance(1);
        Launches.Send(vessel.Engine, DockA, Runs.RiftId, 2);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        return vessel;
    }

    /// <summary>Unloads the pad and sends <paramref name="bots"/> to the Rift again, without waiting for them.</summary>
    private static void LaunchAgain(Vessel vessel, int bots)
    {
        var engine = vessel.Engine;
        Assert.That(engine.Execute(new UnloadPad(DockA)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1_000);
        Launches.Send(engine, DockA, Runs.RiftId, bots);
    }

    /// <summary>A second trip of both miners, home: two fields on offer.</summary>
    private static Vessel HomeTwice()
    {
        var vessel = Home();
        LaunchAgain(vessel, 2);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        return vessel;
    }

    /// <summary>Orders a refit with nothing of its material aboard, so no factory loads it and the bot waits in the hangar.</summary>
    private static void OrderARefitOf(Vessel vessel, BotId bot)
    {
        var engine = vessel.Engine;
        engine.State.Vessel.Storages.Single(s => s.Id == engine.State.Vessel.Hold).Stock.RemoveAll(s => s.Item == new ItemId("basic_metals"));
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(BotOrder.Refit(engine.Snapshot, bot, Smaller))));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
    }

    /// <summary>A miner refitted with another thruster: the same frame and the same work, and another build.</summary>
    private static BotBuild Smaller => Runs.MinerBuild.With("thruster", new FittingId("compact_thruster"));

    /// <summary>Spread Out, written on the vessel as the player writes a program.</summary>
    private static ProgramId WriteSpreadOut(Vessel vessel)
    {
        var result = vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Spread Out", Runs.SpreadOut.Rules));
        return ((CommandAccepted)result).Program!.Value;
    }

    private static SimulationComposer Open(Vessel vessel, SimulationSetup? setup = null, MissionId? field = null) =>
        new(Vessel.Catalog, vessel.Engine.Snapshot, setup ?? new SimulationSetup(), field);

    private static string NameOf(Vessel vessel, BotId bot) => vessel.Engine.Snapshot.Bots.Single(b => b.Id == bot).Name;

    [Test]
    public void ItOpensOnTheLatestField_FilledAsItWasFlown()
    {
        var vessel = HomeTwice();
        var composer = Open(vessel);
        var latest = vessel.Engine.Snapshot.Missions.MaxBy(m => m.DepartedAtTick)!;

        Assert.That(composer.Fields, Has.Count.EqualTo(2));
        Assert.That(composer.Field, Is.SameAs(composer.Fields[0]));
        Assert.That(composer.Field.Trip.Id, Is.EqualTo(latest.Id));
        Assert.That(composer.Bays.Select(b => (b.Number, b.Open, b.Bot)), Is.EqualTo(new[] { (1, true, (BotId?)First), (2, true, (BotId?)Second) }));
        Assert.That(composer.Crew, Is.EqualTo(2));
        Assert.That(composer.Trip!.Run, Is.EqualTo(composer.Field.Flown), "nothing has changed since: the simulation and the world agree");
        Assert.That(composer.Readout, Is.EqualTo(SimulationWords.Readout(composer.Field.FlownTicks, composer.Field.FlownTicks)));
        Assert.That(
            composer.Line,
            Is.EqualTo(SimulationWords.Line(2, composer.Estimate.Work, composer.Field.Flown.Landed, composer.Field.Flown.Landed)),
            "and it lands what the trip landed");
        Assert.That(
            composer.SiteTitle,
            Is.EqualTo(SimulationWords.FieldOf(Runs.Rift.Label, Units.FormatSimTime(latest.DepartedAtTick))));
    }

    [Test]
    public void OpenedOnATrip_ItTakesThatTripsField()
    {
        var vessel = HomeTwice();
        var older = vessel.Engine.Snapshot.Missions.MinBy(m => m.DepartedAtTick)!;

        var composer = Open(vessel, field: older.Id);

        Assert.That(composer.Field.Trip.Id, Is.EqualTo(older.Id));
        Assert.That(composer.Field, Is.SameAs(composer.Fields[1]), "the latest is first");
        Assert.That(composer.Trip!.Run, Is.EqualTo(older.Run));
    }

    [Test]
    public void WithNoFieldOnOffer_ThereIsNoSetup()
    {
        Assert.That(() => Open(new Vessel()), Throws.InvalidOperationException);
        Assert.That(() => Open(Home(), field: new MissionId(99)), Throws.ArgumentException);
    }

    /// <summary>The kind and the site are the field's trip's (Decision 7), so the screen's two lists hold one entry each.</summary>
    [Test]
    public void TheKindAndTheSite_AreTheFieldsAndNothingElse()
    {
        ILaunchSetup setup = Open(Home());

        Assert.That(setup.Kinds, Is.EqualTo(new[] { MissionKind.Mining }));
        Assert.That(setup.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(setup.Sites.Select(s => s.Id), Is.EqualTo(new[] { Runs.RiftId }));
        Assert.That(setup.Site.Id, Is.EqualTo(Runs.RiftId));
        Assert.That(setup.KindLock(MissionKind.Mining), Is.Null);
        Assert.That(setup.SiteLock(Runs.RiftId), Is.Null);
        Assert.That(setup.ChooseKind(MissionKind.Mining), Is.True);
        Assert.That(setup.ChooseSite(Runs.RiftId), Is.True);
        Assert.That(setup.ChooseKind(MissionKind.Investigation), Is.False);
        Assert.That(setup.ChooseSite(new StratumId("native_day_behind")), Is.False);
        Assert.That(setup.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, Second }), "choosing what is chosen changes nothing");
        Assert.That(setup.PadName, Is.EqualTo("PAD 1"));
        Assert.That(setup.Dock, Is.SameAs(Runs.Dock));
        Assert.That(setup.MissionNote, Is.Null);
    }

    /// <summary>A copy flies a field a past trip found, so neither the story nor a scan has anything to hold back, and nothing about it runs out.</summary>
    [Test]
    public void ASimulation_HasNoLocks()
    {
        var home = Home().Engine.Snapshot;
        var location = new LocationReading(new StratumId("ship_wreck"), home.Tick, home.Tick + 100, LocationStanding.Good);
        ILaunchSetup setup = new SimulationComposer(Vessel.Catalog, home with { StoryLocks = true, Location = location }, new SimulationSetup());

        Assert.That(Enum.GetValues<MissionKind>().Select(setup.KindLock), Is.All.Null);
        Assert.That(Vessel.Catalog.Strata.Select(s => setup.SiteLock(s.Id)), Is.All.Null);
        Assert.That(Vessel.Catalog.Strata.Select(s => setup.ExpiresIn(s.Id)), Is.All.Null);
        Assert.That(setup.Ready, Is.True);
    }

    [Test]
    public void TheScreensWords_AreASimulations()
    {
        ILaunchSetup setup = Open(Home());
        var words = setup.Words;

        Assert.That(setup.Title, Is.EqualTo("SIMULATION · SHALLOW RIFT"));
        Assert.That(words.Confirm, Is.EqualTo(SimulationWords.Run));
        Assert.That(new[] { words.Consequence(1), words.Consequence(2) }, Is.All.EqualTo(SimulationWords.NothingIsSent));
        Assert.That(words.Headline, Is.EqualTo(SimulationWords.Headline));
        Assert.That(words.Stock, Is.EqualTo(SimulationWords.YourBots));
        Assert.That(words.AddABot, Is.EqualTo(SimulationWords.AddAVirtualBot));
        Assert.That(words.NothingAboard, Is.EqualTo(SimulationWords.NoBotAboard));
        Assert.That(
            new[] { words.Confirm, words.Consequence(1), words.AddABot, words.NoneToAdd, words.NoBotFree, words.Headline, words.Stock, words.NoStock, words.NothingAboard },
            Has.None.Matches<string>(w => w.Contains("LAUNCH", StringComparison.OrdinalIgnoreCase) || w.Contains("HANGAR", StringComparison.OrdinalIgnoreCase)),
            "nothing is launched and no hangar is asked");
    }

    [Test]
    public void EveryMiningBot_CanFillABay_WhereverItIs()
    {
        var vessel = Home();
        LaunchAgain(vessel, 1);
        OrderARefitOf(vessel, Second);
        var composer = Open(vessel);
        composer.Fill(1, null);
        composer.Fill(2, null);

        Assert.That(
            composer.BotsFor(1).Select(b => (b.Id, b.Where, b.Refused)),
            Is.EqualTo(new[] { (First, (string?)"AWAY · PAD 1", false), (Second, (string?)"WAITING FOR REFIT", false) }));
        Assert.That(composer.BotsFor(1).Select(b => b.Name), Is.EqualTo(new[] { NameOf(vessel, First), NameOf(vessel, Second) }),
            "the roster's names: the view marks a copy");
        Assert.That(composer.Stock.Select(b => (b.Id, b.Where, b.Aboard)),
            Is.EqualTo(new[] { (First, (string?)"AWAY · PAD 1", false), (Second, (string?)"WAITING FOR REFIT", false) }));
        Assert.That(composer.Fill(1, Second), Is.True);
        Assert.That(composer.Fill(2, First), Is.True);
        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { Second, First }));
        Assert.That(composer.Stock.Select(b => b.Aboard), Is.All.True);
        Assert.That(composer.Trip, Is.Not.Null);
    }

    [Test]
    public void ABotOfAnotherPurpose_IsNotOffered()
    {
        var vessel = Home();
        vessel.PutInHangar(Runs.Set(Runs.Evidence, new ItemId("surveyor")));
        vessel.Engine.Advance(1);
        var composer = Open(vessel);
        composer.Fill(1, null);
        composer.Fill(2, null);

        Assert.That(vessel.Engine.Snapshot.Bots.Select(b => b.Id), Does.Contain(Third), "fixture");
        Assert.That(composer.BotsFor(1).Concat(composer.BotsFor(2)).Concat(composer.Stock).Select(b => b.Id), Has.None.EqualTo(Third));
        Assert.That(composer.Fill(1, Third), Is.False);
        Assert.That(composer.Bays[0].Bot, Is.Null);
    }

    [Test]
    public void OneBot_FillsOneBay()
    {
        var composer = Open(Home());

        Assert.That(composer.BotsFor(1).Select(b => b.Id), Is.EqualTo(new[] { First }), "its own");
        Assert.That(composer.BotsFor(2).Select(b => b.Id), Is.EqualTo(new[] { Second }));
        Assert.That(composer.Fill(2, First), Is.False);
        Assert.That(composer.Fill(3, First), Is.False, "the craft has two bays");
        Assert.That(composer.Fill(0, First), Is.False);
        Assert.That(composer.Fill(1, new BotId(99)), Is.False, "nobody");
        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, Second }));
    }

    [Test]
    public void AProgramPickedForACopy_ChangesNothingAboard()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var setup = new SimulationSetup();
        var composer = Open(vessel, setup);

        Assert.That(composer.ProgramsFor(1).Select(p => p.Id), Is.EqualTo(new[] { NearestRock, spread }), "built in first");
        Assert.That(composer.ChooseProgram(1, spread), Is.Null, "nothing to send");
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, NearestRock }));
        Assert.That(setup.Programs, Is.EquivalentTo(new Dictionary<BotId, ProgramId> { [First] = spread }));
        Assert.That(vessel.Engine.Snapshot.Bots.Select(b => b.Program), Is.All.EqualTo(NearestRock));
        Assert.That(composer.BotsFor(1).Single().Program, Is.EqualTo(NearestRock), "a bot's row says what the bot keeps");

        Assert.That(composer.ChooseProgram(1, new ProgramId("basic")), Is.Null, "a factory's program");
        Assert.That(composer.ChooseProgram(1, new ProgramId("user:99")), Is.Null, "no such program");
        Assert.That(composer.Bays[0].Program, Is.EqualTo(spread), "neither is a pick");

        composer.ChooseProgram(1, NearestRock);
        Assert.That(setup.Programs, Is.Empty, "the bot's own program is no pick");
    }

    [Test]
    public void AnotherProgram_ChangesTheReadout()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);

        composer.ChooseProgram(1, spread);
        composer.ChooseProgram(2, spread);

        Assert.That(composer.Trip!.Run, Is.Not.EqualTo(composer.Field.Flown));
        Assert.That(composer.Trip.Ticks, Is.Not.EqualTo(composer.Field.FlownTicks), "fixture: on this field the two programs differ in length");
        Assert.That(composer.Readout, Is.EqualTo(SimulationWords.Readout(composer.Trip.Ticks, composer.Field.FlownTicks)));
    }

    /// <summary>The estimate is the trip itself (Decision 8): the field is known, so nothing is a range or a sample.</summary>
    [Test]
    public void TheEstimate_IsTheTripItself()
    {
        var composer = Open(Home());
        var trip = composer.Trip!;
        var estimate = composer.Estimate;

        Assert.That(estimate.Total, Is.EqualTo(trip.Ticks));
        Assert.That(
            (estimate.Prep, estimate.Out, estimate.Work, estimate.Back),
            Is.EqualTo(((long)SimulationEngine.LaunchPreparationTicks, (long)Runs.Rift.TransitTicks, (long)trip.Run.WorkTicks, (long)Runs.Rift.TransitTicks)));
        Assert.That(estimate.Typical, Is.EqualTo(new TripRange(trip.Ticks, trip.Ticks, trip.Ticks)));
        Assert.That(estimate.Sampled, Is.False);
        Assert.That(estimate.Saving, Is.Zero, "no one-bot trip is drawn beside a simulation");
    }

    [Test]
    public void AGift_IsOfferedForEachCopyThatFliesAnotherProgram()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);

        Assert.That(composer.Gifts, Is.Empty);

        composer.ChooseProgram(2, spread);

        Assert.That(composer.Gifts, Is.EqualTo(new[]
        {
            new ProgramGift(2, SimulationWords.Give("Spread Out", NameOf(vessel, Second)), new SetBotProgram(Second, spread), null),
        }));
    }

    [Test]
    public void AGiftForABotThatIsAway_SaysSo()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        LaunchAgain(vessel, 1);
        var composer = Open(vessel);

        composer.ChooseProgram(1, spread);
        composer.ChooseProgram(2, spread);

        Assert.That(composer.Gifts.Select(g => (g.Bay, g.Refused)), Is.EqualTo(new[]
        {
            (1, (string?)$"{NameOf(vessel, First)} IS AWAY · PAD 1"), (2, null),
        }));
        Assert.That(vessel.Engine.Execute(composer.Gifts[0].Command), Is.InstanceOf<CommandRefused>(), "which is why it says so");
    }

    /// <summary>
    /// A trip that has been flown offers the same gifts as the setup that flew it, read off the vessel as it is now
    /// (Decision 10): the replay shows them after the setup has closed, when the bot may have come home or been given it.
    /// </summary>
    [Test]
    public void AFlownTripsGifts_AreTheSetups_AndFollowTheVessel()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);
        composer.ChooseProgram(2, spread);
        var trip = composer.Trip!;

        Assert.That(ProgramGift.Of(trip.Crew, vessel.Engine.Snapshot), Is.EqualTo(composer.Gifts));
        Assert.That(composer.Gifts, Has.Count.EqualTo(1));

        Assert.That(vessel.Engine.Execute(composer.Gifts.Single().Command), Is.InstanceOf<CommandAccepted>());

        Assert.That(ProgramGift.Of(trip.Crew, vessel.Engine.Snapshot), Is.Empty, "given, so nothing is left to give");
    }

    [Test]
    public void AFlownTripsGift_ForABotThatHasSinceLeft_SaysSo()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);
        composer.ChooseProgram(1, spread);
        var trip = composer.Trip!;

        Assert.That(ProgramGift.Of(trip.Crew, vessel.Engine.Snapshot).Select(g => g.Refused), Is.EqualTo(new string?[] { null }));

        LaunchAgain(vessel, 1);

        Assert.That(
            ProgramGift.Of(trip.Crew, vessel.Engine.Snapshot).Select(g => g.Refused),
            Is.EqualTo(new string?[] { $"{NameOf(vessel, First)} IS AWAY · PAD 1" }));
    }

    /// <summary>A program deleted since the flight is not offered: the kernel would refuse it, and the button would do nothing.</summary>
    [Test]
    public void AProgramDeletedSinceTheFlight_IsNotOffered()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);
        composer.ChooseProgram(1, spread);
        var trip = composer.Trip!;

        Assert.That(vessel.Engine.Execute(new DeleteProgram(spread)), Is.InstanceOf<CommandAccepted>());

        Assert.That(ProgramGift.Of(trip.Crew, vessel.Engine.Snapshot), Is.Empty);
    }

    /// <summary>
    /// A bot refitted for other work since the flight is offered no gift: the kernel refuses a program that is not for
    /// the bot's tool, and a GIVE button on a replay has no line to say so on.
    /// </summary>
    [Test]
    public void AGiftForABotNowFittedForOtherWork_IsNotOffered()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);
        composer.ChooseProgram(1, spread);
        var trip = composer.Trip!;
        var snapshot = vessel.Engine.Snapshot;
        Assert.That(ProgramGift.Of(trip.Crew, snapshot), Has.Count.EqualTo(1));

        WorldSnapshot Refitted(PurposeId? purpose) =>
            snapshot with { Bots = snapshot.Bots.Select(b => b.Id == First ? b with { Purpose = purpose } : b).ToList() };

        Assert.That(ProgramGift.Of(trip.Crew, Refitted(new PurposeId("evidence"))), Is.Empty, "a tool for other work");
        Assert.That(ProgramGift.Of(trip.Crew, Refitted(null)), Is.Empty, "no tool");
    }

    /// <summary>
    /// A program that reads as the one a copy already flew is still another program: the trip names the one picked, or
    /// the setup would offer to give it and the replay of that trip would not.
    /// </summary>
    [Test]
    public void AProgramThatReadsTheSame_IsStillTheOnePicked()
    {
        var vessel = Home();
        var added = vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Same Again", Runs.NearestRock.Rules));
        var same = ((CommandAccepted)added).Program!.Value;
        var composer = Open(vessel);
        Assert.That(composer.Trip!.Crew[0].Program.Id, Is.EqualTo(NearestRock));

        composer.ChooseProgram(1, same);

        Assert.That(composer.Trip!.Crew[0].Program.Id, Is.EqualTo(same));
        Assert.That(ProgramGift.Of(composer.Trip.Crew, vessel.Engine.Snapshot), Is.EqualTo(composer.Gifts));
    }

    /// <summary>The site's entry counts the rocks of the field chosen, so it is read again when another field is.</summary>
    [Test]
    public void TheSitesRocks_AreTheChosenFields()
    {
        var vessel = HomeTwice();
        var composer = Open(vessel);
        Assert.That(composer.SiteRocks, Is.EqualTo(SimulationWords.RocksAsFound(composer.Fields[0].Rocks)));

        composer.ChooseField(composer.Fields[1].Trip.Id);

        Assert.That(composer.SiteRocks, Is.EqualTo(SimulationWords.RocksAsFound(composer.Fields[1].Rocks)));
    }

    /// <summary>The one real change a simulation leads to (Decision 10): once given, the bot keeps it and there is nothing left to give.</summary>
    [Test]
    public void AGiftGiven_IsTheBotsProgram_AndIsOfferedNoMore()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var setup = new SimulationSetup();
        var composer = Open(vessel, setup);
        composer.ChooseProgram(1, spread);

        Assert.That(vessel.Engine.Execute(composer.Gifts.Single().Command), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Gifts, Is.Empty);
        Assert.That(composer.Bays[0].Program, Is.EqualTo(spread));
        Assert.That(setup.Programs, Is.Empty, "a pick is what differs from the bot's own");
        Assert.That(vessel.Engine.Snapshot.Bots.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, NearestRock }));
    }

    [Test]
    public void WithNobodyAboard_ThereIsNothingToRun()
    {
        var composer = Open(Home());

        Assert.That(composer.Ready, Is.True);
        Assert.That(composer.Fill(1, null), Is.True);
        Assert.That(composer.Fill(2, null), Is.True);

        Assert.That(composer.Crew, Is.Zero);
        Assert.That(composer.Ready, Is.False);
        Assert.That(composer.Trip, Is.Null);
        Assert.That(composer.Readout, Is.Null);
        Assert.That(composer.Line, Is.Null);
        Assert.That(composer.Gifts, Is.Empty);
        Assert.That(composer.Estimate.Work, Is.Zero, "the craft's own flight, which the trip bar still draws");
        Assert.That(composer.Bays.Select(b => (b.Open, b.Bot, b.Note)), Is.All.EqualTo((true, (BotId?)null, (string?)null)));
    }

    [Test]
    public void ChoosingAnotherField_KeepsTheCrew()
    {
        var vessel = HomeTwice();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);
        var older = composer.Fields[1];
        composer.Fill(1, null);
        composer.ChooseProgram(2, spread);

        Assert.That(composer.ChooseField(older.Trip.Id), Is.True);

        Assert.That(composer.Field, Is.SameAs(older));
        Assert.That(composer.Bays.Select(b => (b.Bot, b.Program)), Is.EqualTo(new[] { ((BotId?)null, (ProgramId?)null), (Second, spread) }));
        Assert.That(composer.Trip!.Field, Is.SameAs(older));
        Assert.That(composer.ChooseField(new MissionId(99)), Is.False, "no such field");
        Assert.That(composer.Field, Is.SameAs(older));
    }

    [Test]
    public void TheSetup_ComesBackAsItWasLeft()
    {
        var vessel = HomeTwice();
        var spread = WriteSpreadOut(vessel);
        var setup = new SimulationSetup();
        var left = Open(vessel, setup);
        left.ChooseField(left.Fields[1].Trip.Id);
        left.Fill(1, null);
        left.ChooseProgram(2, spread);

        var back = Open(vessel, setup);

        Assert.That(back.Field.Trip.Id, Is.EqualTo(left.Field.Trip.Id));
        Assert.That(back.Bays, Is.EqualTo(left.Bays));
        Assert.That(back.Bays.Select(b => (b.Bot, b.Program)), Is.EqualTo(new[] { ((BotId?)null, (ProgramId?)null), (Second, spread) }));
        Assert.That(back.Trip!.Run, Is.EqualTo(left.Trip!.Run));
    }

    /// <summary>Opening on a trip is a new question, so it is filled as that trip flew and what was left is put aside.</summary>
    [Test]
    public void OpenedOnATrip_ItIsFilledAsFlown_WhateverWasLeft()
    {
        var vessel = HomeTwice();
        var spread = WriteSpreadOut(vessel);
        var setup = new SimulationSetup();
        var left = Open(vessel, setup);
        left.Fill(1, null);
        left.ChooseProgram(2, spread);

        var opened = Open(vessel, setup, left.Fields[1].Trip.Id);

        Assert.That(opened.Bays.Select(b => (b.Bot, b.Program)), Is.EqualTo(new[] { ((BotId?)First, (ProgramId?)NearestRock), (Second, NearestRock) }));
        Assert.That(setup.Field, Is.EqualTo(left.Fields[1].Trip.Id));
    }

    [Test]
    public void AParkedFieldNoLongerOnOffer_OpensTheLatestAsFlown()
    {
        var vessel = Home();
        var setup = new SimulationSetup { Field = new MissionId(99) };
        setup.Bots[1] = Second;

        var composer = Open(vessel, setup);

        Assert.That(composer.Field, Is.SameAs(composer.Fields[0]));
        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, Second }));
    }

    /// <summary>Review focus 1: a copy is the bot as it is fitted now (Decision 5), and a refresh says what now is.</summary>
    [Test]
    public void ARefitSinceTheTrip_IsWhatTheCopyFlies()
    {
        var vessel = Home();
        var snapshot = vessel.Engine.Snapshot;
        var composer = Open(vessel);
        var before = composer.Trip!;

        composer.Refresh(snapshot with { Bots = new[] { snapshot.Bots[0] with { Build = Smaller }, snapshot.Bots[1] } });

        Assert.That(before.Crew.Select(c => c.Build), Is.All.EqualTo(Runs.MinerBuild), "fixture");
        Assert.That(composer.Trip!.Crew.Select(c => c.Build), Is.EqualTo(new[] { Smaller, Runs.MinerBuild }));
        Assert.That(composer.Field.Flown, Is.EqualTo(before.Run), "as flown is the build it left with");
    }

    /// <summary>Review focus 1.</summary>
    [Test]
    public void ABotGoneFromTheRoster_EmptiesItsBay()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var snapshot = vessel.Engine.Snapshot;
        var setup = new SimulationSetup();
        var composer = Open(vessel, setup);
        composer.ChooseProgram(1, spread);

        composer.Refresh(snapshot with { Bots = snapshot.Bots.Skip(1).ToList() });

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { null, Second }));
        Assert.That(composer.Trip!.Crew.Select(c => c.Bot), Is.EqualTo(new[] { Second }));
        Assert.That(composer.Gifts, Is.Empty);
        Assert.That(setup.Bots.Values, Is.EqualTo(new[] { Second }), "no bay holds an id of a bot that is gone");
        Assert.That(setup.Programs, Is.Empty);
        Assert.That(composer.BotsFor(1).Select(b => b.Id), Is.Empty);

        composer.Refresh(snapshot with { Bots = Array.Empty<BotState>() });

        Assert.That(composer.Trip, Is.Null);
        Assert.That(composer.Stock, Is.Empty);
    }

    /// <summary>Review focus 2.</summary>
    [Test]
    public void APickedProgramThatIsDeleted_FallsBackToTheBots()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var snapshot = vessel.Engine.Snapshot;
        var composer = Open(vessel);
        composer.ChooseProgram(1, spread);

        composer.Refresh(snapshot with { Programs = snapshot.Programs.Where(p => p.Id != spread).ToList() });

        Assert.That(composer.Bays[0].Program, Is.EqualTo(NearestRock));
        Assert.That(composer.Gifts, Is.Empty);
        Assert.That(composer.Trip!.Run, Is.EqualTo(composer.Field.Flown));
    }

    /// <summary>Review focus 2: a simulation already run is the trip it showed, whatever is deleted afterwards.</summary>
    [Test]
    public void ARunSimulation_KeepsTheProgramItFlew()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var snapshot = vessel.Engine.Snapshot;
        var composer = Open(vessel);
        composer.ChooseProgram(1, spread);
        var run = composer.Trip!;

        composer.Refresh(snapshot with { Programs = snapshot.Programs.Where(p => p.Id != spread).ToList() });

        Assert.That(run.Crew[0].Program.Id, Is.EqualTo(spread));
        Assert.That(run.Crew[0].Program.Rules, Is.EqualTo(Runs.SpreadOut.Rules));
        Assert.That(composer.Trip, Is.Not.SameAs(run));
    }

    /// <summary>Review focus 2: an edited program is flown as it now reads.</summary>
    [Test]
    public void APickedProgramThatIsEdited_IsFlownAsItNowReads()
    {
        var vessel = Home();
        var spread = WriteSpreadOut(vessel);
        var composer = Open(vessel);
        composer.ChooseProgram(1, spread);
        var before = composer.Trip!;

        Assert.That(vessel.Engine.Execute(new ChangeProgram(spread, Runs.FreeFirst.Rules)), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Trip, Is.Not.SameAs(before));
        Assert.That(composer.Trip!.Crew[0].Program.Rules, Is.EqualTo(Runs.FreeFirst.Rules));
        Assert.That(before.Crew[0].Program.Rules, Is.EqualTo(Runs.SpreadOut.Rules));
    }

    /// <summary>The screen reads the trip on every snapshot, so a crew is flown once until what decides the flight changes.</summary>
    [Test]
    public void TheTrip_IsFlownOnce_UntilWhatDecidesItChanges()
    {
        var vessel = Home();
        var composer = Open(vessel);
        var first = composer.Trip;

        composer.Refresh(vessel.Engine.Snapshot);
        vessel.Engine.Advance(10);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Trip, Is.SameAs(first));

        composer.Fill(2, null);
        var alone = composer.Trip;
        composer.Fill(2, Second);

        Assert.That(alone, Is.Not.SameAs(first));
        Assert.That(alone!.Crew, Has.Count.EqualTo(1));
        Assert.That(composer.Trip!.Run, Is.EqualTo(first!.Run));
    }

    /// <summary>Review focus 3.</summary>
    [Test]
    public void ASetupParkedForAWorld_GoesWithIt()
    {
        var parked = new ParkedState();
        var setup = parked.Get<SimulationSetup>();
        Open(Home(), setup);

        Assert.That(SimulationSetup.Lifetime, Is.EqualTo(ParkedLifetime.World));
        Assert.That(parked.Find<SimulationSetup>(), Is.SameAs(setup));
        Assert.That(setup.Bots, Is.Not.Empty, "fixture: it holds the old world's bots");

        parked.DropWorld();

        Assert.That(parked.Find<SimulationSetup>(), Is.Null);
    }

    [Test]
    public void AnyNumberOfSimulations_LeaveTheSaveAsItWas()
    {
        var vessel = HomeTwice();
        var spread = WriteSpreadOut(vessel);
        var before = WorldSave.Write(Vessel.Catalog, vessel.Engine.State);
        var composer = Open(vessel);
        var trips = new HashSet<long>();

        for (var i = 0; i < 50; i++)
        {
            composer.ChooseField(composer.Fields[i % 2].Trip.Id);
            composer.Fill(1 + (i % 2), i % 3 == 0 ? null : i % 2 == 0 ? First : Second);
            composer.ChooseProgram(1 + (i % 2), i % 4 < 2 ? spread : NearestRock);
            composer.Refresh(vessel.Engine.Snapshot);
            trips.Add(composer.Trip?.Ticks ?? 0);
            _ = composer.Gifts;
            _ = composer.Estimate;
        }

        Assert.That(trips, Has.Count.GreaterThan(2), "fixture: several different trips were flown");
        Assert.That(WorldSave.Write(Vessel.Catalog, vessel.Engine.State), Is.EqualTo(before));
    }
}
