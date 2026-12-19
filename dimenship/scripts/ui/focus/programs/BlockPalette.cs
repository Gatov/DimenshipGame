using System;
using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The bot preview's right column: every block a mission has, searchable, and each row a drag source.
/// <para>
/// It lives inside the focus zone rather than as a panel in the Inspector zone, because the editor
/// is unusable without it — a palette the player can replace with the Energy Budget panel is a
/// palette that will be missing exactly when it is needed.
/// </para>
/// </summary>
public sealed partial class BlockPalette : VBoxContainer
{
    private readonly List<Button> _tabs = new();

    private LineEdit _search = null!;
    private VBoxContainer _rows = null!;
    private bool _actions;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        CustomMinimumSize = new Vector2(280, 0);

        AddChild(Tabs());

        _search = new LineEdit { PlaceholderText = "Search blocks" };
        _search.TextChanged += _ => Refresh();
        AddChild(_search);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        AddChild(scroll);

        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        scroll.AddChild(_rows);

        Refresh();
    }

    /// <summary>
    /// <c>CONDITIONS</c> and <c>ACTIONS</c>, and <c>FUNCTIONS</c> rendered disabled rather than
    /// hidden. User-defined reusable groups are a real language feature with real determinism and
    /// validation consequences, and a tab strip that changes length as subsystems ship moves every
    /// tab the player has learned the position of.
    /// </summary>
    private Control Tabs()
    {
        var strip = new HBoxContainer();
        strip.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        strip.AddChild(Tab("CONDITIONS", enabled: true, actions: false));
        strip.AddChild(Tab("ACTIONS", enabled: true, actions: true));
        strip.AddChild(Tab("FUNCTIONS", enabled: false, actions: false));

        return strip;
    }

    private Button Tab(string text, bool enabled, bool actions)
    {
        var tab = new Button
        {
            Text = text,
            Disabled = !enabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            FocusMode = enabled ? FocusModeEnum.All : FocusModeEnum.None,
        };

        ShellTheme.ApplyGlass(tab);
        tab.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        tab.AddThemeColorOverride("font_disabled_color", ShellPalette.TextFaint);

        if (!enabled)
        {
            return tab;
        }

        tab.SetMeta("actions", actions);
        Ladder.OnPress(tab, () =>
        {
            _actions = actions;
            Refresh();
        });

        _tabs.Add(tab);
        return tab;
    }

    private void Refresh()
    {
        foreach (var tab in _tabs)
        {
            var mine = tab.GetMeta("actions").AsBool() == _actions;
            tab.AddThemeStyleboxOverride("normal", ShellTheme.Block(
                mine ? ShellPalette.BgGlassHover : Colors.Transparent, highlighted: mine));
            tab.AddThemeColorOverride(
                "font_color", mine ? ShellPalette.TextTitle : ShellPalette.TextDim);
        }

        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        var needle = _search.Text.Trim();

        // Filtered before anything is constructed. An entry is a Node, and a Node built and then
        // discarded by a Where clause is never added to the tree and so is never freed.
        if (_actions)
        {
            foreach (var kind in ProgramVocabulary.ActionKinds)
            {
                var spec = ProgramVocabulary.Spec(kind);
                if (Matches(spec, needle))
                {
                    _rows.AddChild(new PaletteEntry(
                        BlockKind.Action, spec.Keyword, "MISSION", spec.Summary, () => new BlockDragData { Action = kind }));
                }
            }

            return;
        }

        foreach (var kind in ProgramVocabulary.ConditionKinds)
        {
            var spec = ProgramVocabulary.Spec(kind);
            if (Matches(spec, needle))
            {
                _rows.AddChild(new PaletteEntry(
                    BlockKind.Condition, spec.Keyword, "MISSION", spec.Summary, () => new BlockDragData { Condition = kind }));
            }
        }
    }

    private static bool Matches(BlockSpec spec, string needle) =>
        needle.Length == 0 ||
        spec.Summary.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
        spec.Keyword.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
