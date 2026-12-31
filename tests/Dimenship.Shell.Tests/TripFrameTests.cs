using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>The window a trip is seen in: it holds what it is asked to, clear of the strips, and widens for a flier near its edge.</summary>
public class TripFrameTests
{
    private static readonly (int Width, int Height) Canvas = (1600, 300);
    private static readonly FrameShape Demo = new(1395, 380, 100, 100), Console = new(957, 185, 100, 100), Card = new(180, 180, 110, 170), Tall = new(300, 900, 100, 100);
    private static readonly FrameBox Station = new(62, 62, 238, 238);

    private static IEnumerable<FrameShape> Shapes => new[] { Demo, Console, Card, Tall };

    private static bool Holds(FrameBox outer, FrameBox inner) =>
        outer.Left <= inner.Left && outer.Top <= inner.Top && outer.Right >= inner.Right && outer.Bottom >= inner.Bottom;

    [Test]
    public void TheStation_IsHeldWithNoRoomToSpare_AtTheDrawingsLeftEdge()
    {
        var window = TripFrame.Holding(Station, Demo, Canvas);

        Assert.That(window.Height, Is.InRange(220, 222));
        Assert.That(window.X, Is.Zero);
        Assert.That(Holds(TripFrame.Clear(window, Demo), Station));
    }

    [Test]
    public void WhatIsHeld_IsInTheClearPart_InEveryShape([ValueSource(nameof(Shapes))] FrameShape shape)
    {
        foreach (var held in new[]
                 {
                     Station, new FrameBox(-40, -30, 90, 60), new FrameBox(1500, 250, 1650, 340), new FrameBox(0, 0, 1600, 300),
                     new FrameBox(700, 149, 701, 150), new FrameBox(62, -60, 600, 361), new FrameBox(1203, 17, 1599, 299),
                 })
        {
            var window = TripFrame.Holding(held, shape, Canvas);

            Assert.That(Holds(TripFrame.Clear(window, shape), held), $"{held} in {window}");
            Assert.That(window.Width, Is.EqualTo((double)window.Height * shape.Width / shape.Height).Within(1), "the view's own shape");
        }
    }

    [Test]
    public void AWindowWiderThanTheDrawing_KeepsTheDrawingsLeftEdge()
    {
        var window = TripFrame.Holding(new FrameBox(62, -60, 600, 360), Console, Canvas);

        Assert.That(window.X, Is.Zero);
        Assert.That(window.Width, Is.GreaterThan(1600));
    }

    [Test]
    public void WhatStandsPastTheLeftEdge_IsHeldAllTheSame()
    {
        Assert.That(TripFrame.Holding(new FrameBox(-100, 60, 240, 240), Demo, Canvas).X, Is.EqualTo(-100));
        Assert.That(TripFrame.Holding(new FrameBox(-100, -60, 600, 360), Console, Canvas).X, Is.EqualTo(-100));
    }

    [Test]
    public void ACard_ReachesPastTheTopAndBottomOfTheDrawing()
    {
        var window = TripFrame.Holding(new FrameBox(62, 62, 564, 238), Card, Canvas);

        Assert.That(window.Y, Is.Negative);
        Assert.That(window.Y + window.Height, Is.GreaterThan(300));
    }

    [Test]
    public void AFlierWellInside_ChangesNothing()
    {
        var window = TripFrame.Holding(Station, Demo, Canvas);

        Assert.That(TripFrame.Widened(window, new[] { (150, 150), (500, 100) }, Demo, Canvas, 2 * window.Height), Is.EqualTo(window));
        Assert.That(TripFrame.Widened(window, Array.Empty<(int, int)>(), Demo, Canvas, 2 * window.Height), Is.EqualTo(window));
    }

    [Test]
    public void AFlierNearAnEdge_IsHeldFortyFourUnitsIn_AndNothingIsLost([ValueSource(nameof(Shapes))] FrameShape shape)
    {
        var window = TripFrame.Holding(new FrameBox(500, 80, 700, 220), shape, Canvas);
        var clear = TripFrame.Clear(window, shape);
        var (middleX, middleY) = ((clear.Left + clear.Right) / 2, (clear.Top + clear.Bottom) / 2);

        foreach (var flier in new[] { (clear.Left + 5, middleY), (clear.Right - 5, middleY), (middleX, clear.Top + 5), (middleX, clear.Bottom - 5) })
        {
            var wider = TripFrame.Clear(TripFrame.Widened(window, new[] { flier }, shape, Canvas, 10 * window.Height), shape);

            Assert.That(Holds(wider, FrameBox.About(flier, 44)), $"{flier}");
            Assert.That(Holds(wider, clear), $"{flier}: what was held still is");
        }
    }

    [Test]
    public void AFlierPastTheLimit_IsLetGo_AndTheNextIsStillHeld()
    {
        var window = TripFrame.Holding(Station, Demo, Canvas);
        var near = (150, TripFrame.Clear(window, Demo).Top + 5);
        var most = TripFrame.MostTimes * window.Height;

        Assert.That(TripFrame.Widened(window, new[] { (5000, 150) }, Demo, Canvas, most), Is.EqualTo(window));

        var wider = TripFrame.Widened(window, new[] { (5000, 150), near }, Demo, Canvas, most);
        Assert.That(wider.Height, Is.GreaterThan(window.Height).And.LessThanOrEqualTo(most));
        Assert.That(Holds(TripFrame.Clear(wider, Demo), FrameBox.About(near, 44)));
    }

    [TestCase(0, 185)]
    [TestCase(957, 0)]
    [TestCase(0, 0)]
    public void AViewWithNoSize_IsTheWholeDrawing(int width, int height)
    {
        var shape = new FrameShape(width, height, 100, 100);

        Assert.That(TripFrame.Holding(Station, shape, Canvas), Is.EqualTo((0, 0, 1600, 300)));
        Assert.That(TripFrame.Widened((0, 0, 1600, 300), new[] { (5000, 5000) }, shape, Canvas, 100_000), Is.EqualTo((0, 0, 1600, 300)));
    }

    /// <summary>The picture would lurch as the drawing's right edge came into it.</summary>
    [Test]
    public void GrowingPastTheDrawingsWidth_NeverMovesTheWindowSideways()
    {
        for (var h = 100; h <= 200; h++)
        {
            Assert.That(TripFrame.Holding(new FrameBox(62, 150 - h, 600, 150 + h), Console, Canvas).X, Is.Zero, $"{h}");
        }
    }
}
