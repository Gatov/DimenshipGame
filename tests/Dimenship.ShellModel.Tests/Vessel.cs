using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A running engine on the shipped vessel, and the Operations composer over it bound the way the shell
/// binds it (<see cref="OrderComposer"/>). The tests drive the model the way <c>OperationsFocus</c>
/// does, one control at a time followed by a refresh against the latest snapshot, so what passes here
/// is what the view sees.
/// </summary>
internal sealed class Vessel
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content"))).Load();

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
        var catalog = Content.Catalog ?? throw new InvalidOperationException(string.Join("\n", Content.Errors));
        Engine = SimulationEngine.NewGame(catalog, opening);
    }

    public SimulationEngine Engine { get; }

    /// <summary>The shipped catalog, for the orders a pad's panel drafts from it (a site, a facility).</summary>
    public static ContentCatalog Catalog => Content.Catalog!;

    /// <summary>The shipped vessel's scenario, for the unload's route and the pad's slot.</summary>
    public static Scenario Scenario => Content.Scenarios.Single(s => s.Id == "default_vessel");

    /// <summary>
    /// Campaign's scenario: the shipped vessel with the story's locks on, so the Native Strata
    /// a day behind waits for the lawyer's request. The demo's playthrough and checkpoints run on it,
    /// because Campaign is the demo.
    /// </summary>
    public static Scenario Campaign => Content.Scenarios.Single(s => s.Id == "campaign");

    /// <summary>
    /// The default vessel with every slot's space ready (<see cref="Core.Content.Scenario.WithReadyHull"/>),
    /// for a test about a second pad or a second room of a kind.
    /// </summary>
    public static Scenario ReadyHull => Scenario.WithReadyHull();

    /// <summary>Every order the book keeps, finished or not.</summary>
    public int OrderCount => Engine.Snapshot.Orders.Count;

    /// <summary>One simulated tick.</summary>
    public void Tick() => Engine.Advance(1);

    /// <summary>A slot commissions: it is built from the next snapshot on.</summary>
    public void Commission(ExecutorId slot) =>
        Engine.State.Vessel.Facilities.Single(f => f.Id == slot).Built = true;

    /// <summary>The hangar both Launch Pads crew from, the one place a launch takes a bot.</summary>
    public static readonly StorageId Hangar = new("hangar");

    /// <summary>
    /// Puts one whole <paramref name="bot"/> in the hangar, written into state as a test seeds a
    /// crew rather than assembled, which takes hundreds of ticks and proves nothing a launch test
    /// needs. The hangar is where a launch takes its bot from (launch holoscreen spec Decision 7):
    /// a bot seeded anywhere else is one no pad can send, and a pad's hold refuses it.
    /// </summary>
    public void PutInHangar(ItemId bot)
    {
        var hangar = Engine.State.Vessel.Storages.Single(s => s.Id == Hangar);
        var at = hangar.Stock.FindIndex(i => i.Item == bot);
        if (at < 0)
            hangar.Stock.Add(new StoredItem(bot, 1_000));
        else
            hangar.Stock[at] = hangar.Stock[at] with { Amount = hangar.Stock[at].Amount + 1_000 };
    }

    /// <summary>
    /// Sends an evidence bot to the corridor from a pad built directly, with a bot put in the
    /// hangar unless one is already there, as a presenter's first launch would be once the bot
    /// exists. The two files that fly trips share it, so a trip is launched one way and a clock and
    /// a director read the same craft.
    /// </summary>
    public void LaunchToTheDayBehind()
    {
        var pad = new ExecutorId("dock_a");
        var evidenceBot = new ItemId("evidence_bot");

        Commission(pad);
        if (Engine.Available(Hangar, evidenceBot) < 1_000)
            PutInHangar(evidenceBot);

        var result = Engine.Execute(new LaunchExpedition(pad, new StratumId("native_day_behind")));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    /// <summary>
    /// The Operations composer over the same engine, bound as the shell binds it: plan with the
    /// engine's <c>PlanOrder</c>, place with <c>PlaceOrder</c>. A new one is what a remount builds.
    /// </summary>
    public OrderComposerModel OrderComposer() =>
        new(ComposerTargets.Build(Catalog, Scenario), ComposerTargets.Produce(Catalog, Scenario, item => item.Value))
        {
            Planner = Engine.PlanOrder,
            Placer = plan => Engine.Execute(new PlaceOrder(plan)),
        };

    /// <summary>
    /// The inspector's MAKE form over the same engine, bound as the shell binds it: plan with the engine's
    /// <c>PlanOrder</c>, place with <c>PlaceOrder</c>.
    /// </summary>
    public MakeHereModel MakeHere() =>
        new(kind => MakeTargets.For(Catalog, Scenario, kind, item => item.Value))
        {
            Planner = Engine.PlanOrder,
            Placer = plan => Engine.Execute(new PlaceOrder(plan)),
        };
}
