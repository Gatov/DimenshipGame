using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class SvgSourceTests
{
    private static string Shipped() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "demo", "lawyer.svg"));

    [Test]
    public void AShippedDrawing_IsWellFormed()
    {
        Assert.That(SvgSource.IsWellFormed(Shipped()), Is.True);
    }

    [Test]
    public void TheSameDrawing_TruncatedPartWay_IsNotWellFormed()
    {
        var whole = Shipped();
        Assert.That(whole.Length, Is.GreaterThan(300), "the fixture must be cut, not merely copied");
        Assert.That(SvgSource.IsWellFormed(whole[..300]), Is.False);
    }

    [Test]
    public void AnEmptyString_AndNull_AreNotWellFormed()
    {
        Assert.That(SvgSource.IsWellFormed(""), Is.False);
        Assert.That(SvgSource.IsWellFormed("   "), Is.False);
        Assert.That(SvgSource.IsWellFormed(null), Is.False);
    }

    [Test]
    public void TextWithADtd_IsRefused_NeverResolved()
    {
        const string withDtd =
            "<?xml version=\"1.0\"?><!DOCTYPE svg [<!ENTITY e \"x\">]><svg xmlns=\"http://www.w3.org/2000/svg\"><text>&e;</text></svg>";
        Assert.That(SvgSource.IsWellFormed(withDtd), Is.False);
    }

    [Test]
    public void AWellFormedDrawingOutsideTheTraceableSubset_IsStillWellFormed()
    {
        const string text = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 10 10\"><text x=\"1\" y=\"2\">hi</text></svg>";
        Assert.That(SvgStrokes.Parse(text).Drawing, Is.Null, "the fixture is outside the subset");
        Assert.That(SvgSource.IsWellFormed(text), Is.True);
    }

    [Test]
    public void ADocumentWithNoRootElement_IsNotWellFormed()
    {
        Assert.That(SvgSource.IsWellFormed("<?xml version=\"1.0\"?><!-- only a comment -->"), Is.False);
    }
}
