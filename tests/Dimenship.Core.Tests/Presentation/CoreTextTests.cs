using Dimenship.Core.Presentation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>Micro-cores as text: every form rounds down, so none says there is room, or a saving, that is not there.</summary>
public class CoreTextTests
{
    [TestCase(0, "0.0")]
    [TestCase(5_000, "5.0")]
    [TestCase(12_449, "12.4")]
    [TestCase(3_999, "3.9")]
    [TestCase(1_234_560, "1234.5")]
    public void AReading_HasOneDecimal(long amount, string text) => Assert.That(CoreText.Reading(amount), Is.EqualTo(text));

    [TestCase(0, "0.00")]
    [TestCase(250, "0.25")]
    [TestCase(50, "0.05")]
    [TestCase(5_259, "5.25")]
    public void AFineReading_HasTwo_SoThatOneStepShows(long amount, string text) => Assert.That(CoreText.Fine(amount), Is.EqualTo(text));

    [TestCase(23_000, "23")]
    [TestCase(4_500, "4.5")]
    [TestCase(4_050, "4")]
    [TestCase(0, "0")]
    public void AFigure_DropsAZero(long amount, string text) => Assert.That(CoreText.Figure(amount), Is.EqualTo(text));
}
