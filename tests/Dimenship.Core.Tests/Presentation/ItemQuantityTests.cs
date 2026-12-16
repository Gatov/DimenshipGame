using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// <see cref="ItemQuantity"/>: a quantity written in its item's own unit. The table is the
/// contract, because every sentence the kernel and the shell write about an amount reads through
/// it, and a stray separator or a missing sign would reach all of them at once.
/// </summary>
public class ItemQuantityTests
{
    private static readonly ItemDefinition Weighed = new(new ItemId("ore"), "Ore", 1_000_000, ItemUnit.Kilogram);
    private static readonly ItemDefinition Counted = new(new ItemId("bot"), "Bot", 1_000_000, ItemUnit.Count);

    [TestCase(300_000L, "300 kg", "×300")]
    [TestCase(8_000_000L, "8,000 kg", "×8,000")]
    [TestCase(250L, "0.25 kg", "×0.25")]
    [TestCase(0L, "0 kg", "×0")]
    [TestCase(-300_000L, "-300 kg", "-×300")]
    [TestCase(12_500L, "12.5 kg", "×12.5")]
    public void Format_WritesTheItemsOwnUnit_WithoutTrailingZeros(long milli, string kilograms, string count)
    {
        Assert.That(ItemQuantity.Format(Weighed, milli), Is.EqualTo(kilograms));
        Assert.That(ItemQuantity.Format(Counted, milli), Is.EqualTo(count));
    }

    [TestCase(6_199_600L, "6,199 kg", "×6,199")]
    [TestCase(250L, "0.25 kg", "×0.25")]
    [TestCase(1_000L, "1 kg", "×1")]
    [TestCase(1_999L, "1 kg", "×1")]
    [TestCase(-6_199_600L, "-6,199 kg", "-×6,199")]
    public void Short_DropsTheFraction_OnceThereIsAWholeUnit(long milli, string kilograms, string count)
    {
        Assert.That(ItemQuantity.Short(Weighed, milli), Is.EqualTo(kilograms));
        Assert.That(ItemQuantity.Short(Counted, milli), Is.EqualTo(count));
    }

    [Test]
    public void Format_DoesNotChangeItsSeparators_UnderAnotherCulture()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.That(ItemQuantity.Format(Weighed, 8_000_500), Is.EqualTo("8,000.5 kg"));
            Assert.That(ItemQuantity.Short(Counted, 8_000_500), Is.EqualTo("×8,000"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Test]
    public void TheMostNegativeQuantity_DoesNotOverflow()
    {
        Assert.DoesNotThrow(() => ItemQuantity.Format(Weighed, long.MinValue));
        Assert.DoesNotThrow(() => ItemQuantity.Short(Weighed, long.MinValue));
    }
}
