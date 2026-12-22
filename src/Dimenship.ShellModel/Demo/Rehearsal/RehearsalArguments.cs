namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The command line of a rehearsal. <see cref="Parse"/> answers null without <see cref="Switch"/>,
/// which is the whole of "the rehearsal exists only under --rehearse": a shell started any other
/// way builds no autopilot, and an <see cref="OutSwitch"/> left on a command line by itself must
/// not be enough to start one.
/// </summary>
public sealed record RehearsalArguments(string OutDir)
{
    /// <summary>
    /// The pace the autopilot reads and acts at: <see cref="PresenterPace.Calm"/> unless <see cref="PaceSwitch"/> asks
    /// for <see cref="VideoPace"/>. Calm is the default because it is the pace the beats' targets were set for, and a
    /// rehearsal that read slower would report findings the presenter never meets.
    /// </summary>
    public PresenterPace Pace { get; init; } = PresenterPace.Calm;

    /// <summary>The switch that names the pace; its one value is <see cref="VideoPace"/>, and anything else keeps Calm.</summary>
    public const string PaceSwitch = "--rehearse-pace";

    /// <summary>The pace for a recording watched with no presenter beside it, <see cref="PresenterPace.Video"/>.</summary>
    public const string VideoPace = "video";

    /// <summary>The switch that turns the rehearsal on.</summary>
    public const string Switch = "--rehearse";

    /// <summary>The switch that names the directory the report and its files are written to.</summary>
    public const string OutSwitch = "--rehearse-out";

    /// <summary>
    /// Where a rehearsal writes when told nowhere: the player's user data, a place that exists in
    /// an export, unlike a path beside a binary the meeting laptop may have installed read-only.
    /// </summary>
    public const string DefaultOut = "user://rehearsal";

    /// <summary>
    /// Reads the arguments the game was given after Godot's own. A value for <see cref="OutSwitch"/>
    /// that starts with <c>--</c> is the next switch and not a directory, so a forgotten value falls
    /// back to <see cref="DefaultOut"/> and does not write a report into a folder named after a flag.
    /// </summary>
    public static RehearsalArguments? Parse(IReadOnlyList<string> userArgs)
    {
        if (!userArgs.Contains(Switch))
        {
            return null;
        }

        var at = -1;
        for (var i = 0; i < userArgs.Count; i++)
        {
            if (userArgs[i] == OutSwitch)
            {
                at = i;
                break;
            }
        }

        var outDir = at >= 0 && at + 1 < userArgs.Count && !userArgs[at + 1].StartsWith("--", StringComparison.Ordinal)
            ? userArgs[at + 1]
            : DefaultOut;

        var paceAt = -1;
        for (var i = 0; i < userArgs.Count; i++)
        {
            if (userArgs[i] == PaceSwitch)
            {
                paceAt = i;
                break;
            }
        }

        var video = paceAt >= 0 && paceAt + 1 < userArgs.Count && userArgs[paceAt + 1] == VideoPace;
        return new RehearsalArguments(outDir) { Pace = video ? PresenterPace.Video : PresenterPace.Calm };
    }
}
