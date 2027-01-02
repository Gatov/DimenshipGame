using Dimenship.Shell;
using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>The one size of a directive's glass.</summary>
public class BriefingGlassTests
{
    private const float Inset = 24;
    private const float Reach = 30;

    [TestCase(1920, 1080)]
    [TestCase(2560, 1440)]
    [TestCase(3840, 1080)]
    public void OnAWindowWithRoom_ItIsTheSameSize(float width, float height) =>
        Assert.That(BriefingGlass.Size((width, height), Inset, Reach), Is.EqualTo((BriefingGlass.MaxWidth, BriefingGlass.MaxWidth * 9 / 16)));

    [TestCase(1280, 720)]
    [TestCase(900, 1080)]
    [TestCase(1920, 500)]
    public void OnASmallerWindow_ItKeepsItsShape_AndStaysInside(float width, float height)
    {
        var (w, h) = BriefingGlass.Size((width, height), Inset, Reach);

        Assert.That(w / h, Is.EqualTo(16f / 9f).Within(0.01f));
        Assert.That(w, Is.LessThanOrEqualTo(width - (2 * Inset)));
        Assert.That(h, Is.LessThanOrEqualTo(height - (2 * Inset) - Reach));
    }

    [Test]
    public void AWindowWithNoRoom_GivesNoNegativeSize() =>
        Assert.That(BriefingGlass.Size((10, 10), Inset, Reach), Is.EqualTo((0f, 0f)));
}
