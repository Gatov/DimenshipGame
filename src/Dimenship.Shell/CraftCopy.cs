namespace Dimenship.Shell;

/// <summary>
/// One copy of a craft that is not wholly at its site (World Rules §4.2): how strongly it is drawn and how far it has drifted
/// from its station, as pure functions of elapsed frame milliseconds, so the drift is tested without an engine and a card or
/// a feed under reduce motion, which stay at 0, show the copies apart and still.
/// <para>
/// Two copies are drawn of a craft at every site: drifting against each other they read as a thing in two places, where one faint
/// copy alone reads as a craft that is switched off.
/// </para>
/// </summary>
/// <param name="Strength">How strongly it is seen at most, as a share of the projection's own colour.</param>
/// <param name="Stray">How far it drifts from its station along x at most, in scene units; along y, two fifths of it. 0 stands still.</param>
/// <param name="Side">1 or −1: which side it drifts to, and which way its drive turns.</param>
/// <param name="Flicker">How much its strength wavers, as a share of it: from the full down to twice this under it.</param>
public readonly record struct CraftCopy(float Strength, float Stray, int Side, float Flicker)
{
    /// <summary>The nearer copy at a site the craft does not enter (evidence bot spec, Decision 7).</summary>
    public static CraftCopy CorridorNear { get; } = new(0.30f, 5f, 1, 0.18f);

    /// <summary>The farther copy at such a site.</summary>
    public static CraftCopy CorridorFar { get; } = new(0.17f, 5f, -1, 0.18f);

    /// <summary>
    /// The craft at an open site. It stands still, because the docks, the corner lights and the bots' flights are placed by it,
    /// and one that drifted would slide out from under them.
    /// </summary>
    public static CraftCopy Hull { get; } = new(0.62f, 0f, 1, 0.04f);

    /// <summary>What shows of the same craft where it is not, behind the hull.</summary>
    public static CraftCopy Echo { get; } = new(0.24f, 5f, -1, 0.18f);

    /// <summary>Where it has drifted to, in scene units from its station.</summary>
    public (float X, float Y) StrayAt(long ms) =>
        (Stray * Side * (float)(0.7 + (0.3 * Wave(ms, 5300, 0))), 0.4f * Stray * (float)Wave(ms, 3700, Side));

    /// <summary>How strongly it is seen, from 0 to <see cref="Strength"/>. Two waves of no common length, so it never beats like a lamp.</summary>
    public float StrengthAt(long ms) =>
        Strength * (float)(1 - Flicker + (Flicker * Wave(ms, 910, Side) * Wave(ms, 2300, 1)));

    private static double Wave(long ms, double period, double phase) => Math.Sin((Math.Tau * ms / period) + phase);
}
