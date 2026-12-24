namespace Dimenship.Shell;

/// <summary>
/// The gas a miner's small thrusters let go as it turns (seeded rock field spec, Decision 10): two jets, off opposite
/// corners, over each of a flight's three turns. Without them a miner swings about on nothing, and the flip in the middle
/// of a flight reads as a fault in the drawing.
/// <para>
/// A function of the way through the turn, as the turn itself is, so a paused flip holds its gas. It answers in the
/// miner's own frame (nose along +x, its centre at the origin, a side of <see cref="MissionGlyphs.MinerSide"/>), and the
/// stage turns the specks with the miner.
/// </para>
/// </summary>
public static class ThrusterPuffs
{
    private const int PerJet = 5;

    /// <summary>How many specks the two jets have between them, the nose's first.</summary>
    public const int Count = 2 * PerJet;

    /// <summary>
    /// Speck <paramref name="index"/> at <paramref name="permille"/> of a turn; null while the miner is not
    /// <paramref name="turning"/>. The caller says whether it is, because the stages of a flight are the kernel's
    /// (<c>Dimenship.Core</c>'s <c>FlightStage</c>), which this project does not reference: of the five, the turns out, over
    /// and in puff, and the burn and the brake have the main engine's plume.
    /// </summary>
    public static Speck? At(bool turning, int permille, int index)
    {
        if (!turning)
        {
            return null;
        }

        var through = Math.Clamp(permille, 0, 1000) / 1000f;
        var nth = index % PerJet;
        var (x, y, side) = index < PerJet ? (8f, -7f, -1f) : (-6f, 7f, 1f);
        return new Speck(
            x + ((Speck.Scatter(nth, index / PerJet, 7) - 0.5f) * 3f),
            y + (side * (2f + nth + (nth * 1.8f * through))),
            0.7f + (nth * 0.25f),
            MathF.Sin(through * MathF.PI) * 0.4f * (1f - (nth / 6f)));
    }
}
