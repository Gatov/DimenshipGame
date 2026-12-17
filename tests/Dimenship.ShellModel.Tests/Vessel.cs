using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A composer over a running engine on the shipped vessel, bound the way the shell binds it: the
/// driver's draft and adjust, and the shell's approve-then-commit. The tests drive the model the
/// way <c>OperationsFocus</c> does, one control at a time followed by a refresh against the
/// latest snapshot, so what passes here is what the view sees.
/// </summary>
internal sealed class Vessel
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content"))).Load();

    /// <summary>
    /// A new game of <paramref name="scenario"/>: the free-play vessel unless a test names another.
    /// </summary>
    public Vessel(string scenario = "default_vessel")
        : this(Content.Scenarios.Single(s => s.Id == scenario))
    {
    }

    /// <summary>
    /// A new game of <paramref name="opening"/>, which a test may have built itself.
    /// </summary>
    public Vessel(Scenario opening)
    {
        var catalog = Content.Catalog ?? throw new InvalidOperationException(string.Join("\n", Content.Errors));
        Engine = SimulationEngine.NewGame(catalog, opening);
        Model = Composer(catalog, opening);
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
    /// The unfinished vessel: Free play's layout with four slots opening as bare hull, Launch Pad 2
    /// among them, so a test can ask what the shell offers of a pad with no space yet.
    /// </summary>
    public static Scenario Unfinished => Content.Scenarios.Single(s => s.Id == "unfinished_vessel");

    public ComposerModel Model { get; }

    /// <summary>A fresh composer over the same engine, as a remount builds one.</summary>
    public ComposerModel Remount() => Composer(Content.Catalog!, Content.Scenarios.Single(s => s.Id == "default_vessel"));

    public int PlanCount => Engine.Snapshot.Plans.Count;

    /// <summary>
    /// Produce mode on Components: a three-step order on a new campaign. The first two produce
    /// targets, Hydrogen and Basic Metals, compose to no steps at all on a new campaign, so they
    /// cannot carry an edit.
    /// </summary>
    public void OrderComponents(ComposerModel model, long units = 1)
    {
        model.SetMode(build: false);
        model.SelectProduceTarget(model.ProduceTargets.ToList().FindIndex(t => t.Item.Value == "component"));
        model.SetQuantity(units);
        model.Refresh(Engine.Snapshot, freshCompose: true);
    }

    /// <summary>One simulated tick, then the refresh a snapshot delivery makes.</summary>
    public bool Tick(ComposerModel? model = null)
    {
        Engine.Advance(1);
        return (model ?? Model).Refresh(Engine.Snapshot);
    }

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
    /// The room programs' composer over the same engine (Task 10), bound as the shell will bind it in
    /// Task 11: plan with the engine's <c>PlanOrder</c>, place with <c>PlaceOrder</c>. Its produce list
    /// offers the recipes planning never picks by itself, which this composer can order.
    /// </summary>
    public OrderComposerModel OrderComposer() =>
        new(ComposerTargets.Build(Catalog, Scenario), ComposerTargets.Produce(Catalog, Scenario, item => item.Value, byRequest: true))
        {
            Planner = Engine.PlanOrder,
            Placer = plan => Engine.Execute(new PlaceOrder(plan)),
        };

    private ComposerModel Composer(ContentCatalog catalog, Scenario scenario) =>
        new(ComposerTargets.Build(catalog, scenario), ComposerTargets.Produce(catalog, scenario, item => item.Value))
        {
            Compose = (goal, destination, assembly) => PlanDraftEditor.Create(goal, Engine, destination, assembly),
            Adjust = (draft, edit) => PlanDraftEditor.Adjust(draft, Engine, edit),
            Approver = draft =>
            {
                var approval = PlanDraftEditor.Approve(draft, Engine);
                return approval is PlanApprovalCommitted { Plan: var plan }
                       && Engine.Execute(new CommitPlan(plan)) is CommandRefused refused
                    ? new PlanApprovalRefused(refused.Issues)
                    : approval;
            },
        };
}
