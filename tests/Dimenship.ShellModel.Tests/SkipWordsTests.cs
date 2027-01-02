using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class SkipWordsTests
{
    private static WaitCount Waiting(int crafts = 0, int orders = 0, bool scan = false, int unloads = 0, int hauls = 0) =>
        new(crafts, orders, scan, unloads, hauls);

    [Test]
    public void TheWaits_AreOneLine_OrdersFirst()
    {
        Assert.That(SkipWords.Waits(Waiting(crafts: 1, orders: 2, scan: true), storyPending: false),
            Is.EqualTo("2 ORDERS · 1 CRAFT AWAY · SCAN"));
    }

    [Test]
    public void OneOfAKind_IsSaidInTheSingular()
    {
        Assert.That(SkipWords.Waits(Waiting(orders: 1), storyPending: false), Is.EqualTo("1 ORDER"));
        Assert.That(SkipWords.Waits(Waiting(hauls: 1), storyPending: false), Is.EqualTo("1 HAUL"));
        Assert.That(SkipWords.Waits(Waiting(hauls: 3), storyPending: false), Is.EqualTo("3 HAULS"));
    }

    /// <summary>Craft is its own plural, so two of them are not two crafts.</summary>
    [Test]
    public void TwoCraftAway_AreStillCraft()
    {
        Assert.That(SkipWords.Waits(Waiting(crafts: 2), storyPending: false), Is.EqualTo("2 CRAFT AWAY"));
    }

    /// <summary>
    /// A pad unloads one haul an item, so their number is how many kinds of thing the craft brought and nothing the player
    /// counts: the line says that a pad unloads and not how many hauls that is.
    /// </summary>
    [Test]
    public void APadsUnloading_IsSaidOnce_HoweverManyItemsItHauls()
    {
        Assert.That(SkipWords.Waits(Waiting(unloads: 3), storyPending: false), Is.EqualTo("UNLOADING"));
    }

    [Test]
    public void TheStorysReply_IsNamedLast()
    {
        Assert.That(SkipWords.Waits(Waiting(orders: 1), storyPending: true), Is.EqualTo("1 ORDER · A REPLY"));
        Assert.That(SkipWords.Waits(default, storyPending: true), Is.EqualTo("A REPLY"));
    }

    [Test]
    public void EveryKindAtOnce_ReadsInOneOrder()
    {
        Assert.That(SkipWords.Waits(Waiting(crafts: 1, orders: 1, scan: true, unloads: 2, hauls: 2), storyPending: true),
            Is.EqualTo("1 ORDER · 1 CRAFT AWAY · SCAN · UNLOADING · 2 HAULS · A REPLY"));
    }

    [Test]
    public void NothingUnderWay_IsNoLine()
    {
        Assert.That(SkipWords.Waits(default, storyPending: false), Is.Empty);
    }

    /// <summary>The question promises an hour at most, which is the cap's to keep: a retuned cap needs another sentence.</summary>
    [Test]
    public void TheSentence_PromisesWhatTheCapIs()
    {
        Assert.That(FastForward.Cap, Is.EqualTo(Units.TicksPerHour));
        Assert.That(SkipWords.Sentence, Does.Contain("an hour at most"));
    }

    /// <summary>The line names what the button is lit by, so a lit button never opens a question with nothing in it.</summary>
    [Test]
    public void WhateverLightsTheButton_IsNamed()
    {
        var engine = new Vessel().Engine;
        var plan = engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(new ItemAmount(new ItemId("component"), 2_000)));
        Assert.That(engine.Execute(new PlaceOrder(plan)), Is.InstanceOf<CommandAccepted>());

        var count = FastForward.Count(engine.Snapshot);

        Assert.That(count.Any, Is.True);
        Assert.That(SkipWords.Waits(count, storyPending: false), Is.EqualTo("1 ORDER"));
    }
}
