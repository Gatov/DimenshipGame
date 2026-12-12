using Dimenship.ShellModel.Demo;

namespace Dimenship.Rehearsal;

/// <summary>
/// The start screen's note to the shell that this process is a rehearsal and not a presentation.
/// It is a static for the reason <c>DemoSession</c> is: the start screen is freed by the scene
/// change before the shell exists, so nothing an instance holds could carry it across. Unlike
/// <c>DemoSession</c> it is never cleared, because a rehearsal is the life of the process and not
/// of one scene: a flag spent by the first reader would let the shell's second read find the
/// presenter's own layout on disk and save over it.
/// <para>
/// It exists for one reason, isolation. A rehearsal on the meeting laptop must not move the
/// presenter's panels, and every rehearsal must start from the same layout, or two reports of one
/// build would differ by whatever the last person left docked. Everything the rehearsal changes
/// about the game's own behaviour is read from <see cref="Active"/>.
/// </para>
/// </summary>
public static class RehearsalSession
{
    /// <summary>Whether this process was started with the rehearsal switch. False until <see cref="Begin"/>.</summary>
    public static bool Active { get; private set; }

    /// <summary>The switch's arguments, null while <see cref="Active"/> is false.</summary>
    public static RehearsalArguments? Arguments { get; private set; }

    /// <summary>Marks the process as a rehearsal. Called once, by the start screen, before anything reads <see cref="Active"/>.</summary>
    public static void Begin(RehearsalArguments arguments)
    {
        Arguments = arguments;
        Active = true;
    }
}
