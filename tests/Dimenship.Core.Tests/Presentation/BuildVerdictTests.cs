using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// A build quote boiled down to the one word an unbuilt card has room for (issue #80, UX-07): refused, short of an
/// item nobody is making, or ready. Quotes are written by hand, because the verdict reads nothing but the quote.
/// </summary>
public class BuildVerdictTests
{
    private static BuildQuote Quote(params Ingredient[] takes) =>
        new(DefaultVessel.FactoryB, DefaultVessel.FactoryConstructionUnit, DefaultVessel.FactoryA, takes, EstimatedTicks: 0);

    [Test]
    public void ARefusedQuote_IsRefused_EvenWhenItIsAlsoShort()
    {
        var quote = Quote(new Ingredient(DefaultVessel.Component, 2_000, 0, false)) with { Refusal = "No room can make it." };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Refused, null)));
    }

    [Test]
    public void AQuoteLackingWhatNobodyMakes_NamesTheFirstSuchItem()
    {
        var quote = Quote(
            new Ingredient(DefaultVessel.BasicMetals, 800_000, 0, true),
            new Ingredient(DefaultVessel.Component, 2_000, 1_000, false),
            new Ingredient(DefaultVessel.TechnicalMaterials, 35_000, 0, false));

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Short, DefaultVessel.Component)));
    }

    [Test]
    public void AQuoteWhoseLacksAreBeingMade_IsReady()
    {
        var quote = Quote(
            new Ingredient(DefaultVessel.BasicMetals, 800_000, 0, true),
            new Ingredient(DefaultVessel.Component, 2_000, 2_000, false));

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Ready, null)));
    }

    [Test]
    public void AQuoteWithOnlyNotes_IsReady()
    {
        var quote = Quote() with { Notes = new[] { "WILL OVERFILL STORAGE" } };

        Assert.That(BuildVerdict.Of(quote), Is.EqualTo(new BuildVerdict(BuildVerdictKind.Ready, null)));
    }
}
