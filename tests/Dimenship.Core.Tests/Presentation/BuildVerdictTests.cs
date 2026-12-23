using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// A build quote boiled down to the one word an unbuilt card has room for (issue #80, UX-07): refused, short of an
/// item, waiting on mining, or ready. Quotes are written by hand, because the verdict reads nothing but the quote.
/// </summary>
public class BuildVerdictTests
{
    private static BuildQuote Quote(params ItemAmount[] shortages) =>
        new(DefaultVessel.FactoryB, DefaultVessel.FactoryConstructionUnit, DefaultVessel.FactoryA,
            Array.Empty<ItemAmount>(), shortages, EstimatedTicks: 0);

    [Test]
    public void ARefusedQuote_IsRefused_EvenWhenItIsAlsoShort()
    {
        var quote = Quote(new ItemAmount(DefaultVessel.Component, 2_000)) with { Refusal = "No room can make it." };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Refused, null)));
    }

    [Test]
    public void AQuoteShortOfItems_NamesTheFirstShortage()
    {
        var quote = Quote(new ItemAmount(DefaultVessel.Component, 2_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 35_000));

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Short, DefaultVessel.Component)));
    }

    [TestCase(RawSource.MineOnly)]
    [TestCase(RawSource.MineOrWait)]
    public void AQuoteWhoseRawNeedsMining_NamesIt(RawSource source)
    {
        var quote = Quote() with { Raws = new[] { new RawNeed(DefaultVessel.MatterMix, 250_000, 0, source) } };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.NeedsMining, DefaultVessel.MatterMix)));
    }

    [Test]
    public void AQuoteShortOfItems_SaysShort_BeforeMining()
    {
        var quote = Quote(new ItemAmount(DefaultVessel.Component, 2_000))
            with { Raws = new[] { new RawNeed(DefaultVessel.MatterMix, 250_000, 0, RawSource.MineOnly) } };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Short, DefaultVessel.Component)));
    }

    [Test]
    public void AQuoteWhoseRawsTheReactorsMake_IsReady()
    {
        var quote = Quote() with
        {
            Raws = new[]
            {
                new RawNeed(DefaultVessel.BasicMetals, 800_000, 0, RawSource.Reactors),
                new RawNeed(DefaultVessel.Hydrogen, 1, 1, RawSource.InStorage),
            },
        };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Ready, null)));
    }

    [Test]
    public void AQuoteWithOnlyNotes_IsReady()
    {
        var quote = Quote() with { Notes = new[] { "WILL OVERFILL STORAGE" } };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Ready, null)));
    }
}
