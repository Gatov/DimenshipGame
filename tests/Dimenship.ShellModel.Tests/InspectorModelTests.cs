using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Inspector;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>What the inspector shows for a selection, on the shipped vessel.</summary>
public class InspectorModelTests
{
    private static InspectorView Show(Vessel vessel, GraphNodeKind kind, string id, bool verbose = false) =>
        new InspectorModel(Vessel.Catalog, Vessel.Scenario, vessel.Engine.PlanOrder)
            .For(vessel.Engine.Snapshot, new GraphSelection(kind, id), verbose);

    private static InspectorView Facility(Vessel vessel, string id, bool verbose = false) =>
        Show(vessel, GraphNodeKind.Executor, id, verbose);

    private static IEnumerable<string> Names(IEnumerable<InspectorRow> rows) => rows.Select(r => r.Name);

    private static InspectorRow Row(InspectorView view, string name) => view.Rows.Concat(view.Tail).First(r => r.Name == name);

    [Test]
    public void NothingSelected_IsTheOrderList()
    {
        var view = new InspectorModel(Vessel.Catalog, Vessel.Scenario, new Vessel().Engine.PlanOrder).For(new Vessel().Engine.Snapshot, null);

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Orders));
        Assert.That(view.Rows, Is.Empty);
    }

    [Test]
    public void TheComputer_ShowsItsReport_AndUnderItWhereTheMicroCoresGo()
    {
        var view = Computer(new Vessel(Vessel.Campaign));

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Computing));
        Assert.That((view.Title, view.Subtitle), Is.EqualTo(("Central Computing", "VESSEL COMPUTER")));
        Assert.That(view.Icon, Is.EqualTo(new StageIcon("facility", "computing")));
        Assert.That(view.Rows, Is.Empty);
        Assert.That(Names(view.Tail), Is.EqualTo(new[] { "FACILITIES", "PROGRAMS", "SIMULATION" }));
        Assert.That(view.Tail.Select(r => r.Value), Is.EqualTo(new[] { view.Computing!.Facilities, view.Computing.Programs, "0.0" }));
        Assert.That(view.Tail.Select(r => r.Icon), Is.All.Not.Null);
        Assert.That(view.Tail[2].Colour, Is.EqualTo(RowColour.Faint), "none is open");
        Assert.That(view.Computing, Is.EqualTo(ComputingReport.For(Vessel.Campaign, new Vessel(Vessel.Campaign).Engine.Snapshot, Vessel.Catalog)));
        Assert.That(view.Computing, Is.Not.Null);
    }

    private static InspectorView Computer(Vessel vessel) => Show(vessel, GraphNodeKind.Computing, ComputingServices.NodeId);

    /// <summary>
    /// The row stands under SIMULATION from when the story opens the scan, and not before: a campaign's panel is the demo's. While the scan works the
    /// four add up to what IN USE says.
    /// </summary>
    [Test]
    public void AScan_HasItsRowOnceItIsOpen_AndTheRowsAddUp()
    {
        var vessel = new Vessel(Vessel.Campaign);
        Assert.That(vessel.Engine.Execute(new RecordStoryFlag("recon")), Is.InstanceOf<CommandAccepted>());
        var before = Computer(vessel);
        Assert.That(Names(before.Tail), Is.EqualTo(new[] { "FACILITIES", "PROGRAMS", "SIMULATION", "RESEARCH" }));
        Assert.That((before.Tail[3].Value, before.Tail[3].Colour, before.Tail[3].Icon),
            Is.EqualTo(("0.0", RowColour.Faint, new StageIcon("control", "search"))));

        var view = new InspectorModel(Vessel.Catalog, Vessel.Scenario, vessel.Engine.PlanOrder).For(
            Computers.With(20_850, open: true, scan: new ScanReading(1, 600, Runs: true)),
            new GraphSelection(GraphNodeKind.Computing, ComputingServices.NodeId));

        Assert.That((view.Tail[3].Value, view.Tail[3].Colour), Is.EqualTo(("6.0", RowColour.Primary)));
        Assert.That(view.Tail.Sum(r => decimal.Parse(r.Value, System.Globalization.CultureInfo.InvariantCulture)), Is.EqualTo(20.8m));
        Assert.That(view.Computing!.InUse, Is.EqualTo("20.8"));
    }

    [Test]
    public void AnOpenSimulation_ShowsWhatItTakes()
    {
        var vessel = new Vessel();
        Assert.That(vessel.Engine.Execute(new OpenSimulation()), Is.InstanceOf<CommandAccepted>());

        var row = Row(Show(vessel, GraphNodeKind.Computing, ComputingServices.NodeId), "SIMULATION");

        Assert.That((row.Value, row.Colour), Is.EqualTo(("8.0", RowColour.Primary)));
    }

    /// <summary>A selection outlives the world it was made in, so one may name a computer this vessel does not have.</summary>
    [Test]
    public void AComputerTheVesselDoesNotHave_IsNoLongerPresent()
    {
        var vessel = new Vessel();
        var view = new InspectorModel(Vessel.Catalog, Vessel.Scenario with { Computing = null }, vessel.Engine.PlanOrder)
            .For(vessel.Engine.Snapshot, new GraphSelection(GraphNodeKind.Computing, ComputingServices.NodeId));

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Readings));
        Assert.That(view.Computing, Is.Null);
        Assert.That(view.Rows.Single().Value, Is.EqualTo("NO LONGER PRESENT"));
    }

    [Test]
    public void AnythingButTheComputer_CarriesNoComputingReport()
    {
        Assert.That(Show(new Vessel(), GraphNodeKind.Power, "power").Computing, Is.Null);
        Assert.That(Facility(new Vessel(), "factory_a").Computing, Is.Null);
    }

    [Test]
    public void ABareSlot_ShowsItsHistoryAndPrice_AndOffersToPrepareIt()
    {
        var view = Facility(new Vessel(), "reactor_b");

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Slot));
        Assert.That(Names(view.Rows), Is.EqualTo(new[] { "STATUS", "PURPOSE", "HISTORY", "PRICE", "IN STORAGE" }));
        Assert.That(Row(view, "STATUS").Value, Is.EqualTo("BARE HULL"));
        Assert.That(Row(view, "HISTORY"), Is.EqualTo(new InspectorRow("HISTORY", "Shielding never installed.", IsProse: true)));
        Assert.That(Row(view, "PRICE").Value, Is.EqualTo("×6 BULKHEADS"));
        Assert.That(Row(view, "IN STORAGE").Colour, Is.EqualTo(RowColour.Faint), "none is there");
        Assert.That(view.Action, Is.EqualTo(new SlotAction(
            "PREPARE SPACE · ×6 BULKHEADS", "CONFIRM PREPARE", true, Prepare: new PrepareSpace(new ExecutorId("reactor_b")))));
        Assert.That(view.Order, Is.Null);
    }

    [Test]
    public void ASpaceBeingPrepared_OffersWhatItStillOwes_ThenShowsThatOrder()
    {
        var vessel = new Vessel();
        Assert.That(vessel.Engine.Execute(new PrepareSpace(new ExecutorId("reactor_b"))), Is.InstanceOf<CommandAccepted>());

        var owed = Facility(vessel, "reactor_b");
        Assert.That(Row(owed, "FITTED"), Has.Property("Value").EqualTo("0 / 6").And.Property("Fill").EqualTo(0f));
        Assert.That(owed.Action, Has.Property("Text").EqualTo("ORDER BULKHEADS").And.Property("Confirm").Null);

        var placed = vessel.Engine.Execute(new PlaceOrder(vessel.Engine.PlanOrder(owed.Action!.Request!)));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);

        var ordered = Facility(vessel, "reactor_b");
        Assert.That(ordered.Action, Is.Null);
        Assert.That(ordered.Order, Is.EqualTo(vessel.Engine.Snapshot.Orders.Single().Id));
    }

    [Test]
    public void AnUnbuiltSlot_QuotesItsBuild_UntilItIsOrdered()
    {
        var vessel = new Vessel();

        var quoted = Facility(vessel, "dock_a");
        Assert.That(Names(quoted.Rows).Take(5), Is.EqualTo(new[] { "STATUS", "PURPOSE", "REQUIRES", "MADE AT", "COST" }));
        Assert.That(Names(quoted.Rows).Last(), Is.EqualTo("EST"));
        Assert.That(Row(quoted, "STATUS"), Has.Property("Value").EqualTo("UNBUILT").And.Property("Colour").EqualTo(RowColour.Dim));
        Assert.That(quoted.Action, Has.Property("Text").EqualTo("BUILD").And.Property("Enabled").True);

        var placed = vessel.Engine.Execute(new PlaceOrder(vessel.Engine.PlanOrder(quoted.Action!.Request!)));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);

        var ordered = Facility(vessel, "dock_a");
        Assert.That(Names(ordered.Rows), Is.EqualTo(new[] { "STATUS", "PURPOSE", "REQUIRES" }));
        Assert.That(ordered.Action, Is.Null);
        Assert.That(ordered.Order, Is.EqualTo(vessel.Engine.Snapshot.Orders.Single().Id));
    }

    [Test]
    public void ASchematicsId_IsShownOnlyAtTheVerboseLevel()
    {
        var vessel = new Vessel();

        Assert.That(Row(Facility(vessel, "dock_a"), "REQUIRES").Value, Does.Not.Contain("_"));
        Assert.That(Row(Facility(vessel, "dock_a", verbose: true), "REQUIRES").Value, Does.Contain("ASSEMBLE_DOCK_UNIT"));
    }

    [Test]
    public void ARoomWaitingOnMaterial_SaysWhatItWaitsFor_AsItsWaitLineDoes()
    {
        var vessel = new Vessel();
        var room = new ExecutorId("factory_a");
        // More than the hold's metals and rock can make, so the factory runs out with the order still open.
        var plan = vessel.Engine.PlanOrder(new OrderRequest(new ItemAmount(new ItemId("bulkhead"), 40_000)));
        Assert.That(vessel.Engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());
        for (var i = 0; i < 20_000 && ExecutorCondition.For(vessel.Engine.Snapshot, Vessel.Catalog, room) is not { Standing: ExecutorStanding.Waiting, Tone: Tone.Attention }; i++)
            vessel.Tick();

        var view = Facility(vessel, "factory_a");

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Room));
        Assert.That(Names(view.Rows).Take(5), Is.EqualTo(new[] { "STATUS", "SETUP", "POWER", "MICRO-CORES", "RUN" }));
        Assert.That(Row(view, "STATUS"), Has.Property("Colour").EqualTo(RowColour.Warn)
            .And.Property("Value").EqualTo(RoomReport.For(vessel.Engine.Snapshot, Vessel.Catalog, room)!.Wait));
        Assert.That(view.Tail[0], Has.Property("Name").EqualTo("LOCAL STORAGE").And.Property("IsHeading").True, "its storage is under its controls");
    }

    /// <summary>
    /// With two decimals, and the program's share beside it, so that a player who takes one step out of a program sees what it saved
    /// (micro-cores spec, Decision 9).
    /// </summary>
    [Test]
    public void AFacility_SaysWhatItUsesOfTheComputer_AndWhatItsProgramDoes()
    {
        var vessel = new Vessel();
        var plan = vessel.Engine.PlanOrder(new OrderRequest(new ItemAmount(new ItemId("component"), 1_000)));
        Assert.That(vessel.Engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());
        Assert.That(Row(Facility(vessel, "factory_a"), "MICRO-CORES").Value, Is.EqualTo("1.25 · PROGRAM 0.25"));

        for (var i = 0; i < 2_000 && vessel.Engine.Snapshot.Executor(FactoryA)!.RunTicksTotal == 0; i++)
            vessel.Tick();
        Assert.That(vessel.Engine.Snapshot.Executor(FactoryA)!.RunTicksTotal, Is.Positive, "fixture: its run has begun");

        var row = Row(Facility(vessel, "factory_a"), "MICRO-CORES");
        Assert.That((row.Value, row.Icon), Is.EqualTo(("5.25 · PROGRAM 0.25", (StageIcon?)new StageIcon("facility", "computing"))));
    }

    /// <summary>The extractor runs no program, and a share of one would send the player looking for it.</summary>
    [Test]
    public void AFacilityNoProgramRuns_SaysOnlyItsOwnShare()
    {
        var vessel = new Vessel();
        var source = vessel.Engine.Snapshot.Executors.Single(e => e.Built && e.Program is null);

        Assert.That(Row(Facility(vessel, source.Id.Value), "MICRO-CORES").Value, Is.EqualTo("1.00"));
    }

    [Test]
    public void NothingElse_SpeaksOfMicroCores()
    {
        var vessel = new Vessel();
        Assert.That(Names(Show(vessel, GraphNodeKind.Transport, vessel.Engine.Snapshot.Transports[0].Id.Value).Rows), Has.None.EqualTo("MICRO-CORES"));
        Assert.That(Names(Facility(vessel, "dock_b").Rows), Has.None.EqualTo("MICRO-CORES"), "an unbuilt slot uses none");

        var snapshot = vessel.Engine.Snapshot;
        var bare = snapshot with { Computer = null, Executors = snapshot.Executors.Select(e => e with { Cores = null }).ToList() };
        var view = new InspectorModel(Vessel.Catalog, Vessel.Scenario, vessel.Engine.PlanOrder)
            .For(bare, new GraphSelection(GraphNodeKind.Executor, FactoryA.Value));
        Assert.That(Names(view.Rows.Concat(view.Tail)), Has.None.EqualTo("MICRO-CORES"), "a vessel with no computer");
    }

    private static readonly ExecutorId FactoryA = new("factory_a");

    /// <summary>One Robot Frame asked of Factory Alpha, whose Modules and Components nobody has made.</summary>
    private static OrderId OrderAFrame(Vessel vessel)
    {
        var frames = new SchematicId("assemble_frames");
        var placed = vessel.Engine.Execute(new PlaceOrder(vessel.Engine.PlanOrder(new OrderRequest(
            new ItemAmount(new ItemId("robot_frame"), 1_000), Recipe: frames, Rooms: new Dictionary<SchematicId, ExecutorId> { [frames] = FactoryA }))));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
        return ((CommandAccepted)placed).Order!.Value;
    }

    /// <summary>
    /// A factory set up for a frame is set up for no recipe, and shows the frame's name and icon; its queue shows what the job
    /// makes. No order places such a job yet, so the snapshot is written as one would leave it.
    /// </summary>
    [Test]
    public void AFactorySetUpForAFrame_ShowsTheFrame_AndItsQueueWhatTheJobMakes()
    {
        var vessel = new Vessel();
        OrderAFrame(vessel);
        var hauler = new ItemId("hauler");
        var setup = JobRecipe.SetupOf(hauler);
        var design = new Assemble(new BotDesign(BotBuilds.Empty(Vessel.Catalog, hauler), null));
        var snapshot = vessel.Engine.Snapshot;
        var order = snapshot.Orders.Single();
        snapshot = snapshot with
        {
            Executors = snapshot.Executors.Select(e => e.Id == FactoryA
                ? e with { Configured = setup, SwitchingTo = JobRecipe.SetupOf(new ItemId("surveyor")), SwitchOverTicksRemaining = 5 } : e).ToList(),
            Orders = new[] { order with { Jobs = new[] { order.Jobs.Single() with { Schematic = setup, Work = design } } } },
        };

        var view = new InspectorModel(Vessel.Catalog, Vessel.Scenario, vessel.Engine.PlanOrder)
            .For(snapshot, new GraphSelection(GraphNodeKind.Executor, FactoryA.Value));

        Assert.That((Row(view, "SETUP").Value, Row(view, "SETUP").Icon), Is.EqualTo(("HAULER → SURVEYOR", (StageIcon?)new StageIcon("item", "hauler"))));
        Assert.That(view.Queue.Single().What, Is.EqualTo("HAULER ×1"));
        Assert.That(new CatalogWords(Vessel.Catalog).Recipe(new SchematicId("separate_basic")), Is.EqualTo("BASIC METALS from MATTER MIX"), "a recipe reads as it did");
    }

    /// <summary>
    /// A starting program stops at a part nobody makes, and the wait alone does not say that both ways out are the
    /// player's (tasks book their material spec, Decision 4).
    /// </summary>
    [Test]
    public void AFactoryStoppedOnAPartNobodyMakes_SaysHowToGetItGoing()
    {
        var vessel = new Vessel();
        Assert.That(Facility(vessel, "factory_a").WayOut, Is.Null, "nothing is asked of it yet");
        OrderAFrame(vessel);
        vessel.Tick();

        var view = Facility(vessel, "factory_a");

        Assert.That(Row(view, "STATUS").Value, Is.EqualTo("NEEDS 4 ROBOT MODULES · NOBODY IS MAKING THEM"));
        Assert.That(view.WayOut, Is.EqualTo("QUEUE ROBOT MODULES ABOVE THIS, OR RUN A PROGRAM THAT MAKES IT"));
        Assert.That(StandingWords.Explain(ExecutorCondition.For(vessel.Engine.Snapshot, Vessel.Catalog, FactoryA), view.WayOut),
            Is.EqualTo("Waiting: needs 4 robot modules · nobody is making them. "
                + "Queue robot modules above this, or run a program that makes it."), "the card's tooltip says no more that it carries on by itself");
    }

    /// <summary>
    /// The tasks a program made stand in the queue above what they are for, with what each still lacks
    /// (tasks book their material spec, Decision 7).
    /// </summary>
    [Test]
    public void AFactoryMakingItsParts_ListsThemInItsQueue_AboveTheOrder()
    {
        var vessel = new Vessel();
        RuleStep IfLacking(ItemId part) => new Branch(new FactHolds(Fact.JobLacksMaterial), new RuleStep[]
        {
            new Branch(new NeedIs(part, Comparison.GreaterThan, 0), new RuleStep[] { new SetJob(part, new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 5)) }, null),
        }, null);
        var added = vessel.Engine.Execute(new AddProgram(ProgramFor.Of(FacilityType.Factory), "Parts", new ProgramRule[]
        {
            new("Queued", new RuleStep[] { new Branch(new FactHolds(Fact.HasNoJob), new RuleStep[] { new TakeOrderedWork(JobSize.FullRuns(1)) }, null) }),
            new("Modules", new[] { IfLacking(new ItemId("module")) }),
            new("Components", new[] { IfLacking(new ItemId("component")) }),
            new("Load", new RuleStep[] { new Branch(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[] { new LoadJob(null) }, null) }),
        }));
        Assert.That(added, Is.InstanceOf<CommandAccepted>(), (added as CommandRefused)?.Reason);
        Assert.That(vessel.Engine.Execute(new SetRoomProgram(FactoryA, ((CommandAccepted)added).Program!.Value)), Is.InstanceOf<CommandAccepted>());
        vessel.Put(vessel.Engine.Snapshot.Hold!.Value, new ItemId("technical_materials"), 1_000);
        var frame = OrderAFrame(vessel);
        vessel.Tick();

        var view = Facility(vessel, "factory_a");

        Assert.That(view.Queue, Is.EqualTo(new[]
        {
            new QueueLine(null, "COMPONENT ×16", "BY PROGRAM · NOW"),
            new QueueLine(null, "ROBOT MODULE ×4", "BY PROGRAM · NEEDS 16 COMPONENTS"),
            new QueueLine(frame, "ROBOT FRAME ×1", "NEEDS 4 ROBOT MODULES"),
        }));
        Assert.That(view.WayOut, Is.Null, "its program is making them");
    }

    [Test]
    public void APadWithItsCraftAway_SaysSo_AndListsOnlyWhatItsHoldHas()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        while (PadMissions.For(vessel.Engine.Snapshot, new ExecutorId("dock_a")).UnderWay is { Phase: MissionPhase.Preparing })
            vessel.Tick();

        var view = Facility(vessel, "dock_a");

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Pad));
        Assert.That(view.Rows.Select(r => (r.Name, r.Value)).Where(r => r.Name is not ("POWER" or "MICRO-CORES")), Is.EqualTo(new[]
        {
            ("STATUS", "Craft away"), ("PAD HOLD", string.Empty), ("—", "EMPTY"),
        }));
        Assert.That(Row(view, "STATUS").Colour, Is.EqualTo(RowColour.Good));
    }

    [Test]
    public void TheMainHold_ListsItsContents_AndUnderEjectWhatIsElsewhereAboard()
    {
        var vessel = new Vessel();
        vessel.Tick();

        var view = Show(vessel, GraphNodeKind.Storage, "resource_storage");

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.MainHold));
        Assert.That(Names(view.Rows).Take(2), Is.EqualTo(new[] { "FILL", "CONTENTS" }));
        Assert.That(Row(view, "BASIC METALS").Value, Does.StartWith("6,200 kg / "));
        Assert.That(view.Tail[0].Name, Is.EqualTo("ELSEWHERE ABOARD"));
        Assert.That(view.Tail.Single(r => r.Name == "VOID DUST").Value, Is.EqualTo("IN RUNS 20 kg"), "the extractor's first run");
        Assert.That(Show(vessel, GraphNodeKind.Storage, "extractor_buffer").Subject, Is.EqualTo(InspectorSubject.Readings), "only the main hold ejects");
    }

    /// <summary>A hangar takes nothing but bots, so its contents are who is in it and not every item at nothing.</summary>
    [Test]
    public void TheHangar_ListsItsBotsByName_InRosterOrder()
    {
        var vessel = new Vessel();
        Assert.That(Bots(), Is.EqualTo(new[] { ("BOTS", string.Empty), ("—", "EMPTY") }));

        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(new ItemId("hauler"));
        vessel.PutInHangar(new ItemId("surveyor"));
        vessel.PutInHangar(new ItemId("hauler"));
        vessel.Engine.Advance(1);
        Assert.That(Bots(), Is.EqualTo(new[]
        {
            ("BOTS", string.Empty), ("HM-K8", "HAULER"), ("SE-K8", "SURVEYOR"), ("HM-B3", "HAULER"),
        }));

        Launches.Send(vessel.Engine, new ExecutorId("dock_a"), new StratumId("shallow_rift"));
        Assert.That(Bots(), Is.EqualTo(new[]
        {
            ("BOTS", string.Empty), ("SE-K8", "SURVEYOR"), ("HM-B3", "HAULER"),
        }), "a bot that is away is not in it");

        IEnumerable<(string, string)> Bots() => Show(vessel, GraphNodeKind.Storage, "hangar").Rows
            .SkipWhile(r => r.Name != "BOTS").TakeWhile(r => !r.IsHeading || r.Name == "BOTS").Select(r => (r.Name, r.Value));
    }

    [Test]
    public void ALine_ShowsItsBeltAndItsQueue_AndAnEmptyBeltNamesNoCargo()
    {
        var vessel = new Vessel();
        var idle = vessel.Engine.Snapshot.Transports.First(t => t.Cargo.Count == 0);

        var view = Show(vessel, GraphNodeKind.Transport, idle.Id.Value);

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Readings));
        Assert.That(Names(view.Rows).Take(8), Is.EqualTo(new[]
        {
            "STATUS", "ROUTE", "CARRYING", "IN FLIGHT", "POWER", "LOADED", "DELIVERED", "QUEUE",
        }));
        Assert.That(Row(view, "CARRYING"), Has.Property("Value").EqualTo("NOTHING").And.Property("Icon").Null);

        while (vessel.Engine.Snapshot.Transports.All(t => t.Cargo.Count == 0))
            vessel.Tick();
        var busy = vessel.Engine.Snapshot.Transports.First(t => t.Cargo.Count == 1);
        var cargo = busy.Cargo[0];
        Assert.That(Row(Show(vessel, GraphNodeKind.Transport, busy.Id.Value), "CARRYING").Icon, Is.EqualTo(new StageIcon("item", cargo.Id.Value)));
    }

    [Test]
    public void APassiveSource_IsReadingsAlone()
    {
        var view = Facility(new Vessel(), "extractor_01");

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Readings));
        Assert.That(Names(view.Rows), Does.Contain("LOCAL STORAGE"));
        Assert.That(view.Tail, Is.Empty);
    }

    [Test]
    public void SomethingNoLongerThere_IsNotMistakenForNothingSelected()
    {
        var view = Facility(new Vessel(), "no_such_room");

        Assert.That(view.Subject, Is.EqualTo(InspectorSubject.Readings));
        Assert.That(Row(view, "STATUS").Value, Is.EqualTo("NO LONGER PRESENT"));
    }
}
