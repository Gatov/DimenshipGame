using System.Collections.Generic;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The projection panel a new game of a scenario with an intro opens with: who the player is, what
/// the vessel is, and what it must do first
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>, Part 2).
/// <para>
/// Everything it says is the scenario's, read from <see cref="ScenarioIntro"/>; this class only
/// lays it out. Each paragraph stands under its picture, in columns, so the panel reads as a short
/// storyboard rather than a page. Its one button folds the panel. Until the briefing exists there
/// is nothing more for it to do, and the spec's BEGIN with an action waits for that.
/// </para>
/// </summary>
public static class CampaignIntro
{
    /// <summary>The panel's size at the design resolution, clamped by the panel to 80% of the window.</summary>
    private static readonly Vector2 PanelSize = new(1060, 440);

    /// <summary>How tall each picture is drawn.</summary>
    private const int ArtHeight = 200;

    private const int ButtonWidth = 150;

    public static ProjectionPanel Open(Node host, ScenarioIntro intro, Rect2 origin, ProjectionVariant variant)
    {
        var text = new List<CanvasItem>();
        var begin = new Button { Text = "BEGIN", CustomMinimumSize = new Vector2(ButtonWidth, 0) };
        var content = Build(intro, text, begin);

        var panel = ProjectionPanel.Open(host, content, text, PanelSize, origin, variant);
        begin.Pressed += panel.Dismiss;
        panel.Settled += () => begin.GrabFocus();
        return panel;
    }

    private static Control Build(ScenarioIntro intro, List<CanvasItem> text, Button begin)
    {
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var side in new[] { "left", "right", "top", "bottom" })
        {
            margin.AddThemeConstantOverride($"margin_{side}", ShellPalette.Space2Xl);
        }

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        margin.AddChild(column);

        var kicker = ShellTheme.Text(intro.Kicker, ShellTheme.Tag);
        var title = ShellTheme.Text(intro.Title, ShellTheme.Display);
        column.AddChild(kicker);
        column.AddChild(title);
        column.AddChild(ShellTheme.Divider());
        text.Add(kicker);
        text.Add(title);

        var board = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        board.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        column.AddChild(board);

        foreach (var paragraph in intro.Body)
        {
            var cell = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            cell.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
            board.AddChild(cell);

            if (paragraph.Art is { } art)
            {
                // The space is reserved whether or not the drawing loads, so a missing picture
                // leaves a gap rather than moving the words up beside the others.
                cell.AddChild(new TextureRect
                {
                    Texture = IntroArt.Load(art, ArtHeight),
                    Material = IntroArt.Material(),
                    CustomMinimumSize = new Vector2(0, ArtHeight),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                });
            }

            var words = ShellTheme.Text(paragraph.Text, ShellTheme.Narrative);
            words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            words.CustomMinimumSize = new Vector2(1, 0);
            cell.AddChild(words);
            text.Add(words);
        }

        var footer = new HBoxContainer();
        var note = ShellTheme.Text("VESSEL MENU › INTRODUCTION SHOWS THIS AGAIN", ShellTheme.Note);
        note.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        note.VerticalAlignment = VerticalAlignment.Center;
        footer.AddChild(note);
        footer.AddChild(begin);
        column.AddChild(footer);
        text.Add(note);
        text.Add(begin);

        return margin;
    }
}
