using System;
using System.Linq;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Programs screen's left column: whose program, and below it which programs that kind of facility can run
/// (facility programs spec, Decision 9). One column and one scroll, because the second list is an answer to the
/// first.
/// </summary>
public sealed partial class TargetList : ScrollContainer
{
    private const int Width = 250;

    private VBoxContainer _rows = null!;

    public required Action<ExecutorId> Picked { get; init; }

    public required Action BotPicked { get; init; }

    /// <summary>The name of the bot's one program, which no snapshot carries.</summary>
    public required string BotProgram { get; init; }

    public required Action<ProgramId> Shown { get; init; }

    /// <summary>The new program was asked for, or the one waiting to be applied was picked.</summary>
    public required Action NewShown { get; init; }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(Width, 0);
        HorizontalScrollMode = ScrollMode.Disabled;
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        AddChild(_rows);
    }

    public void Refresh(ProgramScreen screen, WorldSnapshot snapshot)
    {
        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var group in ProgramTargets.Of(snapshot, ShellContent.Catalog))
        {
            Heading(group.Title);
            foreach (var target in group.Targets)
            {
                _rows.AddChild(target switch
                {
                    { Facility: null } => new ListRow(target.Name, "PREVIEW", null, screen.OnBot, BotPicked),
                    { Built: false } => new ListRow(target.Name, "NOT BUILT", null, false, null),
                    { Facility: { } facility } => new ListRow(
                        target.Name, target.Runs is { } runs ? snapshot.Program(runs)?.Label ?? string.Empty : string.Empty, null,
                        facility == screen.Target, () => Picked(facility)),
                });
            }
        }

        _rows.AddChild(ShellTheme.Divider());
        if (screen.Type is not { } type)
        {
            Heading("PROGRAMS FOR THE EVIDENCE BOT");
            _rows.AddChild(new ListRow(BotProgram, string.Empty, null, true, BotPicked));
            return;
        }

        Heading($"PROGRAMS FOR {RuleText.Kind(type).ToUpperInvariant()}");
        foreach (var program in ProgramTargets.Programs(snapshot, type, screen.Target))
        {
            var id = program.Id;
            var note = screen.IsEdited(id) ? "NOT APPLIED" : program.BuiltIn ? "BUILT-IN" : string.Empty;
            var under = program.RunBy.Count == 0 ? null : $"RUN BY {string.Join(", ", program.RunBy).ToUpperInvariant()}";
            _rows.AddChild(new ListRow(program.Name, note, under, id == screen.Shown, () => Shown(id)));
        }

        if (screen.NewName is { } name)
        {
            _rows.AddChild(new ListRow(name, "NOT APPLIED", null, screen.Shown is null, NewShown));
            return;
        }

        var add = new Button { Text = "+ NEW PROGRAM" };
        ShellTheme.ApplyGlass(add);
        Ladder.OnPress(add, NewShown);
        _rows.AddChild(add);
    }

    private void Heading(string text) => _rows.AddChild(ShellTheme.Text(text, ShellTheme.Caption));
}
