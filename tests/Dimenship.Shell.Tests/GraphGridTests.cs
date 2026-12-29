using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class GraphGridTests
{
    /// <summary>
    /// The shipped vessel's cells: a row of facilities, Resource Storage across five columns, a
    /// second row of facilities, and the Hangar across the same five.
    /// </summary>
    private static readonly GraphGrid Vessel = GraphGrid.For(new[]
    {
        (0, 0, 1), (1, 0, 1), (2, 0, 1), (4, 0, 1),
        (0, 1, 5),
        (0, 2, 1), (1, 2, 1), (2, 2, 1), (3, 2, 1), (4, 2, 1),
        (0, 3, 5),
    });

    [Test]
    public void AGridOfSingleCells_PlacesThemWhereGraphGeometryDoes()
    {
        var grid = GraphGrid.For(new[] { (0, 0, 1), (2, 3, 1) });

        Assert.That(grid.Rect(2, 3), Is.EqualTo(GraphGeometry.CellRect(2, 3)));
        Assert.That(grid.ContentSize, Is.EqualTo((756, 632)));
    }

    [Test]
    public void ContentSize_BoundsEveryCellFromTheOrigin()
    {
        var size = GraphGrid.For(new[] { (1, 1, 1), (2, 0, 1) }).ContentSize;

        Assert.That(
            size.W, Is.EqualTo(2 * GraphGeometry.StrideX + GraphGeometry.CellWidth),
            "the widest cell is column 2, and its whole card must fit");
        Assert.That(
            size.H, Is.EqualTo(GraphGeometry.CellHeight + GraphGeometry.GutterY + GraphGeometry.CellHeight),
            "the lowest cell is row 1");
    }

    [Test]
    public void ContentSize_OfNothing_IsNothing() =>
        Assert.That(GraphGrid.For(Array.Empty<(int, int, int)>()).ContentSize, Is.EqualTo((0, 0)));

    [Test]
    public void ASpanningCell_IsAsWideAsItsColumnsAndTheGuttersBetween() =>
        Assert.That(Vessel.Rect(0, 1, 5), Is.EqualTo((0, 168, 1292, 72)));

    [Test]
    public void ARowOfSpanningCellsOnly_IsShorter_AndTheRowsBelowMoveUp() =>
        Assert.That(Vessel.Rect(3, 2), Is.EqualTo((804, 280, 220, 128)));

    [Test]
    public void TheShippedVessel_IsNoWiderThanBefore_AndShorter() =>
        Assert.That(Vessel.ContentSize, Is.EqualTo((1292, 520)));

    [Test]
    public void ARowMixingSpansAndSingleCells_KeepsTheFullHeight()
    {
        var grid = GraphGrid.For(new[] { (0, 0, 3), (3, 0, 1) });

        Assert.That(grid.Rect(0, 0, 3).H, Is.EqualTo(GraphGeometry.CellHeight));
    }

    [Test]
    public void ARowBelowEveryCellGiven_HasTheFullHeight() =>
        Assert.That(Vessel.Rect(0, 5), Is.EqualTo((0, 520 + 40 + 128 + 40, 220, 128)));

    [Test]
    public void AnEmptyRowBetweenTwoOthers_HasTheFullHeight()
    {
        var grid = GraphGrid.For(new[] { (0, 0, 1), (0, 2, 1) });

        Assert.That(grid.Rect(0, 2), Is.EqualTo(GraphGeometry.CellRect(0, 2)));
    }
}
