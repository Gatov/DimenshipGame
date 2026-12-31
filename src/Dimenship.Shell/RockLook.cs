namespace Dimenship.Shell;

/// <summary>
/// What a rock of a seeded field looks like (seeded rock field spec, Decision 10): how large it is drawn for what is left
/// of it, and which pebble it is and how it turns. The place is the trip's and the kilograms the run's; this has no say in
/// either.
/// <para>
/// The size goes by the cube root of the weight, as a rock's does, so one of eight times the weight is twice as wide and
/// not eight times: drawn by weight alone, the smallest of a field would be a dot beside the largest. It is a float and so
/// lives here, not beside the timeline in <c>Dimenship.ShellModel</c>.
/// </para>
/// </summary>
public static class RockLook
{
    /// <summary>How many pebbles there are to draw a rock as: <c>assets/missions/rocks/pebble_1.svg</c> to <c>pebble_5.svg</c>.</summary>
    public const int ShapeCount = 5;

    /// <summary>The radius, in scene units, of a rock with <see cref="UnitKilograms"/> left.</summary>
    private const float UnitRadius = 7f;

    private const float UnitKilograms = 533f;

    /// <summary>
    /// The radius a rock with <paramref name="milliUnits"/> left is drawn at, in scene units: the laser ends here and the
    /// dust starts here. 0 for a rock that is gone.
    /// </summary>
    public static float Radius(long milliUnits) =>
        milliUnits <= 0 ? 0f : UnitRadius * MathF.Cbrt(milliUnits / 1000f / UnitKilograms);

    /// <summary><see cref="Radius"/> in whole scene units, rounded up: how far a frame that holds the rock has to reach.</summary>
    public static int Reach(long milliUnits) => (int)MathF.Ceiling(Radius(milliUnits));

    /// <summary>
    /// The number rock <paramref name="rock"/> of the field grown from <paramref name="fieldSeed"/> turns by
    /// (<see cref="RockSpin"/>) and takes its shape from. A function of the seed and the number alone, so a replay's rocks
    /// are the trip's, and two trips' first rocks are not twins.
    /// </summary>
    public static int Index(ulong fieldSeed, int rock) =>
        (int)(BackdropSequence.Mix(fieldSeed + ((ulong)rock * BackdropSequence.Step)) & int.MaxValue);

    /// <summary>The pebble a rock of this <see cref="Index"/> is drawn as.</summary>
    public static string Shape(int index) => $"pebble_{(index % ShapeCount) + 1}";
}
