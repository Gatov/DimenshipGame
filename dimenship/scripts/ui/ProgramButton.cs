using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// <c>PROGRAM: F.A</c>, which opens the Programs screen on a facility and the program it runs (facility programs
/// spec, Decision 9). One control for the facility's card and its inspector, so the two cannot name a program two ways.
/// <para>
/// It is cut with an ellipsis at whatever width it is given, with the whole name in its tooltip: a player names a program
/// as they like, and a card is a fixed cell whose neighbours a long name would print over. It is a button and takes its
/// own press, so on a card it neither selects the card nor, pressed twice, opens it.
/// </para>
/// </summary>
public sealed partial class ProgramButton : Button
{
    /// <param name="compact">A card's: one text row tall, because a card is a fixed cell with four rows in it already.</param>
    public ProgramButton(bool compact = false)
    {
        FocusMode = FocusModeEnum.None;
        TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        ClipText = true;
        Alignment = HorizontalAlignment.Left;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = false;
        ShellTheme.ApplyGlass(this);
        AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        if (compact)
        {
            foreach (var state in new[] { "normal", "hover", "pressed", "disabled", "focus" })
            {
                var box = GetThemeStylebox(state);
                box.ContentMarginTop = 0;
                box.ContentMarginBottom = 0;
            }
        }
    }

    /// <summary>Names the program <paramref name="facility"/> runs. Hidden on a slot not built and on a facility that runs none.</summary>
    public void Refresh(WorldSnapshot snapshot, ExecutorState facility)
    {
        var program = facility is { Built: true, Program: { } runs } ? snapshot.Program(runs) : null;
        Visible = program is not null;
        if (program is not null)
        {
            Text = $"PROGRAM: {program.Label.ToUpperInvariant()}";
            TooltipText = $"{program.Label}\nOpen it in Programs.";
        }
    }
}
