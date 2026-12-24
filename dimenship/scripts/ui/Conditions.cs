using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Inspector;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The shell's colours for how work stands. The words are <see cref="StandingWords"/>', in the shell model, where a test
/// can read them.
/// </summary>
public static class Conditions
{
    /// <summary>
    /// The colour of a tone, and the one place that chooses it: a facility's standing, its WAIT line, an order's status, a
    /// task row and a log line all take theirs from here. What a reading asks of the player is decided
    /// with its words, in the projection (<see cref="Tone"/>), and never by a view.
    /// </summary>
    public static Color Colour(Tone tone) => tone switch
    {
        Tone.Good => ShellPalette.StateOk,
        Tone.Attention => ShellPalette.StateWarn,
        Tone.Fault => ShellPalette.StateFault,
        Tone.Quiet => ShellPalette.TextDim,
        _ => ShellPalette.TextPrimary,
    };

    /// <summary>
    /// The colour a postponement with this reason takes wherever it is shown alone, on a task row
    /// or a log line: the colour <see cref="StandingWords.Standing(ExecutorCondition)"/> gives a facility in the standing that reason
    /// puts it in (UX-06). Every surface once chose its own, and the
    /// log and the inspector's task rows chose red, so a task one tick short of ore read as a fault
    /// beside a card that correctly said waiting. No reason is ordinary text: there is nothing to
    /// colour.
    /// </summary>
    public static Color Colour(PostponeReason? reason) => Colour(Tones.Of(reason));

    /// <summary>The colour an inspector's row is drawn in.</summary>
    public static Color Colour(RowColour colour) => colour switch
    {
        RowColour.Dim => ShellPalette.TextDim,
        RowColour.Faint => ShellPalette.TextFaint,
        RowColour.Accent => ShellPalette.Accent,
        RowColour.Good => ShellPalette.StateOk,
        RowColour.Warn => ShellPalette.StateWarn,
        RowColour.Fault => ShellPalette.StateFault,
        _ => ShellPalette.TextPrimary,
    };
}
