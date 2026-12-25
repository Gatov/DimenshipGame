using System.Collections.Generic;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What the bot on the card comes to as it is drawn: its readings in one line that wraps, and under them, in the warning
/// colour, why it cannot do its work when it cannot.
/// </summary>
public sealed partial class ReadingsStrip : VBoxContainer
{
    private HFlowContainer _figures = null!;
    private Label _lack = null!;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        _figures = new HFlowContainer();
        _figures.AddThemeConstantOverride("h_separation", ShellPalette.SpaceXl);
        _figures.AddThemeConstantOverride("v_separation", ShellPalette.SpaceXs);
        AddChild(_figures);

        _lack = ShellTheme.Text(string.Empty, ShellTheme.Micro);
        _lack.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _lack.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
        AddChild(_lack);
    }

    public void Refresh(IReadOnlyList<BotFigure> figures, string? lack)
    {
        ShellTheme.Rows(_figures, figures.Count, static () =>
        {
            var pair = new HBoxContainer();
            pair.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            pair.AddChild(ShellTheme.Text(string.Empty, ShellTheme.Caption));
            pair.AddChild(ShellTheme.Text(string.Empty, ShellTheme.Value));
            return pair;
        });
        for (var i = 0; i < figures.Count; i++)
        {
            var pair = _figures.GetChild(i);
            pair.GetChild<Label>(0).Text = figures[i].Label;
            pair.GetChild<Label>(1).Text = figures[i].Value;
        }

        _lack.Text = lack ?? string.Empty;
        _lack.Visible = lack is not null;
    }
}
