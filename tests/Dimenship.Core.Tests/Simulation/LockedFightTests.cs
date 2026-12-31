using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// In a campaign everything of a fight waits for the story (drone swarm spec, Decision 20), and the kernel holds the lock: every command
/// that names a part, a purpose, a program or the site is refused in the player's words, and one flag opens them all. On the shipped content,
/// since it is the shipped campaign that has to say nothing.
/// </summary>
public class LockedFightTests
{
    private static readonly PurposeId Fighting = new("combat");
    private static readonly PurposeId Mining = new("mining");
    private static readonly StratumId ShipWreck = new("ship_wreck");
    private static readonly ProgramId Fighter = new("basic_fighter");
    private static readonly ProgramId NearestRock = new("nearest_rock");
    private static readonly FittingId Plate = new("armour_plate_mk1");
    private const string Flag = "ship_wreck";
    private const string FightingIsClosed = "Fighting drones is closed until the story reaches it.";

    private static BotBuild Set(PurposeId purpose) => Shipped.Catalog.Purpose(purpose)!.BasicSet(DefaultVessel.Hauler)!;

    /// <summary>The stocked vessel with a miner aboard, under the story's locks or not, and the ship wreck <paramref name="found"/> or not.</summary>
    private static SimulationEngine Engine(bool storyLocks = true, bool found = false)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.StockedVessel with { StoryLocks = storyLocks });
        state.Vessel.Computer!.Found = found ? new FoundSite(ShipWreck, state.Clock.Tick) : null;
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, Set(Mining));
        return new SimulationEngine(Shipped.Catalog, state);
    }

    private static string? Refusal(SimulationEngine engine, Command command) => (engine.Execute(command) as CommandRefused)?.Reason;

    private static OrderRequest New(SimulationEngine engine, BotBuild build) => BotOrder.New(engine.Snapshot, new BotDesign(build, null));

    private static OrderRequest RefitTo(SimulationEngine engine, BotBuild to) => BotOrder.Refit(engine.Snapshot, engine.Snapshot.Bots[0].Id, to);

    [Test]
    public void AnOrderThatNamesALockedFitting_IsRefusedInThePlayersWords()
    {
        var engine = Engine();

        Assert.That(engine.PlanOrder(New(engine, Set(Fighting))).Refusal, Is.EqualTo("Pulse Gun Mk1 is closed until the story reaches it."));
        Assert.That(
            engine.PlanOrder(New(engine, Set(Mining).With("defense", Plate))).Refusal, Is.EqualTo("Armour Plate Mk1 is closed until the story reaches it."),
            "armour on a miner is a part of the fight all the same");
        Assert.That(
            engine.PlanOrder(RefitTo(engine, Set(Mining).With("defense", Plate))).Refusal, Is.EqualTo("Armour Plate Mk1 is closed until the story reaches it."));
    }

    /// <summary>
    /// The campaign opens with a fighter in the hangar before the story reaches fights, and a refit would let the player take its gun off for scrap
    /// and be a fighter short when it does.
    /// </summary>
    [Test]
    public void AFighterAboardBeforeFightsOpen_IsNotRefitted()
    {
        var (locked, open) = (WithAFighter(true), WithAFighter(false));
        OrderRequest Refit(SimulationEngine engine) => BotOrder.Refit(engine.Snapshot, engine.Snapshot.Bots[1].Id, Set(Mining));
        const string closed = "Pulse Gun Mk1 is closed until the story reaches it.";

        Assert.That(locked.PlanOrder(Refit(locked)).Refusal, Is.EqualTo(closed));
        var plan = open.PlanOrder(Refit(open));
        Assert.That(plan.Refusal, Is.Null, "fixture");
        Assert.That(Refusal(locked, new PlaceOrder(plan)), Is.EqualTo(closed), "a plan is a record anybody may write");

        locked.Execute(new RecordStoryFlag(Flag));
        Assert.That(locked.PlanOrder(Refit(locked)).Refusal, Is.Null);

        static SimulationEngine WithAFighter(bool storyLocks)
        {
            var engine = Engine(storyLocks);
            Roster.Put(engine.State, Shipped.Catalog, DefaultVessel.Hangar, Set(Fighting));
            return new SimulationEngine(Shipped.Catalog, engine.State);
        }
    }

    /// <summary>A plan is a record anybody may write, so placing one asks again.</summary>
    [Test]
    public void APlanMadeWhereNothingWaits_IsRefusedWhereItDoes()
    {
        var open = Engine(storyLocks: false);
        var locked = Engine();

        foreach (var request in new[] { New(open, Set(Fighting)), RefitTo(open, Set(Mining).With("defense", Plate)) })
        {
            var plan = open.PlanOrder(request);
            Assert.That(plan.Refusal, Is.Null, "fixture");
            Assert.That(Refusal(locked, new PlaceOrder(plan)), Does.EndWith("is closed until the story reaches it."));
        }

        Assert.That(locked.State.Orders.All, Is.Empty);
    }

    [Test]
    public void EveryCommandOverAFightersPrograms_IsRefused()
    {
        var engine = Engine();
        var rules = Shipped.Catalog.Program(Fighter)!.Rules;

        Assert.That(Refusal(engine, new AddProgram(ProgramFor.OfPurpose(Fighting), "Mine", rules)), Is.EqualTo(FightingIsClosed));
        Assert.That(Refusal(engine, new CloneProgram(Fighter, null)), Is.EqualTo(FightingIsClosed));
        Assert.That(Refusal(engine, new ChangeProgram(Fighter, rules)), Is.EqualTo(FightingIsClosed));
        Assert.That(Refusal(engine, new SetNewBotProgram(Fighting, Fighter)), Is.EqualTo(FightingIsClosed));
        Assert.That(Refusal(engine, new SetBotProgram(engine.Snapshot.Bots[0].Id, Fighter)), Is.EqualTo(FightingIsClosed));
        Assert.That(engine.State.Programs.Written, Is.Empty);
    }

    [Test]
    public void ALaunchToTheShipWreck_IsRefused() =>
        Assert.That(
            Refusal(Engine(), new LaunchExpedition(DefaultVessel.DockA, ShipWreck, new[] { new BotId(1) })),
            Is.EqualTo("Ship Wreck is closed until the story reaches it."));

    /// <summary>So that no screen has to remember the lock when it lists programs.</summary>
    [Test]
    public void ALockedProgram_IsNotOnTheSnapshot()
    {
        var engine = Engine();

        Assert.That(engine.Snapshot.Programs.Select(p => p.Id), Does.Contain(NearestRock).And.Not.Contain(Fighter));
        Assert.That(engine.Snapshot.NewBotPrograms.Keys, Is.EqualTo(new[] { Mining }));
    }

    [Test]
    public void TheFlag_OpensThemAllTogether()
    {
        var engine = Engine(found: true);
        Assert.That(engine.Execute(new RecordStoryFlag(Flag)), Is.InstanceOf<CommandAccepted>());

        Assert.That(engine.Snapshot.Programs.Select(p => p.Id), Does.Contain(Fighter));
        Assert.That(engine.Snapshot.NewBotPrograms.Keys, Does.Contain(Fighting));
        Assert.That(engine.PlanOrder(New(engine, Set(Fighting))).Refusal, Is.Null);
        Assert.That(engine.PlanOrder(RefitTo(engine, Set(Mining).With("defense", Plate))).Refusal, Is.Null);
        Assert.That(engine.Execute(new CloneProgram(Fighter, null)), Is.InstanceOf<CommandAccepted>());
        Assert.That(
            Refusal(engine, new LaunchExpedition(DefaultVessel.DockA, ShipWreck, new[] { new BotId(1) })),
            Is.Not.Null.And.Not.Contains("closed").And.Not.Contains("found"), "a miner is refused as one");
    }

    [Test]
    public void WithoutStoryLocks_AllOfItIsThereFromTheStart()
    {
        var engine = Engine(storyLocks: false);

        Assert.That(engine.Snapshot.Programs.Select(p => p.Id), Does.Contain(Fighter));
        Assert.That(engine.PlanOrder(New(engine, Set(Fighting))).Refusal, Is.Null);
    }
}
