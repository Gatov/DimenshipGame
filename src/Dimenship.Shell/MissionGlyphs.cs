namespace Dimenship.Shell;

/// <summary>
/// The authored size of each mission glyph, in scene units: the side of the square its SVG is drawn
/// on, which is also the square the stage stands it in. Written once here because the stage sizes
/// its actors by it and the glyph tests hold every shipped file to it; two copies drifted would
/// stretch a drawing soft or stand it off its place.
/// <para>
/// The craft is the largest, because it carries the bots. The Rift's miner is about a fifth of it
/// (<c>2026-12-14-rift-mining-animation-design.md</c>, Decision 1): drawn at a walker's 64 units
/// it was half the craft that holds it in a cradle. The corridor's walker and its patrol keep 64,
/// because they work at human scale beside a craft that has landed. The craft is two drawings on one
/// square, its hull (<c>craft</c>) and its drive (<c>craft_drive</c>), so the drive can turn.
/// </para>
/// </summary>
public static class MissionGlyphs
{
    /// <summary>The craft's side: twice a walker's, because it carries them.</summary>
    public const int CraftSide = 128;

    /// <summary>The Rift's miner: a silhouette about a fifth of the craft.</summary>
    public const int MinerSide = 24;

    /// <summary>The corridor's walker and its patrol.</summary>
    public const int WalkerSide = 64;

    /// <summary>
    /// The craft's six shift emitters, the centres of the circles on its corners in <c>craft.svg</c>,
    /// in its own units, clockwise from the top: where the stage lights them one after another while
    /// the craft holds station (rift mining animation spec, Decision 8). A test holds each to a
    /// circle in the drawing, so moving an emitter there without moving it here fails the build.
    /// </summary>
    public static IReadOnlyList<(float X, float Y)> CraftEmitters { get; } = new[]
    {
        (64f, 6.85f), (113.49f, 35.43f), (113.49f, 92.57f), (64f, 121.15f), (14.51f, 92.57f), (14.51f, 35.42f),
    };

    /// <summary>The emitters' radius in <c>craft.svg</c>, in its own units.</summary>
    public const float CraftEmitterRadius = 3.15f;

    /// <summary>The side of the glyph called <paramref name="name"/>; any glyph not named here is a walker.</summary>
    public static int Side(string name) => name switch
    {
        "craft" or "craft_drive" => CraftSide,
        "miner" => MinerSide,
        _ => WalkerSide,
    };
}
