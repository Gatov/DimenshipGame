using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the Robotics screen shows and does with each press (bot equipment spec, Decision 10), over a running engine on the
/// shipped vessel, one press and then one snapshot as the view does it.
/// </summary>
public class RoboticsScreenTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly ItemId Hauler = new("hauler");
    private static readonly ItemId Surveyor = new("surveyor");
    private static readonly ItemId Metal = new("basic_metals");
    private static readonly FittingId Laser = new("mining_laser_mk1");
    private static readonly FittingId Camera = new("high_res_evidence_camera");
    private static readonly FittingId Compact = new("compact_thruster");
    private static readonly FittingId Standard = new("standard_thruster");
    private static readonly FittingId Heavy = new("heavy_thruster");
    private static readonly FittingId Hover = new("hover_engine");
    private static readonly FittingId CoreMk1 = new("power_core_mk1");
    private static readonly FittingId CoreMk2 = new("power_core_mk2");
    private static readonly BotId First = new(1);
    private static readonly BotId Second = new(2);
    private static readonly BotId Third = new(3);

    private Vessel _vessel = null!;
    private RoboticsScreen _screen = null!;

    private SimulationEngine Engine => _vessel.Engine;

    private BotCard Card => _screen.Card!;

    /// <summary>The screen over a vessel with metal to spare, Launch Pad 1 built and these bots at home.</summary>
    private void Open(params BotBuild[] bots)
    {
        _vessel = new Vessel();
        _vessel.Commission(DockA);
        _vessel.Put(Engine.State.Vessel.Hold, Metal, 5_000_000);
        foreach (var bot in bots)
        {
            _vessel.PutInHangar(bot);
        }

        Engine.Advance(1);
        _screen = new RoboticsScreen(Vessel.Catalog, Engine.Execute, Engine.PlanOrder);
        See();
    }

    private void See() => _screen.See(Engine.Snapshot);

    private void Until(Func<bool> reached)
    {
        for (var tick = 0; !reached(); tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: never reached");
            Engine.Advance(1);
            See();
        }
    }

    private BotState Bot(BotId id) => Engine.Snapshot.Bots.Single(b => b.Id == id);

    /// <summary>The campaign's fighter is aboard before the story reaches fights: it is seen, and nothing on its card offers a part of one or sends it away.</summary>
    [Test]
    public void AFighterTheStoryKeepsBack_IsOnTheRoster_AndItsCardOffersNothingOfAFight()
    {
        _vessel = new Vessel(Vessel.Scenario with { StoryLocks = true });
        _vessel.Commission(DockA);
        _vessel.Put(Engine.State.Vessel.Hold, Metal, 5_000_000);
        _vessel.PutInHangar(Runs.MinerBuild);
        _vessel.PutInHangar(Runs.Set(new PurposeId("combat"), Hauler));
        Engine.Advance(1);
        _screen = new RoboticsScreen(Vessel.Catalog, Engine.Execute, Engine.PlanOrder);
        See();

        _screen.Pick(Second);

        Assert.That(_screen.Roster, Has.Count.EqualTo(2));
        Assert.That(Card, Is.Not.Null);
        Assert.That(_screen.AutoFits.Select(p => p.Id.Value), Does.Not.Contain("combat"));
        _screen.Pick(First);
        Assert.That(Card.Copies, Is.Empty, "the miner cannot be made a fighter yet, and is not told of it");
        _screen.Pick(Second);
        foreach (var socket in Bot(Second).Build.Sockets)
        {
            _screen.PickSocket(socket.Socket);
            var offered = _screen.Choices.Select(c => c.Fitting).OfType<FittingId>().Where(f => f != socket.Fitting).Select(f => Vessel.Catalog.Fitting(f)!);
            Assert.That(offered.Where(f => StoryLock.ClosedBy(f, Vessel.Catalog, true, Array.Empty<string>()) is not null), Is.Empty, socket.Socket);
        }

        _screen.AutoFit(Runs.Mining);
        Assert.That(_screen.Press(), Is.False);
        Assert.That(_screen.Press(), Is.False);
        Assert.That(Engine.Snapshot.Orders, Is.Empty);
        Assert.That(Card.Strip.Refusal, Is.EqualTo("Pulse Gun Mk1 is closed until the story reaches it."), "and it says why");
    }

    /// <summary>NEW BOT has the middle of the screen only while there is no bot, no order for one and no design.</summary>
    [Test]
    public void NothingYet_IsNoBot_NoOrder_AndNoDraft()
    {
        Open();
        Assert.That(_screen.NothingYet, Is.True);

        _screen.NewBot();
        Assert.That(_screen.NothingYet, Is.False, "one is being designed");
        _screen.Discard();
        Assert.That(_screen.NothingYet, Is.True);

        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        _screen.Press();
        Assert.That(_screen.Press(), Is.True, "fixture: the order is placed");
        See();
        Assert.That((_screen.Card, _screen.NothingYet), Is.EqualTo(((BotCard?)null, false)), "one is on order");

        Open(Runs.MinerBuild);
        Assert.That(_screen.NothingYet, Is.False);
    }

    private void Fit(string socket, FittingId? fitting)
    {
        _screen.PickSocket(socket);
        Assert.That(_screen.Take(fitting), Is.True, $"{fitting} in {socket}");
    }

    /// <summary>Both presses, with a snapshot after each.</summary>
    private void Order()
    {
        Assert.That(_screen.Press(), Is.False, "the first press arms");
        See();
        Assert.That(_screen.Press(), Is.True, _screen.Card?.Strip.Refusal);
        See();
    }

    private SocketBox Box(string socket) => Card.Boxes.Single(b => b.Socket == socket);

    private string Figure(string label) => Card.Figures.Single(f => f.Label == label).Value;

    private void Accept(Command command)
    {
        var result = Engine.Execute(command);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        See();
    }

    private void NoMetal() =>
        Engine.State.Vessel.Storages.Single(s => s.Id == Engine.State.Vessel.Hold).Stock.RemoveAll(s => s.Item == Metal);

    [Test]
    public void TheRoster_ListsBotsThenThoseOnOrderThenTheDraft_AndSaysWhereEachIs()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild, Runs.MinerBuild);
        Accept(Launches.Of(Engine, DockA, Runs.RiftId));
        NoMetal();
        _screen.Pick(Second);
        Fit("thruster", Compact);
        Order();
        _screen.Advance(QueuingHold.HoldMs);
        _screen.NewBot();
        _screen.UseFrame(Surveyor);
        Order();
        _screen.NewBot();

        Assert.That(_screen.Roster.Select(r => (r.Name, r.Where)), Is.EqualTo(new[]
        {
            (Bot(First).Name, "AWAY · PAD 1"), (Bot(Second).Name, "WAITING FOR REFIT"), (Bot(new BotId(3)).Name, "IN HANGAR"),
            ("NEW", "BEING BUILT"), ("NEW", "DRAFT"),
        }));
        Assert.That(_screen.Roster.Select(r => r.Frame), Is.EqualTo(new[] { Hauler, Hauler, Hauler, Surveyor, Hauler }));
        Assert.That(_screen.Roster.Select(r => r.Progress), Is.EqualTo(new[] { null, null, null, "ORDERED · WAITING", null }));
        Assert.That(_screen.Roster.Select(r => r.Picked), Is.EqualTo(new[] { false, false, false, false, true }));
        Assert.That(_screen.HangarCount, Is.EqualTo("3 OF 6"), "one away keeps its place, and one on order is nobody yet");
    }

    /// <summary>
    /// Read off its factory, the whole way there and back: the order can finish a few ticks before the bot lands.
    /// </summary>
    [Test]
    public void ABotAtTheFactory_ReadsSo_UntilItIsHome()
    {
        Open(Runs.MinerBuild);
        Fit("thruster", Compact);
        Order();
        Until(() => Bot(First).Factory is not null);

        Until(() =>
        {
            var home = Bot(First).Factory is null;
            Assert.That(_screen.Roster[0].Where, Is.EqualTo(home ? "IN HANGAR" : "AT FACTORY"));
            Assert.That(Card.Where, Is.EqualTo(_screen.Roster[0].Where));
            return home;
        });
        Assert.That(Box("thruster"), Is.EqualTo(new SocketBox("thruster", "THRUSTER", Compact, "Compact Thruster", null, true, false)));
    }

    /// <summary>The snapshot of the few ticks in which another unit has ended this bot's order and it is not home.</summary>
    [Test]
    public void ABotAtTheFactoryWithNoOrderLeft_IsStillAtTheFactory_AndCannotBePlannedFor()
    {
        Open(Runs.MinerBuild);
        var snapshot = Engine.Snapshot;
        _screen.See(snapshot with
        {
            Bots = new[] { snapshot.Bots[0] with { Hangar = null, Factory = new ExecutorId("factory_a"), RefitOrder = null } },
        });
        _screen.PickSocket("thruster");

        Assert.That(_screen.Roster[0].Where, Is.EqualTo("AT FACTORY"));
        Assert.That(_screen.Take(Compact), Is.False);
        Assert.That((Card.Strip.Headline, Card.Strip.Order), Is.EqualTo(($"{Bot(First).Name} IS AT FACTORY", (OrderRow?)null)));
    }

    [Test]
    public void ABox_ReadsItsFitting_EMPTY_OrNOTHING_TO_FIT_YET_AndIsMarkedWhenItDiffers()
    {
        Open(Runs.MinerBuild.With("power", null));

        Assert.That(Card.Boxes.Select(b => (b.Kind, b.Content, b.Mark)), Is.EqualTo(new[]
        {
            ("TOOL", "Mining Laser Mk1", (string?)null), ("THRUSTER", "Standard Thruster", null), ("POWER", "EMPTY", null),
            ("SENSOR", "NOTHING TO FIT YET", null), ("DEFENSE", "EMPTY", null),
        }));

        Fit("power", CoreMk1);
        Assert.That((Box("power").Content, Box("power").Mark, Box("power").Picked), Is.EqualTo(("Power Core Mk1", "PLANNED", true)));
        Assert.That(Card.Boxes.Count(b => b.Mark is not null), Is.EqualTo(1));

        _screen.NewBot();
        _screen.CopyOf(First);
        Assert.That(Card.Boxes.Select(b => b.Mark), Is.All.Null, "a copy starts as the bot is, and not as it is planned");
        Assert.That(Box("power").Content, Is.EqualTo("EMPTY"));
        Fit("thruster", null);
        Assert.That((Box("thruster").Content, Box("thruster").Mark), Is.EqualTo(("EMPTY", "CHANGED")));
    }

    [Test]
    public void TheChoices_ShowTheReadingsNowAndWith_AndHighlightingChangesNothing()
    {
        Open(Runs.MinerBuild);
        var before = Engine.Snapshot;
        _screen.PickSocket("thruster");

        Assert.That(_screen.Choices.Select(c => (c.Fitting, c.Label, c.InBox)), Is.EqualTo(new[]
        {
            ((FittingId?)null, "EMPTY", false), (Compact, "Compact Thruster", false), (Standard, "Standard Thruster", true), (Heavy, "Heavy Thruster", false),
            (Hover, "Hover Engine", false),
        }));
        var compact = _screen.Choices[1];
        Assert.That(compact.Figures, Is.EqualTo(new FigureChange[]
        {
            new("SPACE", "800 / 2,400", "600 / 2,400"), new("HOLD", "1,600 kg", "1,800 kg"), new("POWER", "+170", "+260"),
            new("MASS", "2,000 kg", "1,870 kg"), new("CUTS", "200 kg/s", "200 kg/s"), new("ACCELERATION", "10 m/s²", "5.3 m/s²"),
        }));
        Assert.That(compact.Figures.Where(f => f.Changes).Select(f => f.Label), Is.EqualTo(new[] { "SPACE", "HOLD", "POWER", "MASS", "ACCELERATION" }));
        Assert.That(_screen.Choices.Select(c => c.LackWith), Is.EqualTo(new[] { "NO THRUSTER", null, null, null, null }));

        Assert.That(Engine.Snapshot, Is.SameAs(before));
        Assert.That((Card.Boxes.Any(b => b.Mark is not null), Card.Strip.CanClear), Is.EqualTo((false, false)));

        _screen.PickSocket("sensor");
        Assert.That(_screen.Choices, Is.Empty, "nothing is made for it");
        _screen.PickSocket(null);
        Assert.That(_screen.Choices, Is.Empty);
    }

    [Test]
    public void AFittingThatWouldNotFit_IsListedWithItsRefusal_AndCannotBeTaken()
    {
        Open();
        _screen.NewBot();
        _screen.UseFrame(Surveyor);
        Fit("tool", Camera);
        _screen.PickSocket("thruster");
        var draft = _screen.Draft;

        Assert.That(_screen.Choices.Select(c => (c.Fitting, c.Refusal)), Is.EqualTo(new[]
        {
            ((FittingId?)null, (string?)null), (Compact, "Compact Thruster goes only on a large frame."),
            (Standard, "Standard Thruster goes only on a large frame."), (Heavy, "Heavy Thruster goes only on a large frame."), (Hover, null),
        }));
        Assert.That(_screen.Take(Heavy), Is.False);
        Assert.That(_screen.Take(Camera), Is.False, "it goes in another kind of socket");
        Assert.That(_screen.Draft, Is.EqualTo(draft));
    }

    /// <summary>The words beside a choice offer a command for each that can be taken and for no other.</summary>
    [Test]
    public void AChoice_IsOfferedACommand_ExactlyWhenItCanBeTaken()
    {
        foreach (var fitted in new FittingId?[] { null, Hover })
        {
            foreach (var wanted in new FittingId?[] { null, Hover, Compact, Heavy })
            {
                Open();
                _screen.NewBot();
                _screen.UseFrame(Surveyor);
                Fit("tool", Camera);
                if (fitted is not null)
                {
                    Fit("thruster", fitted);
                }

                _screen.PickSocket("thruster");
                var choice = _screen.Choices.Single(c => c.Fitting == wanted);
                Assert.That(_screen.Take(wanted), Is.EqualTo(FittingWords.Standing(choice) is null), $"{wanted} where there is {fitted}");
            }
        }
    }

    [Test]
    public void AChoicesWords_SayWhatItDoes_AndWhatItReads()
    {
        Open(Runs.MinerBuild);
        _screen.PickSocket("thruster");
        var (empty, compact, standard) = (_screen.Choices[0], _screen.Choices[1], _screen.Choices[2]);

        Assert.That((FittingWords.Command(empty), FittingWords.Command(compact)), Is.EqualTo(("EMPTY THE SOCKET", "FIT COMPACT THRUSTER")));
        Assert.That(FittingWords.Standing(standard), Is.EqualTo("FITTED NOW"));
        Assert.That(compact.Figures.Select(FittingWords.Reading), Is.EqualTo(new[]
        {
            "800 / 2,400 → 600 / 2,400", "1,600 kg → 1,800 kg", "+170 → +260", "2,000 kg → 1,870 kg", "200 kg/s", "10 m/s² → 5.3 m/s²",
        }));
    }

    /// <summary>A planned part called FITTED said the bot already had what its refit is still to bring.</summary>
    [Test]
    public void OnABot_ThePartItCarriesIsFitted_AndTheOnePlannedIsPlanned()
    {
        Open(Runs.MinerBuild);
        _screen.PickSocket("thruster");
        Assert.That(Marks(), Is.EqualTo(new[] { null, null, "FITTED", null, null }));

        Fit("thruster", Heavy);
        Assert.That(Marks(), Is.EqualTo(new[] { null, null, "FITTED", "PLANNED", null }));
        Assert.That((FittingWords.Command(_screen.Choices[2]), FittingWords.Standing(_screen.Choices[3])), Is.EqualTo(("KEEP STANDARD THRUSTER", "PLANNED")));

        Fit("thruster", null);
        Assert.That(Marks(), Is.EqualTo(new[] { "PLANNED", null, "FITTED", null, null }));
        Assert.That(FittingWords.Standing(_screen.Choices[0]), Is.EqualTo("PLANNED EMPTY"));

        Fit("thruster", Standard);
        Assert.That((Marks()[2], Card.Strip.CanClear), Is.EqualTo(("FITTED", false)), "kept, so nothing is planned");

        _screen.NewBot();
        _screen.CopyOf(First);
        Fit("thruster", Heavy);
        Assert.That(Marks(), Is.EqualTo(new[] { null, null, null, "FITTED", null }), "a draft carries nothing but what is in its boxes");

        string?[] Marks() => _screen.Choices.Select(c => c.Mark).ToArray();
    }

    /// <summary>A box to press is offered only where pressing one leads to a choice, and a bot being built is not no bot.</summary>
    [Test]
    public void TheSidePanelsHint_AndTheEmptyCard_SayOnlyWhatIsTrue()
    {
        Open();
        Assert.That((_screen.Card, Hint(), FittingWords.NoCard(_screen.Roster)), Is.EqualTo(((BotCard?)null, "NO BOT TO FIT", "NO BOTS YET")));

        _screen.NewBot();
        Assert.That(Hint(), Is.EqualTo(FittingWords.PickABox));
        _screen.PickSocket("thruster");
        Assert.That(Hint(), Is.Null);
        Order();
        Assert.That((_screen.Card, Hint(), FittingWords.NoCard(_screen.Roster)), Is.EqualTo(((BotCard?)null, "NO BOT TO FIT", "1 BOT IS BEING BUILT")));
        _screen.Advance(QueuingHold.HoldMs);
        _screen.NewBot();
        Order();
        Assert.That(FittingWords.NoCard(_screen.Roster), Is.EqualTo("2 BOTS ARE BEING BUILT"));

        Open(Runs.MinerBuild);
        Assert.That(Hint(), Is.EqualTo(FittingWords.PickABox));
        Fit("thruster", Compact);
        Order();
        var where = $"{Card.Name} IS {Card.Where}";
        Assert.That(Hint(), Is.EqualTo(where), "its refit is ordered");
        _screen.PickSocket("thruster");
        Assert.That(Hint(), Is.EqualTo(where), "a box is picked, and still nothing can be planned");

        Open(Runs.MinerBuild);
        Accept(Launches.Of(Engine, DockA, Runs.RiftId));
        Assert.That(Hint(), Is.EqualTo($"{Card.Name} IS {Card.Where}").And.Contains("AWAY"));

        string? Hint() => FittingWords.Hint(_screen.Card, _screen.Choices);
    }

    /// <summary>To one decimal and to the nearest, and a whole number has none.</summary>
    [TestCase(0, "0 m/s²")]
    [TestCase(10_000, "10 m/s²")]
    [TestCase(10_526, "10.5 m/s²")]
    [TestCase(5_350, "5.4 m/s²")]
    [TestCase(26_993, "27 m/s²")]
    public void AnAcceleration_ReadsToOneDecimal(long acceleration, string words)
    {
        var reading = BotReading.Of(Vessel.Catalog, Runs.MinerBuild) with { Acceleration = acceleration };

        Assert.That(BotFigures.Of(reading).Single(f => f.Label == "ACCELERATION").Value, Is.EqualTo(words));
    }

    /// <summary>
    /// A draft moved to a smaller frame can be over its space, and taking a part out is the way back whatever is left. Nothing shipped is
    /// that large beside what its frame takes, so the Surveyor here is the test's own.
    /// </summary>
    [Test]
    public void ADraftOverItsSpace_IsRefusedInWords_AndAPartCanStillBeTakenOut()
    {
        Open(Runs.MinerBuild.With("defense", Plate));
        var cramped = Vessel.Catalog with
        {
            Items = Vessel.Catalog.Items.Select(i => i.Id == Surveyor ? i with { Frame = i.Frame! with { Volume = 300_000 } } : i).ToList(),
        };
        _screen = new RoboticsScreen(cramped, Engine.Execute, new SimulationEngine(cramped, Engine.State).PlanOrder);
        See();
        _screen.NewBot();
        _screen.CopyOf(First);
        _screen.UseFrame(Surveyor);

        Assert.That(Card.Strip.Refusal, Is.EqualTo("A Surveyor has 300 kg of space, and these fittings take 350 kg."));
        Assert.That(Card.Strip.Button!.Enabled, Is.False);
        Assert.That(_screen.Press(), Is.False);
        Assert.That(Figure("HOLD"), Is.EqualTo("-50 kg"));

        Fit("defense", null);
        Assert.That((Card.Strip.Refusal, Card.Strip.Button!.Enabled), Is.EqualTo(((string?)null, true)));
    }

    [Test]
    public void AutoFit_OnAnEmptyHauler_GivesTheMiningSet_AndOffersOnlyPurposesWithASetForTheFrame()
    {
        Open();
        _screen.NewBot();
        Assert.That(_screen.Draft, Is.EqualTo(new BotDesign(Vessel.Bare(Hauler), null)));
        Assert.That(_screen.AutoFits.Select(p => p.Label), Is.EqualTo(new[] { "Mining rocks", "Fighting drones" }));

        Assert.That(_screen.AutoFit(Runs.Mining), Is.True);
        Assert.That(_screen.Draft!.Build, Is.EqualTo(Runs.MinerBuild));
        Assert.That(_screen.AutoFit(Runs.Mining), Is.False, "it is that set already");
        Assert.That((Card.Purpose, Card.Program.Label), Is.EqualTo(("MINING ROCKS", "Nearest Rock")));

        Assert.That(_screen.AutoFit(Runs.Evidence), Is.False, "no frame of its size films");

        _screen.UseFrame(Surveyor);
        Assert.That(_screen.AutoFits.Select(p => p.Label), Is.EqualTo(new[] { "Story missions" }));
        Assert.That(_screen.AutoFit(Runs.Mining), Is.False);
    }

    private static readonly PurposeId Fighting = new("combat");
    private static readonly FittingId Plate = new("armour_plate_mk1");
    private static readonly FittingId Pulse = new("pulse_gun_mk1");
    private static readonly BotBuild Fighter = Runs.Set(Fighting, Hauler);

    /// <summary>A trip breaks parts by the hand of the kernel; here they are broken in place, which is all the screen can see of it.</summary>
    private void Break(BotId bot, params string[] sockets)
    {
        var there = Engine.State.Bots.Bots.Single(b => b.Id == bot);
        there.Build = sockets.Aggregate(there.Build, (build, socket) => build.WithBroken(socket));
        Engine.Advance(1);
        See();
    }

    [Test]
    public void ABrokenBot_SaysSoOnTheRosterAndTheStrip_AndCanBeRepaired()
    {
        Open(Fighter, Runs.MinerBuild);
        Assert.That((Card.Strip.CanRepair, _screen.Roster[0].Damage), Is.EqualTo((false, (string?)null)));
        Assert.That(_screen.Repair(), Is.False, "nothing is broken");

        Break(First, "defense", "tool");

        Assert.That(_screen.Roster.Select(r => r.Damage), Is.EqualTo(new[] { "2 BROKEN PARTS", null }));
        Assert.That((Card.Strip.Headline, Card.Strip.Notes, Card.Strip.CanRepair),
            Is.EqualTo((RoboticsScreen.NothingPlanned, new[] { "2 BROKEN PARTS" }, true)).Using<IReadOnlyList<string>>((a, b) => a.SequenceEqual(b) ? 0 : 1));
        Assert.That((Figure("DAMAGE"), Figure("ARMOUR")), Is.EqualTo(("0", "0")));
    }

    /// <summary>REPAIR is the kernel's own order for it and no other, sent by the button that sends every refit.</summary>
    [Test]
    public void Repair_PlansEveryBrokenSocketAtOnce_AndTheButtonSendsIt()
    {
        Open(Fighter);
        Break(First, "defense", "tool");
        var kernels = Engine.PlanOrder(Roster.Repair(Engine.Snapshot, First)!);

        Assert.That(_screen.Repair(), Is.True);

        Assert.That(Card.Boxes.Where(b => b.Mark == SocketBoxes.Planned).Select(b => b.Socket), Is.EquivalentTo(new[] { "defense", "tool" }));
        Assert.That((Card.Strip.Headline, Card.Strip.CanRepair), Is.EqualTo(("PLANNED REFIT · 2 CHANGES", false)));
        Order();
        Assert.That(Engine.Snapshot.Orders.Single().Jobs.Single().Work, Is.EqualTo(kernels.Work));

        Until(() => Bot(First) is { Hangar: not null, RefitOrder: null });
        Assert.That(Bot(First).Build, Is.EqualTo(Fighter));
    }

    [Test]
    public void Repair_KeepsWhatElseIsPlanned()
    {
        Open(Fighter);
        Break(First, "defense");
        Fit("thruster", Heavy);

        Assert.That(Card.Strip.CanRepair, Is.True, "the plan still has the plate broken");
        _screen.Repair();
        Assert.That(Card.Boxes.Where(b => b.Mark == SocketBoxes.Planned).Select(b => b.Socket), Is.EquivalentTo(new[] { "thruster", "defense" }));
    }

    /// <summary>One socket mended by itself: the same part chosen again, which was not on offer while the box held it, broken or not.</summary>
    [Test]
    public void ABrokenPart_CanBeReplacedByAnotherOfItsMake_AndTheOtherStaysBroken()
    {
        Open(Fighter);
        Break(First, "defense", "tool");
        _screen.PickSocket("defense");
        var row = _screen.Choices.Single(c => c.Fitting == Plate);

        Assert.That((row.InBox, row.Mark, FittingWords.Standing(row), FittingWords.Command(row)),
            Is.EqualTo((false, "BROKEN", (string?)null, "REPLACE THE BROKEN ONE")));
        Assert.That(row.Figures.Single(f => f.Label == "ARMOUR").Changes, Is.True);

        Assert.That(_screen.Take(Plate), Is.True);
        Assert.That(Card.Boxes.Select(b => (b.Socket, b.Tag)).Where(b => b.Tag is not null),
            Is.EqualTo(new[] { ("tool", "BROKEN"), ("defense", (string?)"PLANNED") }));
        Assert.That(_screen.Choices.Single(c => c.Fitting == Plate) is { InBox: true, Mark: "PLANNED" }, Is.True);
        Order();
        Until(() => Bot(First) is { Hangar: not null, RefitOrder: null });
        Assert.That(Bot(First).Build, Is.EqualTo(Fighter.WithBroken("tool")));
    }

    [Test]
    public void AFightersReadings_SayWhatItShoots_AndAMinersStayAsTheyWere()
    {
        Open(Runs.MinerBuild, Fighter);
        Assert.That(Card.Figures.Select(f => f.Label), Is.EqualTo(new[] { "SPACE", "HOLD", "POWER", "MASS", "CUTS", "ACCELERATION" }));

        _screen.PickSocket("tool");
        Assert.That(_screen.Choices.Single(c => c.Fitting == Pulse).Figures.Select(f => f.Label),
            Is.EqualTo(new[] { "SPACE", "HOLD", "POWER", "MASS", "CUTS", "ACCELERATION", "DAMAGE", "RANGE", "ARMOUR" }), "a laser against a gun, by both");

        _screen.Pick(Second);
        Assert.That(Card.Figures.Select(f => f.Label),
            Is.EqualTo(new[] { "SPACE", "HOLD", "POWER", "MASS", "ACCELERATION", "DAMAGE", "RANGE", "ARMOUR" }));
        Assert.That((Figure("DAMAGE"), Figure("RANGE"), Figure("ARMOUR")), Is.EqualTo(("35 EVERY 2 s", "25 TO 70 m", "300")));
    }

    /// <summary>Drone swarm spec, Decision 20: in a campaign that has not come to the ship wreck, no weapon, plate or purpose of a fight is named.</summary>
    [Test]
    public void WithStoryLocks_NothingOfAFightIsOffered_UntilTheStoryReachesIt()
    {
        _vessel = new Vessel(Vessel.Campaign);
        _vessel.PutInHangar(Runs.MinerBuild);
        Engine.Advance(1);
        _screen = new RoboticsScreen(Vessel.Catalog, Engine.Execute, Engine.PlanOrder);
        See();

        Assert.That(_screen.AutoFits.Select(p => p.Id), Is.EqualTo(new[] { Runs.Mining }));
        Assert.That(_screen.AutoFit(Fighting), Is.False);
        Assert.That((Box("sensor").Content, Box("sensor").Fits), Is.EqualTo((SocketBoxes.NothingToFit, false)));
        _screen.PickSocket("sensor");
        Assert.That(_screen.Choices, Is.Empty);
        Assert.That((Box("defense").Content, Box("defense").Fits), Is.EqualTo((SocketBoxes.NothingToFit, false)), "a disguise is for the other frame, and the plate is not told of");
        _screen.PickSocket("defense");
        Assert.That(_screen.Choices, Is.Empty);
        _screen.PickSocket("tool");
        Assert.That(_screen.Choices.Select(c => c.Fitting), Is.EquivalentTo(new FittingId?[] { null, Laser, Camera }));
        Assert.That(_screen.Take(Pulse), Is.False);

        _screen.NewBot();
        _screen.UseFrame(Surveyor);
        _screen.PickSocket("defense");
        Assert.That(_screen.Choices.Select(c => c.Fitting), Is.EquivalentTo(new FittingId?[] { null, new FittingId("camouflage") }), "a disguise is no part of a fight, and the plate is");
        _screen.Pick(First);
        _screen.PickSocket("tool");

        Accept(new RecordStoryFlag("ship_wreck"));

        Assert.That(_screen.AutoFits.Select(p => p.Id), Has.One.EqualTo(Fighting));
        Assert.That(Box("defense").Content, Is.EqualTo(SocketBoxes.Empty));
        Assert.That(_screen.Choices.Select(c => c.Fitting), Has.One.EqualTo((FittingId?)Pulse));
    }

    /// <summary>The card draws the bot as planned, so the player sees the lamp as the camouflage goes in, and the bare frame again as it comes out.</summary>
    [Test]
    public void TheCardsPicture_IsTheBareFrame_UntilTheCamouflageIsPlanned()
    {
        const string Bare = "loadouts/frames/surveyor_frame.svg+loadouts/tools/high_res_evidence_camera.svg";
        const string Lamp = "loadouts/frames/surveyor_frame.camouflaged.svg+loadouts/tools/high_res_evidence_camera.svg";
        var camouflage = new FittingId("camouflage");

        Open(BotBuilds.Empty(Vessel.Catalog, Surveyor).With("tool", Camera));
        Assert.That(Card.Picture, Is.EqualTo(Bare));
        Fit("defense", camouflage);
        Assert.That(Card.Picture, Is.EqualTo(Lamp), "planned");
        Fit("defense", null);
        Assert.That(Card.Picture, Is.EqualTo(Bare));

        _screen.NewBot();
        _screen.UseFrame(Surveyor);
        Fit("tool", Camera);
        Assert.That(Card.Picture, Is.EqualTo(Bare));
        Fit("defense", camouflage);
        Assert.That(Card.Picture, Is.EqualTo(Lamp), "drafted");
        Assert.That(_screen.Roster.Select(r => Path.GetFileNameWithoutExtension(r.Glyph)), Is.EqualTo(new[] { "surveyor", "lamp" }));
    }

    [Test]
    public void TheCamouflagesChoice_SaysItIsADisguise_AndListsItsPatterns_AndNoOtherDoes()
    {
        Open(Runs.MinerBuild);
        _screen.PickSocket("defense");
        Assert.That(_screen.Choices.Where(c => c.Patterns is not null).Select(c => (c.Fitting, c.Patterns)),
            Is.EqualTo(new[] { ((FittingId?)new FittingId("camouflage"), "DISGUISE · PATTERNS: CEILING LIGHT") }));

        _screen.PickSocket("tool");
        Assert.That(_screen.Choices.Select(c => c.Patterns), Is.All.Null);
    }

    [Test]
    public void AutoFit_OnABot_PlansOnlyTheSwapsItNeeds()
    {
        Open(Runs.MinerBuild.With("thruster", Heavy), Vessel.Bare(Surveyor).With("power", CoreMk1));

        Assert.That(_screen.AutoFit(Runs.Mining), Is.True);
        Assert.That(Card.Boxes.Where(b => b.Mark is not null).Select(b => (b.Socket, b.Fitting)), Is.EqualTo(new[] { ("thruster", (FittingId?)Standard) }));
        Assert.That(Card.Strip.Headline, Is.EqualTo("PLANNED REFIT · 1 CHANGE"));
        Assert.That(Bot(First).Build, Is.EqualTo(Runs.MinerBuild.With("thruster", Heavy)), "nothing in the world");

        _screen.Pick(Second);
        Assert.That(_screen.AutoFit(Runs.Evidence), Is.True);
        Assert.That(Card.Boxes.Where(b => b.Mark is not null).Select(b => (b.Socket, b.Fitting)),
            Is.EqualTo(new[] { ("tool", (FittingId?)Camera), ("thruster", Hover), ("power", null), ("defense", new FittingId("camouflage")) }), "a socket the set leaves empty is emptied");
    }

    [Test]
    public void APlannedRefit_SaysItsChanges_ItsMaterial_WhatIsShort_AndThatPartsLeaveAsScrap()
    {
        Open(Runs.MinerBuild.With("power", null), Runs.MinerBuild);
        Fit("power", CoreMk1);
        Assert.That(Card.Strip.Notes, Is.Empty, "nothing comes out");
        Assert.That(Card.Strip.Takes, Is.EqualTo(new[] { new SupplyLine(Metal, "30 kg", "IN STORAGE", InputSource.Held) }));

        Fit("thruster", Heavy);
        NoMetal();
        Engine.Advance(1);
        See();
        var strip = Card.Strip;
        Assert.That(strip.Headline, Is.EqualTo("PLANNED REFIT · 2 CHANGES"));
        Assert.That(strip.Notes, Is.EqualTo(new[] { RoboticsScreen.LeavesAsScrap }));
        Assert.That((strip.Takes.Single().Amount, strip.Takes.Single().Source), Is.EqualTo(("140 kg", InputSource.Made)));
        Assert.That(strip.Takes.Single().Words, Does.StartWith("NEEDS 140 kg BASIC METALS"));
        Assert.That(strip.Button, Is.EqualTo(new OrderButton("SEND TO FACTORY", "CONFIRM SEND", true, false, null)), "a shortage refuses nothing");

        // The plan is this bot's: another shows none, and it is there on coming back.
        _screen.Pick(Second);
        Assert.That((Card.Strip.Headline, Card.Strip.Button), Is.EqualTo((RoboticsScreen.NothingPlanned, (OrderButton?)null)));
        _screen.Pick(First);
        Assert.That(Card.Strip.Headline, Is.EqualTo("PLANNED REFIT · 2 CHANGES"));
        _screen.ClearPlan();
        Assert.That((Card.Strip.Headline, Card.Strip.CanClear), Is.EqualTo((RoboticsScreen.NothingPlanned, false)));
    }

    [Test]
    public void APlanTakenBackToWhatTheBotHas_IsNoPlan()
    {
        Open(Runs.MinerBuild);
        Fit("thruster", Compact);
        Fit("thruster", Standard);

        Assert.That((Card.Strip.Headline, Card.Strip.CanClear), Is.EqualTo((RoboticsScreen.NothingPlanned, false)));
        Assert.That(_screen.Press(), Is.False);
        Assert.That(_screen.Press(), Is.False);
        Assert.That(Engine.Snapshot.Orders, Is.Empty);
    }

    [Test]
    public void SendToFactory_AsksASecondPress_AndPlacesOneRefitOrder()
    {
        Open(Runs.MinerBuild);
        Fit("thruster", Compact);
        Fit("power", CoreMk2);

        Assert.That(_screen.Press(), Is.False);
        See();
        Assert.That((Card.Strip.Button!.Armed, Engine.Snapshot.Orders.Count), Is.EqualTo((true, 0)));

        // A change to what would be sent takes the press back.
        Fit("power", CoreMk1);
        Assert.That(Card.Strip.Button!.Armed, Is.False);
        Fit("power", CoreMk2);
        Order();

        var work = Engine.Snapshot.Orders.Single().Jobs.Single().Work;
        Assert.That(work, Is.EqualTo(new Refit(First, Runs.MinerBuild, Runs.MinerBuild.With("thruster", Compact).With("power", CoreMk2))));
        Assert.That(_screen.Queuing.Order, Is.EqualTo(Engine.Snapshot.Orders.Single().Id));
        Assert.That((_screen.Press(), _screen.Press(), Engine.Snapshot.Orders.Count), Is.EqualTo((false, false, 1)));
    }

    /// <summary>BACK, and the screen closing: only the first press is taken back.</summary>
    [Test]
    public void Back_TakesTheFirstPressBack_AndLeavesThePlanTheDraftAndTheSocket()
    {
        Open(Runs.MinerBuild);
        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        var draft = _screen.Draft;
        _screen.Pick(First);
        Fit("thruster", Compact);
        _screen.Press();
        Assert.That(Card.Strip.Button!.Armed, Is.True, "fixture");

        _screen.Back();

        Assert.That((Card.Strip.Headline, Box("thruster").Content, Box("thruster").Picked, _screen.Draft),
            Is.EqualTo(("PLANNED REFIT · 1 CHANGE", "Compact Thruster", true, draft)));
        Assert.That(Card.Strip.Button!.Armed, Is.False);
        Assert.That((_screen.Press(), Engine.Snapshot.Orders.Count), Is.EqualTo((false, 0)), "it arms again");
    }

    /// <summary>
    /// A closed screen is handed no snapshot, so it never sees that its bot left and came home. The view's <c>Back</c> as it
    /// closes is all that keeps one press from sending the bot off then.
    /// </summary>
    [Test]
    public void AScreenClosedWithItsButtonArmed_OpensAtRest_ThoughItsBotFlewMeanwhile()
    {
        Open(Runs.MinerBuild);
        Fit("thruster", Compact);
        _screen.Press();
        _screen.Back();

        Launches.Send(Engine, DockA, Runs.RiftId);
        Missions.AdvanceUntilAllHome(Engine);
        for (var tick = 0; Bot(First).Hangar is null; tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: never home");
            Engine.Advance(1);
        }

        See();
        Assert.That((Card.Strip.Headline, Card.Strip.Button!.Armed), Is.EqualTo(("PLANNED REFIT · 1 CHANGE", false)));
        Assert.That((_screen.Press(), Engine.Snapshot.Orders.Count), Is.EqualTo((false, 0)));
    }

    /// <summary>A refusal is not the button's, so closing the screen does not take it back.</summary>
    [Test]
    public void Back_LeavesTheLastRefusal()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild);
        _screen.Rename(Bot(Second).Name);

        _screen.Back();

        Assert.That(_screen.Refused, Is.Not.Null);
    }

    /// <summary>The two seconds after an order hold whatever is on the card, so a double press never arms the next one.</summary>
    [Test]
    public void WhileAnOrderIsQueuing_NothingElseIsPlaced_UntilItsTimeIsUp()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild);
        _screen.Pick(Second);
        Fit("thruster", Compact);
        _screen.Pick(First);
        Fit("thruster", Compact);
        Order();

        _screen.Pick(Second);
        Assert.That((Card.Strip.Button!.Text, Card.Strip.Button.Enabled, _screen.Press()), Is.EqualTo(("QUEUING", false, false)));
        Assert.That(_screen.Advance(QueuingHold.HoldMs - 1), Is.False);
        Assert.That(_screen.Advance(1), Is.True);
        Assert.That((Card.Strip.Button!.Text, Card.Strip.Button.Enabled, Card.Strip.Button.Armed), Is.EqualTo(("SEND TO FACTORY", true, false)));
        Order();
        Assert.That(Engine.Snapshot.Orders, Has.Count.EqualTo(2));
    }

    [Test]
    public void ABotWhoseRefitIsOrdered_ShowsThatOrder_HeldOrCancelledThere_UntilItLeaves()
    {
        Open(Runs.MinerBuild);
        Fit("thruster", Compact);
        Order();
        var name = Bot(First).Name;
        var order = Engine.Snapshot.Orders.Single().Id;

        Assert.That((Card.Strip.Headline, Card.Strip.Button), Is.EqualTo(($"{name} IS WAITING FOR REFIT", (OrderButton?)null)));
        Assert.That((Card.Strip.Order!.Id, Card.Strip.Order.Held, Card.Strip.Order.Locked), Is.EqualTo((order, false, (string?)null)));
        Assert.That(Card.Strip.Notes, Is.EqualTo(new[] { "THRUSTER: STANDARD THRUSTER → COMPACT THRUSTER" }));
        Assert.That((Box("thruster").Content, Box("thruster").Mark), Is.EqualTo(("Standard Thruster", (string?)null)), "it is planned no more, and not fitted yet");
        _screen.PickSocket("power");
        Assert.That((_screen.Choices.Count, _screen.Take(CoreMk2), _screen.AutoFits.Count), Is.EqualTo((0, false, 0)));

        Accept(new HoldOrder(order));
        Assert.That((Card.Strip.Order!.Held, Card.Strip.Notes.Count), Is.EqualTo((true, 1)));
        Accept(new CancelOrder(order));
        Assert.That(Card.Strip.Notes, Is.Empty);
        Assert.That((Card.Strip.Headline, Card.Strip.Order, Card.Where), Is.EqualTo((RoboticsScreen.NothingPlanned, (OrderRow?)null, "IN HANGAR")));

        _screen.Advance(QueuingHold.HoldMs);
        Fit("thruster", Compact);
        Order();
        Until(() => Bot(First).Factory is not null);
        Assert.That(Card.Strip.Order!.Locked, Is.EqualTo($"{name} HAS LEFT FOR ITS REFIT"));
        Assert.That(Card.Strip.Headline, Is.EqualTo($"{name} IS AT FACTORY"));
        Assert.That(Engine.Execute(new CancelOrder(Card.Strip.Order.Id)), Is.InstanceOf<CommandRefused>());
    }

    /// <summary>A part may cost nothing, and then no Scrap comes of taking it out.</summary>
    [Test]
    public void APlanThatTakesOutAPartThatCostNothing_PromisesNoScrap()
    {
        Open(Runs.MinerBuild);
        var catalog = Vessel.Catalog with
        {
            Fittings = Vessel.Catalog.Fittings.Select(f => f.Id == Standard ? f with { Cost = Array.Empty<ItemAmount>() } : f).ToList(),
        };
        var engine = new SimulationEngine(catalog, Engine.State);
        _screen = new RoboticsScreen(catalog, engine.Execute, engine.PlanOrder);
        _screen.See(engine.Snapshot);

        Fit("thruster", Compact);
        Assert.That(Card.Strip.Notes, Is.Empty);
        Fit("power", CoreMk2);
        Assert.That(Card.Strip.Notes, Is.EqualTo(new[] { RoboticsScreen.LeavesAsScrap }), "the core cost something");
    }

    /// <summary>
    /// Read off the order and the bot and not off the plan the player made, which is gone with the second press: so each of two
    /// bots has its own, and it is there on a screen opened over a loaded world. The factory changes the bot before it is home,
    /// and from then on there is nothing left to say.
    /// </summary>
    [Test]
    public void AnOrderedRefit_SaysWhatItChanges_ForEachBot_AfterALoad_AndUntilTheFactoryHasDoneIt()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild.With("power", null));
        _vessel.Put(Engine.State.Vessel.Hold, new ItemId("technical_materials"), 100_000);
        Fit("thruster", Heavy);
        Fit("power", null);
        Order();
        _screen.Advance(QueuingHold.HoldMs);
        _screen.Pick(Second);
        Fit("power", CoreMk2);
        Order();
        const string first = "THRUSTER: STANDARD THRUSTER → HEAVY THRUSTER · POWER: POWER CORE MK1 → EMPTY";
        const string second = "POWER: EMPTY → POWER CORE MK2";
        Assert.That(Card.Strip.Notes, Is.EqualTo(new[] { second }));

        var read = WorldSave.Read(WorldSave.Write(Vessel.Catalog, Engine.State), Vessel.Catalog, new[] { Vessel.Scenario });
        Assert.That(read.Errors, Is.Empty, "fixture");
        var engine = new SimulationEngine(Vessel.Catalog, read.State!);
        var opened = new RoboticsScreen(Vessel.Catalog, engine.Execute, engine.PlanOrder);
        var seen = new HashSet<(BotId, bool Left, bool Changed)>();
        for (var tick = 0; engine.State.Orders.Ranked.Count > 0; tick++, engine.Advance(1))
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: never done");
            opened.See(engine.Snapshot);
            foreach (var (id, says, from) in new[] { (First, first, Runs.MinerBuild), (Second, second, Runs.MinerBuild.With("power", null)) })
            {
                opened.Pick(id);
                var bot = engine.Snapshot.Bots.Single(b => b.Id == id);
                Assert.That(opened.Card!.Strip.Notes, Is.EqualTo(bot.Build == from ? new[] { says } : Array.Empty<string>()), $"{id}, {tick} ticks on");
                Assert.That(opened.Card.Boxes.Select(b => b.Fitting), Is.EqualTo(bot.Build.Sockets.Select(s => s.Fitting)), "the boxes are what it carries");
                seen.Add((id, bot.Factory is not null, bot.Build != from));
            }
        }

        Assert.That(seen, Is.SupersetOf(new[] { (First, false, false), (First, true, false), (First, true, true), (Second, true, false), (Second, true, true) }),
            "fixture: each was seen before it left, at the factory and on its way home");
    }

    [Test]
    public void ABotThatIsAway_CannotBePlannedFor_AndTheStripSaysWhereItIs()
    {
        Open(Runs.MinerBuild);
        Accept(Launches.Of(Engine, DockA, Runs.RiftId));
        _screen.PickSocket("thruster");

        Assert.That((_screen.Choices.Count, _screen.AutoFits.Count), Is.EqualTo((0, 0)));
        Assert.That((_screen.Take(Compact), _screen.AutoFit(Runs.Evidence), _screen.Press()), Is.EqualTo((false, false, false)));
        Assert.That(Card.Strip.Headline, Is.EqualTo($"{Bot(First).Name} IS AWAY · PAD 1"));
        Assert.That(Card.Strip.Button, Is.Null);
        Assert.That((Card.Program.CanChange, Card.Program.Why), Is.EqualTo((false, $"{Bot(First).Name} IS AWAY · PAD 1")));
    }

    [Test]
    public void APlanForABotThatLeaves_IsKept_AndOfferedAgainWhenItIsHome()
    {
        Open(Runs.MinerBuild);
        Fit("thruster", Compact);
        _screen.Press();
        Accept(Launches.Of(Engine, DockA, Runs.RiftId));

        Assert.That((Card.Strip.Button, Box("thruster").Content, Box("thruster").Mark), Is.EqualTo(((OrderButton?)null, "Standard Thruster", (string?)null)));
        Assert.That(Card.Strip.Notes, Is.EqualTo(new[] { RoboticsScreen.PlanIsKept }));
        Assert.That(Card.Strip.CanClear, Is.True);

        Until(() => Bot(First).Hangar is not null);
        Assert.That((Card.Strip.Headline, Box("thruster").Content), Is.EqualTo(("PLANNED REFIT · 1 CHANGE", "Compact Thruster")));
        Assert.That(Card.Strip.Button!.Armed, Is.False, "the press before it left is not remembered");
    }

    [Test]
    public void ACopy_StartsOnTheBotsFrameFittingsAndProgram_WhereverTheBotIs()
    {
        var built = Runs.Set(Fighting, Hauler).With("thruster", Compact);
        var filming = Runs.Set(Runs.Evidence, Surveyor);
        Open(Runs.MinerBuild, built, filming);
        var written = ((CommandAccepted)Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Fighting), "To The End", Fights.ToTheEnd.Rules))).Program!.Value;
        Accept(new SetBotProgram(Second, written));
        Engine.State.Vessel.Computer!.Found = new FoundSite(Fights.ShipWreck, Engine.State.Clock.Tick);
        Accept(new LaunchExpedition(DockA, Fights.ShipWreck, new[] { Second }));

        _screen.NewBot();
        Assert.That(Card.Copies, Is.EqualTo(new[] { new CopyChoice(First, Bot(First).Name, "MINING ROCKS"), new CopyChoice(Second, Bot(Second).Name, "FIGHTING DRONES"), new CopyChoice(Third, Bot(Third).Name, "STORY MISSIONS") }));
        Assert.That(Card.Frames, Is.EqualTo(new[] { new FrameChoice(Hauler, "HAULER", true), new FrameChoice(Surveyor, "SURVEYOR", false) }));
        _screen.CopyOf(Second);

        Assert.That(_screen.Draft, Is.EqualTo(new BotDesign(built, written)));
        Assert.That((Card.FrameLabel, Card.Program.Label, Card.Record), Is.EqualTo(("HAULER", "To The End", (string?)null)));

        _screen.CopyOf(Third);
        Assert.That(_screen.Draft, Is.EqualTo(new BotDesign(filming, null)));
        Assert.That(Card.FrameLabel, Is.EqualTo("SURVEYOR"));
    }

    [Test]
    public void CreateCopy_MakesTheDraftLikeTheBotOnTheCard_WhereverItIs()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild.With("thruster", Compact));
        Accept(new LaunchExpedition(DockA, Runs.RiftId, new[] { Second }));
        _screen.Pick(Second);

        Assert.That(_screen.CreateCopy(), Is.True);
        Assert.That((Card.IsDraft, _screen.Draft!.Build), Is.EqualTo((true, Bot(Second).Build)));
        Assert.That(_screen.CreateCopy(), Is.False, "the draft is no bot to copy");

        _screen.Pick(First);
        Assert.That(_screen.CreateCopy(), Is.True, "a copy nobody has changed is not worth asking about");
        Assert.That(_screen.Draft!.Build, Is.EqualTo(Runs.MinerBuild));
    }

    [Test]
    public void CreateCopy_AsksBeforeItLosesADesignThePlayerChanged()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild);
        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        Fit("thruster", Heavy);
        var draft = _screen.Draft;

        _screen.Pick(First);
        Assert.That((_screen.CreateCopy(), Card.CopyArmed, _screen.Draft), Is.EqualTo((false, true, draft)));
        _screen.Pick(Second);
        Assert.That(Card.CopyArmed, Is.False, "it was armed for the other bot");
        Assert.That(_screen.CreateCopy(), Is.False);
        _screen.Back();
        Assert.That((Card.CopyArmed, _screen.Draft), Is.EqualTo((false, draft)));

        _screen.CreateCopy();
        Assert.That(_screen.CreateCopy(), Is.True);
        Assert.That(_screen.Draft!.Build, Is.EqualTo(Runs.MinerBuild));
    }

    [Test]
    public void CopyFrom_PlansTheOtherBotsFittings_AndTheFactoryMakesThemSo()
    {
        var like = Runs.MinerBuild.With("thruster", Heavy).With("power", null);
        Open(Runs.MinerBuild, like);
        var program = Bot(First).Program;

        Assert.That(Card.Copies, Is.EqualTo(new[] { new CopyChoice(Second, Bot(Second).Name, "MINING ROCKS") }));
        Assert.That(_screen.CopyFrom(First), Is.False, "a bot is no copy of itself");
        Assert.That(_screen.CopyFrom(Second), Is.True);
        Assert.That((Box("thruster").Mark, Box("power").Mark, Card.Strip.Headline), Is.EqualTo(("PLANNED", "PLANNED", "PLANNED REFIT · 2 CHANGES")));
        Assert.That(Bot(First).Build, Is.EqualTo(Runs.MinerBuild), "nothing is changed until it is sent");
        Assert.That(_screen.CopyFrom(Second), Is.False, "it is planned so already");

        Order();
        Assert.That(Card.Copies, Is.Empty, "nothing can be planned while its refit is ordered");
        Until(() => Bot(First).Build == like && Bot(First).Hangar is not null);
        Assert.That(Bot(First).Program, Is.EqualTo(program));
    }

    [Test]
    public void CopyFrom_ListsABotOnAnotherFrame_AndCannotTakeIt()
    {
        Open(Runs.MinerBuild, Runs.Set(Runs.Evidence, Surveyor));

        Assert.That(Card.Copies.Single().Words, Is.EqualTo($"{Bot(Second).Name} · STORY MISSIONS · ANOTHER FRAME"));
        Assert.That(_screen.CopyFrom(Second), Is.False);
        Assert.That(Card.Strip.Headline, Is.EqualTo(RoboticsScreen.NothingPlanned));
    }

    [Test]
    public void CopyFrom_OnADraft_MakesItACopy_WhateverItsFrame_AndOrdersNothing()
    {
        Open(Runs.MinerBuild, Runs.Set(Runs.Evidence, Surveyor));
        _screen.NewBot();
        Fit("thruster", Heavy);

        Assert.That(Card.Copies.Select(c => c.Refusal), Is.EqualTo(new string?[] { null, null }));
        Assert.That(_screen.CopyFrom(Second), Is.True);
        Assert.That((Card.IsDraft, _screen.Draft), Is.EqualTo((true, new BotDesign(Bot(Second).Build, Bot(Second).Program))));
        Assert.That(Engine.Snapshot.Orders, Is.Empty);
    }

    [Test]
    public void CopyFromABrokenBot_PlansWholeParts()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild.With("thruster", Heavy).WithBroken("thruster"));

        Assert.That(_screen.CopyFrom(Second), Is.True);
        Assert.That((Box("thruster").Content, Card.Strip.CanRepair, Card.Strip.Refusal), Is.EqualTo(("Heavy Thruster", false, (string?)null)));
    }

    /// <summary>Both shipped frames have the same five sockets, so the frame that lacks one is the test's own.</summary>
    [Test]
    public void ACopyMovedToTheOtherFrame_KeepsWhatHasASocketThere_AndNamesWhatItDropped()
    {
        var items = Vessel.Catalog.Items.Select(i => i.Id != Surveyor ? i : i with
        {
            // Large, so that only its sockets differ: no thruster's, and one of the power socket's name that takes a sensor.
            Frame = i.Frame! with { Size = FrameSize.Large, Sockets = new SocketDefinition[] { new("tool", SocketKind.Tool), new("power", SocketKind.Sensor) } },
        }).ToList();
        Open(Runs.MinerBuild);
        _screen = new RoboticsScreen(Vessel.Catalog with { Items = items }, Engine.Execute, Engine.PlanOrder);
        See();
        _screen.NewBot();
        _screen.CopyOf(First);
        _screen.PickSocket("thruster");
        _screen.UseFrame(Surveyor);

        Assert.That(_screen.Draft!.Build, Is.EqualTo(new BotBuild(Surveyor, new SocketFitting[] { new("tool", Laser), new("power", null) })));
        Assert.That(_screen.Dropped, Is.EqualTo(new[] { "Standard Thruster", "Power Core Mk1" }));
        Assert.That(Card.Strip.Notes, Has.Member("THE SURVEYOR TAKES NO: STANDARD THRUSTER, POWER CORE MK1"));
        Assert.That(Card.Boxes.Select(b => (b.Mark, b.Picked)), Is.All.EqualTo(((string?)null, false)));

        _screen.UseFrame(Surveyor);
        Assert.That(_screen.Dropped, Has.Count.EqualTo(2), "the frame it is on already changes nothing");
        _screen.UseFrame(Hauler);
        Assert.That(_screen.Dropped, Is.Empty);
    }

    /// <summary>Each frame has parts the other does not take (frame sizes spec, Decision 4), and the card says which were left behind.</summary>
    [Test]
    public void ADraftMovedToAFrameOfAnotherSize_LosesWhatThatFrameDoesNotTake_AndCanBeOrdered()
    {
        Open(Runs.MinerBuild.With("thruster", Heavy).With("defense", Plate), Runs.Set(Runs.Evidence, Surveyor));
        _screen.NewBot();
        _screen.CopyOf(First);
        _screen.UseFrame(Surveyor);

        Assert.That(_screen.Draft!.Build, Is.EqualTo(Vessel.Bare(Surveyor).With("power", CoreMk1).With("defense", Plate)));
        Assert.That(Card.Strip.Notes, Has.Member("THE SURVEYOR TAKES NO: MINING LASER MK1, HEAVY THRUSTER"));
        Assert.That(Card.Strip.Refusal, Is.Null);

        _screen.CopyOf(Second);
        _screen.UseFrame(Hauler);
        Assert.That(_screen.Draft!.Build, Is.EqualTo(Vessel.Bare(Hauler)));
        Assert.That(Card.Strip.Notes, Has.Member("THE HAULER TAKES NO: HIGH-RES EVIDENCE CAMERA, HOVER ENGINE, CAMOUFLAGE"));
    }

    /// <summary>A part for the other frame stays on the list, or the player would look for the laser and not learn where it goes.</summary>
    [Test]
    public void APartForAnotherSize_IsListed_WithTheFrameItIsFor()
    {
        Open();
        _screen.NewBot();
        _screen.PickSocket("tool");
        Assert.That(_screen.Choices.Where(c => c.Refusal is not null).Select(c => (c.Fitting, c.Refusal)),
            Is.EqualTo(new[] { ((FittingId?)Camera, "High-Res Evidence Camera goes only on a small frame.") }));

        _screen.UseFrame(Surveyor);
        _screen.PickSocket("tool");
        Assert.That(_screen.Choices.Where(c => c.Refusal is not null).Select(c => c.Refusal),
            Is.EqualTo(new[] { "Mining Laser Mk1 goes only on a large frame.", "Rail Gun Mk1 goes only on a large frame.", "Pulse Gun Mk1 goes only on a large frame." }));
        _screen.PickSocket("power");
        Assert.That(_screen.Choices.Where(c => c.Refusal is null).Select(c => c.Fitting), Is.EqualTo(new FittingId?[] { null, CoreMk1 }));
    }

    [Test]
    public void ADraftThatCannotWork_ShowsItsReason_AndCanStillBeOrdered()
    {
        Open();
        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        Fit("thruster", null);

        Assert.That((Card.Lack, Card.Strip.Button!.Caution), Is.EqualTo(("NO THRUSTER", (string?)null)));
        _screen.Press();
        Assert.That(Card.Strip.Button, Is.EqualTo(new OrderButton("ASSEMBLE", "CONFIRM ASSEMBLE", true, true, "NO THRUSTER")));
        Assert.That(_screen.Press(), Is.True);
        See();
        Assert.That(((Assemble)Engine.Snapshot.Orders.Single().Jobs.Single().Work).Design.Build, Is.EqualTo(Runs.MinerBuild.With("thruster", null)));
        Assert.That(_screen.Draft, Is.Null, "it is the bot on order now");

        // The demo's camera bot has no thruster and wants none.
        _screen.NewBot();
        _screen.UseFrame(Surveyor);
        _screen.AutoFit(Runs.Evidence);
        Assert.That(Card.Lack, Is.Null);
    }

    [Test]
    public void WithTheHangarFull_AssembleReadsSo_AndIsOff()
    {
        Open(Enumerable.Repeat(Runs.MinerBuild, 5).ToArray());
        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        _screen.Press();
        Assert.That(Card.Strip.Button!.Armed, Is.True, "fixture: one place is left");

        _vessel.PutInHangar(Runs.MinerBuild);
        Engine.Advance(1);
        See();

        Assert.That(Card.Strip.Button, Is.EqualTo(new OrderButton("HANGAR FULL", "CONFIRM ASSEMBLE", false, false, null)));
        Assert.That((Card.Strip.Refusal, Card.Strip.Takes.Count), Is.EqualTo(((string?)null, 1)), "the button says it, and the cost still reads");
        Assert.That((_screen.Press(), _screen.Press(), Engine.Snapshot.Orders.Count), Is.EqualTo((false, false, 0)));
        Assert.That(_screen.HangarCount, Is.EqualTo("6 OF 6"));
    }

    [Test]
    public void OneDraftIsKept_AndANewWorldHasNone()
    {
        Open(Runs.MinerBuild);
        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        var draft = _screen.Draft;

        _screen.Pick(First);
        Assert.That((Card.Bot, _screen.Roster.Count(r => r.IsDraft)), Is.EqualTo(((BotId?)First, 1)));
        _screen.PickDraft();
        Assert.That((Card.IsDraft, Card.Name), Is.EqualTo((true, "NEW BOT")));
        _screen.Pick(First);
        _screen.NewBot();
        Assert.That((_screen.Draft, _screen.Roster.Count(r => r.IsDraft), Card.IsDraft), Is.EqualTo((draft, 1, true)));

        var parked = new ParkedState();
        parked.Park(_screen);
        parked.DropWorld();
        Assert.That(parked.Find<RoboticsScreen>(), Is.Null);

        _screen.Discard();
        Assert.That((_screen.Draft, Card.Bot, _screen.Roster.Count), Is.EqualTo(((BotDesign?)null, (BotId?)First, 1)));
        _screen.PickDraft();
        Assert.That(Card.Bot, Is.EqualTo(First), "there is no draft to pick");
    }

    [Test]
    public void ANewVessel_HasNoCard_UntilThereIsADraftOrABot()
    {
        Open();
        Assert.That((_screen.Card, _screen.Roster.Count, _screen.HangarCount), Is.EqualTo(((BotCard?)null, 0, "0 OF 6")));
        Assert.That((_screen.Take(Laser), _screen.Press(), _screen.Rename("Kitty"), _screen.GiveProgram(Runs.NearestRock.Id)), Is.EqualTo((false, false, false, false)));

        _screen.NewBot();
        _screen.AutoFit(Runs.Mining);
        Order2();
        Assert.That(_screen.Card, Is.Null);
        Until(() => Engine.Snapshot.Bots.Count == 1);
        Assert.That((Card.Bot, _screen.Roster.Count), Is.EqualTo(((BotId?)First, 1)));

        void Order2()
        {
            _screen.Press();
            Assert.That(_screen.Press(), Is.True);
            See();
        }
    }

    [Test]
    public void Rename_AndProgramChange_ShowTheKernelsRefusal()
    {
        Open(Runs.MinerBuild, Runs.MinerBuild);

        Assert.That(_screen.Rename(Bot(Second).Name), Is.False);
        Assert.That((_screen.Refused!.Command, _screen.Refused.Reason),
            Is.EqualTo(((Command)new RenameBot(First, Bot(Second).Name), $"'{Bot(Second).Name}' is another bot's name.")));
        Assert.That(_screen.Rename("  Kitty "), Is.True);
        See();
        Assert.That((_screen.Refused, Card.Name), Is.EqualTo(((CommandRefused?)null, "Kitty")));

        var written = ((CommandAccepted)Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Spread Out", Runs.SpreadOut.Rules))).Program!.Value;
        See();
        Assert.That(Card.Program.Choices.Select(p => (p.Name, p.Kept)), Does.Contain(("Nearest Rock", true)).And.Contain(("Spread Out", false)));
        Assert.That(_screen.GiveProgram(written), Is.True);
        See();
        Assert.That((Card.Program.Label, Bot(First).Program), Is.EqualTo(("Spread Out", (ProgramId?)written)));

        Accept(new LaunchExpedition(DockA, Runs.RiftId, new[] { First }));
        Assert.That(_screen.GiveProgram(Runs.NearestRock.Id), Is.False);
        Assert.That(_screen.Refused!.Reason, Is.EqualTo("Kitty is not in the hangar."));
        _screen.Pick(Second);
        Assert.That(_screen.Refused, Is.Null);
    }

    /// <summary>A draft keeps the program it is given, and shows the one its bot would start on when that is another.</summary>
    [Test]
    public void ADraftsProgram_IsTheOneItsBotWouldStartOn()
    {
        Open();
        var written = ((CommandAccepted)Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Spread Out", Runs.SpreadOut.Rules))).Program!.Value;
        See();
        _screen.NewBot();
        Assert.That((Card.Program.Id, Card.Program.Label, Card.Program.CanChange, Card.Purpose, Card.Lack),
            Is.EqualTo(((ProgramId?)null, "NONE", false, "NO TOOL", "NO TOOL")));

        _screen.AutoFit(Runs.Mining);
        Assert.That(_screen.GiveProgram(written), Is.True);
        Assert.That(_screen.GiveProgram(new ProgramId("basic")), Is.False, "a factory's");
        Assert.That((Card.Program.Label, _screen.Draft!.Program), Is.EqualTo(("Spread Out", (ProgramId?)written)));

        Fit("tool", Pulse);
        Assert.That(Card.Program.Label, Is.EqualTo(Fights.Fighter.Label), "the one it was given is for another tool");
        _screen.UseFrame(Surveyor);
        Fit("tool", Camera);
        Assert.That((Card.Program.Id, Card.Program.Label, Card.Program.CanChange), Is.EqualTo(((ProgramId?)null, "MISSION IS UPLOADED", false)));
        _screen.UseFrame(Hauler);
        Fit("tool", Laser);
        Assert.That(Card.Program.Label, Is.EqualTo("Spread Out"));
        Accept(new DeleteProgram(written));
        Assert.That(Card.Program.Label, Is.EqualTo("Nearest Rock"));
    }

    /// <summary>A refusal the planner does not make is the kernel's at the placing, and it stays under the button till the next press.</summary>
    [Test]
    public void AnOrderTheKernelRefuses_ShowsItsReason_AndKeepsThePlan()
    {
        Open(Runs.MinerBuild);
        _screen = new RoboticsScreen(Vessel.Catalog, command => new CommandRefused(command, "Not now."), Engine.PlanOrder);
        See();
        Fit("thruster", Compact);
        _screen.Press();
        Assert.That(_screen.Press(), Is.False);

        Assert.That((Card.Strip.Refusal, Card.Strip.Headline, _screen.Queuing.Active), Is.EqualTo(("Not now.", "PLANNED REFIT · 1 CHANGE", false)));
        _screen.Press();
        Assert.That(Card.Strip.Refusal, Is.Null);
    }

    /// <summary>A factory whose program has no line for orders would leave the bot unbuilt for good, which the plan warns of.</summary>
    [Test]
    public void AFactoryThatTakesNoQueuedWork_IsWarnedOf_ApartFromTheNotes()
    {
        Open(Runs.MinerBuild);
        var idle = ((CommandAccepted)Engine.Execute(new AddProgram(FacilityType.Factory, "Idle", Array.Empty<ProgramRule>()))).Program!.Value;
        Accept(new SetRoomProgram(new ExecutorId("factory_a"), idle));
        var warning = new[] { "FACTORY ALPHA'S PROGRAM TAKES NO QUEUED WORK" };

        Fit("thruster", Compact);
        Assert.That(Card.Strip.Notes, Is.EqualTo(new[] { RoboticsScreen.LeavesAsScrap }));
        Assert.That(Card.Strip.Warnings, Is.EqualTo(warning));

        _screen.NewBot();
        Assert.That(Card.Strip.Notes, Is.Empty);
        Assert.That(Card.Strip.Warnings, Is.EqualTo(warning));
    }
}
