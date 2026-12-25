using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>Who a launch could take from a hangar, as the launch screen and the replay tool read it.</summary>
public class HangarBotsTests
{
    [Test]
    public void TheFreeBotsOfAKind_AreTheOnesHome_InRosterOrder()
    {
        var engine = Crewed();
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        Assert.That(Free(engine), Is.EqualTo(new[] { new BotId(3), new BotId(4) }), "the first miner is away, and the Evidence Bot is no miner");
    }

    /// <summary>
    /// A launch takes free stock only, and stock does not say which bot a delivery took: the last ones of the roster are
    /// left out, so a view never offers more bots than the kernel would send.
    /// </summary>
    [Test]
    public void ABotSetAside_IsLeftOut()
    {
        var engine = Crewed();
        engine.State.Tasks.Add(new TaskInstance
        {
            Id = engine.State.Tasks.Mint(),
            Script = new TaskScript(new Transfer(DefaultVessel.ExtractionBot, 1_000, DefaultVessel.Hangar, DefaultVessel.DockAHold)),
            ExecutorId = new ExecutorId("anywhere"),
            Purpose = HaulPurpose.Delivery,
        });
        engine.Advance(1);

        Assert.That(Free(engine), Is.EqualTo(new[] { new BotId(1), new BotId(3) }));
    }

    [Test]
    public void WhoIsIn_IsEveryKind_AndNullForAStorageNoPadLaunchesFrom()
    {
        var engine = Crewed();
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        Assert.That(HangarBots.In(engine.Snapshot, DefaultVessel.Hangar)!.Select(b => b.Id), Is.EqualTo(new[] { new BotId(2), new BotId(3), new BotId(4) }));
        Assert.That(HangarBots.In(engine.Snapshot, DefaultVessel.DockAHold), Is.Null);
    }

    private static IEnumerable<BotId> Free(SimulationEngine engine) =>
        HangarBots.Free(engine.Snapshot, DefaultVessel.Hangar, DefaultVessel.ExtractionBot).Select(b => b.Id);

    /// <summary>Launch Pad 1 built, and a miner, an Evidence Bot and two miners in the hangar.</summary>
    private static SimulationEngine Crewed()
    {
        var state = Shipped.State();
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.ExtractionBot, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.EvidenceBot, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.ExtractionBot, 2);
        return new SimulationEngine(Shipped.Catalog, state);
    }
}
