using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The orders that load and unload a pad, on the shipped vessel. The unload is run through
/// <c>Execute</c> as well as inspected, because an order the kernel refuses is no order.
/// </summary>
public class PadCargoTests
{
    private static StratumDefinition Rift => Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!;

    private static SimulationEngine PadAfterARiftTrip()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.BringBot(engine, DefaultVessel.DockAHold, DefaultVessel.ExtractionBot);
        engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift));
        engine.Advance(SimulationEngine.LaunchPreparationTicks + 2 * 60 + 360);
        return engine;
    }

    [Test]
    public void Load_OnAnEmptyPad_OrdersTheSitesBotToThePadsHold()
    {
        var engine = Shipped.Engine();

        var orders = PadCargo.Load(engine.Snapshot, Rift, DefaultVessel.DockAHold);

        Assert.That(orders, Is.EqualTo(new[]
        {
            new OrderGoal(new ItemAmount(DefaultVessel.ExtractionBot, 1_000), DefaultVessel.DockAHold),
        }));
    }

    [Test]
    public void Load_WithTheBotAlreadyFreeOnThePad_OrdersNothing()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.BringBot(engine, DefaultVessel.DockAHold, DefaultVessel.ExtractionBot);

        Assert.That(PadCargo.Shortfall(engine.Snapshot, Rift, DefaultVessel.DockAHold), Is.Empty);
        Assert.That(PadCargo.Load(engine.Snapshot, Rift, DefaultVessel.DockAHold), Is.Empty);
    }

    [Test]
    public void Load_AfterAnAcceptedLoad_OrdersNothingMore()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        foreach (var order in PadCargo.Load(engine.Snapshot, Rift, DefaultVessel.DockAHold))
        {
            Assert.That(engine.Execute(order), Is.InstanceOf<CommandAccepted>());
        }

        engine.Advance(1);

        Assert.That(engine.Free(DefaultVessel.DockAHold, DefaultVessel.ExtractionBot), Is.Zero, "the bot is still on its way");
        Assert.That(PadCargo.Load(engine.Snapshot, Rift, DefaultVessel.DockAHold), Is.Empty, "a second press must not order a second bot");
    }

    [Test]
    public void Shortfall_CountsOnlyFreeStock_SoABotHeldForAPlanIsStillShort()
    {
        var snapshot = Shipped.Engine().Snapshot;
        var held = snapshot with
        {
            Storages = snapshot.Storages
                .Select(s => s.Id != DefaultVessel.DockAHold
                    ? s
                    : s with
                    {
                        Items = s.Items
                            .Select(i => i.Id == DefaultVessel.ExtractionBot ? i with { Amount = 1_000, Held = 1_000 } : i)
                            .ToList(),
                    })
                .ToList(),
        };

        var shortfall = PadCargo.Shortfall(held, Rift, DefaultVessel.DockAHold);

        Assert.That(shortfall, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.ExtractionBot, 1_000) }));
    }

    [Test]
    public void Shortfall_SumsASitesRepeatedRequirements_AndOmitsWhatIsCovered()
    {
        var engine = Shipped.Engine();
        var site = Rift with
        {
            Requires = new[]
            {
                new ItemAmount(DefaultVessel.ExtractionBot, 1_000),
                new ItemAmount(DefaultVessel.ExtractionBot, 500),
                new ItemAmount(DefaultVessel.EvidenceBot, 0),
            },
        };

        var shortfall = PadCargo.Shortfall(engine.Snapshot, site, DefaultVessel.DockAHold);

        Assert.That(shortfall, Is.EqualTo(new[] { new ItemAmount(DefaultVessel.ExtractionBot, 1_500) }));
    }

    [Test]
    public void Unload_AfterTheRiftReturns_MovesTheMatterMix_AndKeepsTheBotForTheSite()
    {
        var engine = PadAfterARiftTrip();
        var before = engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix);

        var tasks = PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold, Rift);

        Assert.That(tasks, Has.Count.EqualTo(1));
        var task = tasks.Single();
        Assert.That(task.Executor, Is.EqualTo(DefaultVessel.DockAReturn));
        Assert.That(task.Script.Conditions, Is.Empty);
        Assert.That(
            task.Script.Action,
            Is.EqualTo(new Transfer(DefaultVessel.MatterMix, 80_000, DefaultVessel.DockAHold, DefaultVessel.ResourceStorage)));

        var result = engine.Execute(task);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        engine.Advance(200); // 80,000 down a line of 500 a tick, and the belt's length

        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix), Is.EqualTo(before + 80_000));
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.Zero);
        Assert.That(engine.Available(DefaultVessel.DockAHold, DefaultVessel.ExtractionBot), Is.EqualTo(1_000), "kept for the next trip");
    }

    [Test]
    public void Unload_AfterAnAcceptedUnload_QueuesNothingMore()
    {
        var engine = PadAfterARiftTrip();
        foreach (var task in PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold, Rift))
        {
            Assert.That(engine.Execute(task), Is.InstanceOf<CommandAccepted>());
        }

        engine.Advance(1);

        Assert.That(engine.Free(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.GreaterThan(0), "the belt has not loaded it all");
        Assert.That(
            PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold, Rift),
            Is.Empty,
            "a second press must not queue a second transfer of the same cargo");
    }

    [Test]
    public void Unload_WithNoSiteToKeepFor_MovesTheBotToo()
    {
        var engine = PadAfterARiftTrip();

        var tasks = PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold, null);

        Assert.That(
            tasks.Select(t => ((Transfer)t.Script.Action).Item),
            Is.EquivalentTo(new[] { DefaultVessel.MatterMix, DefaultVessel.ExtractionBot }));
    }

    [Test]
    public void Unload_WithNothingToMove_QueuesNothing()
    {
        var engine = Shipped.Engine();

        Assert.That(PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold, Rift), Is.Empty);
    }

    [Test]
    public void Unload_WithNoBuiltRouteHome_QueuesNothing()
    {
        var engine = PadAfterARiftTrip();
        var noRoutes = Shipped.DefaultVessel with
        {
            Routes = Shipped.DefaultVessel.Routes.Where(r => r.Id != DefaultVessel.DockAReturn).ToList(),
        };

        Assert.That(PadCargo.Unload(engine.Snapshot, noRoutes, DefaultVessel.DockAHold, Rift), Is.Empty);
    }
}
