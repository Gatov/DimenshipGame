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
    /// for <see cref="VideoPace"/> or <see cref="TalkPace"/>. Calm is the default because it is the pace the beats' targets were set for, and a
    /// rehearsal that read slower would report findings the presenter never meets.
    /// </summary>
    public PresenterPace Pace { get; init; } = PresenterPace.Calm;

    /// <summary>The switch that names the pace; <see cref="VideoPace"/> or <see cref="TalkPace"/>, and anything else keeps Calm.</summary>
    public const string PaceSwitch = "--rehearse-pace";

    /// <summary>The pace for a recording watched with no presenter beside it, <see cref="PresenterPace.Video"/>.</summary>
    public const string VideoPace = "video";

    /// <summary>The pace of the demo as it is presented, with its words as subtitles, <see cref="PresenterPace.Talk"/>.</summary>
    public const string TalkPace = "talk";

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

        // The word after the first of a switch, or null where it is not given or stands last.
        string? After(string name) => userArgs.SkipWhile(arg => arg != name).Skip(1).FirstOrDefault();

        var outDir = After(OutSwitch) is { } given && !given.StartsWith("--", StringComparison.Ordinal) ? given : DefaultOut;
        return new RehearsalArguments(outDir)
        {
            Pace = After(PaceSwitch) switch
            {
                VideoPace => PresenterPace.Video,
                TalkPace => PresenterPace.Talk,
                _ => PresenterPace.Calm,
            },
        };
    }
}
