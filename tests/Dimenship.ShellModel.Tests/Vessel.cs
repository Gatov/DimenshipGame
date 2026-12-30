using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A running engine on the shipped vessel, and the inspector's MAKE form over it bound the way the shell
/// binds it (<see cref="MakeHere"/>). The tests drive the model the way the inspector
/// does, one control at a time followed by a refresh against the latest snapshot, so what passes here
/// is what the view sees.
/// </summary>
internal sealed class Vessel
{
    /// <summary>
    /// A new game of the default vessel, as Sandbox opens it: Reactor Beta, two factories and Launch
    /// Pad 2 are bare hull.
    /// </summary>
    public Vessel()
        : this(Scenario)
    {
    }

    /// <summary>
    /// A new game of <paramref name="opening"/>, which a test may have built itself.
    /// </summary>
    public Vessel(Scenario opening)
    {
        Engine = SimulationEngine.NewGame(Catalog, opening);
    }

    public SimulationEngine Engine { get; }

    /// <summary>The shipped catalog, for the orders a pad's panel drafts from it (a site, a facility).</summary>
    public static ContentCatalog Catalog => Shipped.Catalog;

    /// <summary>The shipped vessel's scenario, for the unload's route and the pad's slot.</summary>
    public static Scenario Scenario => Shipped.DefaultVessel;

    /// <summary>
    /// Campaign's scenario: the shipped vessel with the story's locks on, so the Native Strata
    /// a day behind waits for the lawyer's request. The demo's playthrough and checkpoints run on it,
    /// because Campaign is the demo.
    /// </summary>
    public static Scenario Campaign => Shipped.Scenarios.Single(s => s.Id == "campaign");

    /// <summary>
    /// The default vessel with every slot's space ready (<see cref="Core.Content.Scenario.WithReadyHull"/>),
    /// for a test about a second pad or a second room of a kind.
    /// </summary>
    public static Scenario ReadyHull => Shipped.ReadyHull;

    /// <summary>Every order the book keeps, finished or not.</summary>
    public int OrderCount => Engine.Snapshot.Orders.Count;

    /// <summary>One simulated tick.</summary>
    public void Tick() => Engine.Advance(1);

    /// <summary>A slot commissions: it is built from the next snapshot on.</summary>
    public void Commission(ExecutorId slot) =>
        Engine.State.Vessel.Facilities.Single(f => f.Id == slot).Built = true;

    /// <summary>The hangar both Launch Pads crew from, the one place a launch takes a bot.</summary>
    public static readonly StorageId Hangar = DefaultVessel.Hangar;

    /// <summary>
    /// Puts one whole <paramref name="bot"/> in the hangar, written into state as a test seeds a
    /// crew rather than assembled, which takes hundreds of ticks and proves nothing a launch test
    /// needs. The hangar is where a launch takes its bot from (launch holoscreen spec Decision 7):
    /// a bot seeded anywhere else is one no pad can send, and a pad's hold refuses it. It is fitted as the demo builds one
    /// on this frame: a hauler to mine and a surveyor to gather evidence.
    /// </summary>
    public void PutInHangar(ItemId bot) => PutInHangar(Shipped.BasicSet(bot));

    /// <summary>The same with these fittings, for a test in which the frame does not say what the bot is for.</summary>
    public void PutInHangar(BotBuild build) => Roster.Put(Engine.State, Catalog, Hangar, build);

    /// <summary>The frame with nothing fitted.</summary>
    public static BotBuild Bare(ItemId frame) => BotBuilds.Empty(Catalog, frame);

    /// <summary>ASSEMBLE's order for one more bot of the set the demo flies on this frame, planned against the vessel as it stands.</summary>
    public static OrderPlan PlanABot(SimulationEngine engine, ItemId frame) =>
        engine.PlanOrder(BotOrder.New(engine.Snapshot, new BotDesign(Shipped.BasicSet(frame), null)));

    /// <summary>Adds goods to a storage, written into state. A bot goes to <see cref="PutInHangar(ItemId)"/>, or no launch could say which one flies.</summary>
    public void Put(StorageId storage, ItemId item, long amount) => Stocks.Add(Engine.State, storage, item, amount);

    /// <summary>
    /// Sends an evidence bot to the corridor from a pad built directly, with a bot put in the
    /// hangar unless one is already there, as a presenter's first launch would be once the bot
    /// exists. The two files that fly trips share it, so a trip is launched one way and a clock and
    /// a director read the same craft.
    /// </summary>
    public void LaunchToTheDayBehind()
    {
        Commission(DefaultVessel.DockA);
        if (Engine.Available(Hangar, DefaultVessel.Surveyor) < 1_000)
            PutInHangar(DefaultVessel.Surveyor);

        Launches.Send(Engine, DefaultVessel.DockA, DefaultVessel.NativeDayBehind);
    }

    /// <summary>
    /// The inspector's MAKE form over the same engine, bound as the shell binds it: plan with the engine's
    /// <c>PlanOrder</c>, place with <c>PlaceOrder</c>, unless a test answers for either.
    /// </summary>
    public MakeHereModel MakeHere(Func<OrderRequest, OrderPlan>? planner = null, Func<OrderPlan, CommandResult>? placer = null) =>
        new((snapshot, machine) => MakeTargets.For(Catalog, snapshot, machine),
            planner ?? Engine.PlanOrder,
            placer ?? (plan => Engine.Execute(new PlaceOrder(plan))));
}
