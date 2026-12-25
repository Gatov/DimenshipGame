using Dimenship.Core.Simulation;

namespace Dimenship.Ui;

/// <summary>
/// The frame of a bot's build, in the words the launch holoscreen shows under its name, and the drawing its picture
/// is cut from (launch holoscreen spec, Decision 3).
/// <para>
/// Kept here and not read off the loadout presets, which draw the same two bots: Robotics is a frozen mock (#109), and
/// a template renamed or recut in it would have changed or emptied a real launch's pictures. It moves to content when
/// robots are designed and a bot's frame is a fact the catalog can answer.
/// </para>
/// </summary>
/// <param name="Frame">The frame's name.</param>
/// <param name="Art">The frame's line art, a <c>res://</c> path <see cref="LineArtThumb"/> draws.</param>
public sealed record BotPicture(string Frame, string Art)
{
    private const string Frames = "res://assets/loadouts/frames/";

    private static readonly BotPicture Hauler = new("Hauler Frame", Frames + "hauler_frame.svg");
    private static readonly BotPicture Surveyor = new("Surveyor Frame", Frames + "surveyor_frame.svg");

    /// <summary>
    /// The picture of a bot built on <paramref name="frame"/>, whatever its tool is for, or null for a frame nobody has
    /// drawn, which then shows none.
    /// </summary>
    public static BotPicture? Of(ItemId frame) => frame.Value switch
    {
        "hauler" => Hauler,
        "surveyor" => Surveyor,
        _ => null,
    };
}
