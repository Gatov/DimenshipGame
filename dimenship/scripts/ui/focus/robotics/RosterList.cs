using System;
using System.Collections.Generic;
using Dimenship.Core.Orders;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Robotics screen's left column: every bot, the ones on order and the draft, over the hangar's count and NEW BOT.
/// <para>
/// The rows are filled in place and made again only when their number changes. A press redraws the list it is in, so a row
/// replaced there would be freed inside its own handler and take the keyboard's focus with it.
/// </para>
/// </summary>
public sealed partial class RosterList : VBoxContainer
{
    private const int Width = 220;

    private VBoxContainer _rows = null!;
    private Label _count = null!;
    private Button _add = null!;

    public required Action<RosterRow> Picked { get; init; }

    public required Action NewBot { get; init; }

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(Width, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);
        _rows = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _rows.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        scroll.AddChild(_rows);

        var foot = new HBoxContainer();
        foot.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(foot);
        foot.AddChild(ShellTheme.Text("HANGAR", ShellTheme.Caption));
        _count = ShellTheme.Text(string.Empty, ShellTheme.Value);
        _count.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        foot.AddChild(_count);
        _add = new Button { Text = RoboticsScreen.NewBotName };
        ShellTheme.ApplyGlass(_add);
        Ladder.OnPress(_add, () => NewBot());
        foot.AddChild(_add);
    }

    /// <param name="outlined">The order just placed, so the player sees where the press went.</param>
    /// <param name="offersNew">Whether NEW BOT is here. It is not while the card's place holds the large one.</param>
    public void Refresh(IReadOnlyList<RosterRow> rows, string count, OrderId? outlined, bool offersNew)
    {
        _add.Visible = offersNew;
        _count.Text = count;
        ShellTheme.Rows(_rows, rows.Count, () => new Entry { Pressed = row => Picked(row) });
        for (var i = 0; i < rows.Count; i++)
        {
            _rows.GetChild<Entry>(i).Show(rows[i], rows[i].Order is { } order && order == outlined);
        }
    }

    /// <summary>One line of the roster. A bot on order is nobody yet, so its line takes no press and no focus.</summary>
    private sealed partial class Entry : PanelContainer
    {
        private const int GlyphSize = 32;

        private RosterRow? _row;
        private string? _art;
        private bool _outlined;
        private bool _hot;

        private CenterContainer _glyph = null!;
        private Label _name = null!;
        private Label _progress = null!;
        private Label _where = null!;
        private Label _damage = null!;

        public required Action<RosterRow> Pressed { get; init; }

        private bool CanPick => _row is { Order: null };

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Stop;

            var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            line.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
            AddChild(line);

            _glyph = new CenterContainer { CustomMinimumSize = new Vector2(GlyphSize, GlyphSize), MouseFilter = MouseFilterEnum.Ignore };
            line.AddChild(_glyph);

            var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            column.AddThemeConstantOverride("separation", 0);
            line.AddChild(column);

            _name = Line(ShellTheme.Strong);
            column.AddChild(_name);
            _where = Line(ShellTheme.Micro);
            column.AddChild(_where);
            _progress = Line(ShellTheme.Micro);
            column.AddChild(_progress);
            _damage = Line(ShellTheme.Micro);
            _damage.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
            column.AddChild(_damage);

            MouseEntered += () => Heat(true);
            MouseExited += () => Heat(false);
            FocusEntered += Chrome;
            FocusExited += Chrome;
        }

        public void Show(RosterRow row, bool outlined)
        {
            _row = row;
            _outlined = outlined;
            _name.Text = row.Name;
            _where.Text = row.Where;
            _progress.Text = row.Progress ?? string.Empty;
            _progress.Visible = row.Progress is not null;
            _damage.Text = row.Damage ?? string.Empty;
            _damage.Visible = row.Damage is not null;
            FocusMode = CanPick ? FocusModeEnum.All : FocusModeEnum.None;
            MouseDefaultCursorShape = CanPick ? CursorShape.PointingHand : CursorShape.Arrow;

            var art = LineArtThumb.AssetsRoot + row.Glyph;
            if (art != _art)
            {
                _art = art;
                ShellTheme.Clear(_glyph);
                _glyph.AddChild(LineArtThumb.Create(art, GlyphSize, ShellPalette.Projection));
            }

            Chrome();
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (!CanPick || _row is not { } row)
            {
                return;
            }

            if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
            {
                GrabFocus();
            }
            else if (!@event.IsActionPressed("ui_accept") || @event is InputEventKey { Keycode: Key.Space })
            {
                // Space pauses the game everywhere, and a row that took it would eat the pause.
                return;
            }

            AcceptEvent();
            Pressed(row);
        }

        private static Label Line(string style)
        {
            var label = ShellTheme.Text(string.Empty, style);
            label.MouseFilter = MouseFilterEnum.Ignore;
            label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            return label;
        }

        private void Heat(bool hot)
        {
            _hot = hot;
            Chrome();
        }

        private void Chrome()
        {
            var picked = _row?.Picked == true;
            AddThemeStyleboxOverride("panel", ShellTheme.Block(
                picked || (_hot && CanPick) ? ShellPalette.BgGlassHover : ShellPalette.BgPanel,
                highlighted: picked || _outlined || HasFocus()));
        }
    }
}
