using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What the socket picked on the stage can hold, in the side zone Robotics borrows (issue #93; bot equipment spec, Decision
/// 10): the fittings, and under them what the highlighted one would do to this bot, now and with it.
/// <para>
/// <b>The highlighted choice is not what is in the box, and highlighting is no press.</b> It is the row under the pointer or the
/// keyboard's focus, else the row last clicked, else the one in the socket, and it is this panel's alone: the model takes back
/// an armed order on every press it hears of. A click only highlights. The command under the readings, a double-click or
/// <c>Enter</c> takes a choice.
/// </para>
/// <para>
/// The readings stand <b>under</b> the list, so one that is taller than the last never moves the row under the pointer.
/// </para>
/// <para>
/// Lent by <see cref="RoboticsFocus"/> and never registered, so no saved layout can name it. The view pushes what it shows.
/// </para>
/// </summary>
public sealed partial class SocketSidePanel : PanelBase
{
    private const int None = -1;

    private readonly List<PickerRow> _rows = new();

    private Label _socket = null!;
    private Label _hint = null!;
    private PanelContainer _listBox = null!;
    private VBoxContainer _list = null!;
    private VBoxContainer _details = null!;

    /// <summary>What the rows were last built from, by value, since the choices are worked out afresh on every snapshot.</summary>
    private string? _shown;
    private IReadOnlyList<FittingChoice> _choices = Array.Empty<FittingChoice>();

    private int _picked = None;
    private int _hovered = None;

    /// <summary>The row the readings were last drawn for, since a hover and a focus can both report one row.</summary>
    private int _detailed = None;

    public override PanelId Id => new("robotics_socket");

    public override string Title => "Fittings";

    /// <summary>A choice that can be taken was: by its command, a double-click or <c>Enter</c>.</summary>
    public required Action<FittingChoice> Taken { get; init; }

    public override void _Ready()
    {
        MouseExited += PanelExited;

        // The bar's width is kept whether or not it is shown, or a taller choice's readings would narrow the whole panel.
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);

        var gutter = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gutter.AddThemeConstantOverride("margin_right", ShellPalette.SpaceSm);
        scroll.AddChild(gutter);

        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        gutter.AddChild(column);

        _socket = Wrapped(string.Empty, ShellTheme.Strong);
        column.AddChild(_socket);
        _hint = Wrapped(string.Empty, ShellTheme.Prose);
        column.AddChild(_hint);

        _listBox = BoxSection.Create("Fits this socket", out _list);
        _listBox.SizeFlagsVertical = SizeFlags.Fill;
        column.AddChild(_listBox);

        _details = new VBoxContainer();
        column.AddChild(_details);
    }

    /// <summary>The view pushes what this shows (<see cref="Refresh"/>).</summary>
    public override void OnSnapshot(WorldSnapshot snapshot)
    {
    }

    /// <summary>
    /// Shows <paramref name="choices"/> for the socket called <paramref name="kind"/>, with <paramref name="hint"/> where there are none.
    /// The rows are made again only when what they say has changed: a snapshot that remade them would take the hover and the
    /// focus from under the player. A rebuild drops the highlight, so after a fit the readings are of what is in the box now.
    /// </summary>
    /// <param name="subject">Which bot and socket these are, since two bots can offer the same choices.</param>
    public void Refresh(string subject, string? kind, string? hint, IReadOnlyList<FittingChoice> choices)
    {
        _socket.Text = kind ?? string.Empty;
        _socket.Visible = kind is not null;
        _hint.Text = hint ?? string.Empty;
        _hint.Visible = hint is not null;

        var shown = string.Join("\n", choices.Select(c =>
            $"{c.Fitting}|{c.Label}|{c.InBox}|{c.Mark}|{c.Refusal}|{c.LackWith}|{string.Join(";", c.Figures)}").Prepend(subject));
        if (shown == _shown)
        {
            return;
        }

        _shown = shown;
        _choices = choices;
        _picked = _hovered = _detailed = None;
        _rows.Clear();
        ShellTheme.Clear(_list);
        ShellTheme.Clear(_details);
        _listBox.Visible = choices.Count > 0;

        for (var i = 0; i < choices.Count; i++)
        {
            var index = i;
            var choice = choices[i];
            var row = new PickerRow(
                new PickerChoice(
                    choice.Label, choice.Refusal, Art(choice), Enabled: true, Note: null,
                    Chip: choice.Mark, Current: choice.InBox),
                sublineOnHover: false, glass: false, wrap: true)
            {
                SelectFirst = true,
                LitByOwner = true,
                LeavesSpace = true,

                // Greyed when it may not go in, and still highlighted to be read.
                Muted = choice.Refusal is not null,
                Entered = () => Hover(index),
                Exited = () => Unhover(index),
                Picked = () => Pick(index),
                Chosen = () => Take(index),
            };
            _rows.Add(row);
            _list.AddChild(row);
        }

        ShowDetails();
    }

    /// <summary>
    /// Gives the keyboard's focus to the marked row, so a player who pressed <c>Enter</c> on a box is in its list at once. The
    /// arrows then move through it, the readings following, and <c>Enter</c> takes one.
    /// </summary>
    public void FocusList()
    {
        if (Marked is >= 0 and var marked && marked < _rows.Count)
        {
            _rows[marked].GrabFocus();
        }
        else
        {
            _rows.FirstOrDefault()?.GrabFocus();
        }
    }

    /// <summary>The row marked as chosen: the one clicked, else what the socket's box shows.</summary>
    private int Marked => _picked != None ? _picked : _choices.ToList().FindIndex(c => c.InBox);

    private static string? Art(FittingChoice choice) =>
        choice.Fitting is { } fitting ? LineArtThumb.AssetsRoot + BotArt.Fitting(fitting) : null;

    /// <summary>
    /// Takes a choice after the press that asked for it is over, because taking one remakes the rows and the command, and the
    /// control pressed would be freed inside its own handler. The focus goes to the row marked then, or a keyboard player would be
    /// left with none.
    /// </summary>
    private void Take(int index)
    {
        if (index < 0 || index >= _choices.Count || FittingWords.Standing(_choices[index]) is not null)
        {
            return;
        }

        var choice = _choices[index];
        var focused = GetViewport().GuiGetFocusOwner() is { } owner && IsAncestorOf(owner);
        Callable.From(() =>
        {
            // The view may have gone between the press and now, and this panel with it.
            if (!IsInstanceValid(this) || !IsInsideTree())
            {
                return;
            }

            Taken(choice);
            if (focused && IsInsideTree())
            {
                FocusList();
            }
        }).CallDeferred();
    }

    private void Hover(int index)
    {
        _hovered = index;
        ShowDetails();
    }

    /// <summary>
    /// The pointer left a row. Over the list still, it is between rows and the next one's entry moves the highlight. Off the
    /// list, a row that was clicked takes the readings back, so that a pointer crossing others on its way to the command cannot
    /// leave it naming the last of them. With none clicked the hovered row holds until the pointer leaves the panel, or the
    /// command would change under it. Only the row that is highlighted ends its own highlight, since a row's entry can be
    /// reported before the last one's exit.
    /// </summary>
    private void Unhover(int index)
    {
        if (_hovered == index && !Contains(_list) && (_picked != None || !Contains(this)))
        {
            _hovered = None;
            ShowDetails();
        }
    }

    /// <summary>Godot raises the panel's exit on entering a child too, so it counts only once the pointer is outside.</summary>
    private void PanelExited()
    {
        if (_hovered != None && !Contains(this))
        {
            _hovered = None;
            ShowDetails();
        }
    }

    private static bool Contains(Control control) =>
        control.IsVisibleInTree() && new Rect2(Vector2.Zero, control.Size).HasPoint(control.GetLocalMousePosition());

    private void Pick(int index)
    {
        _picked = index;
        ShowDetails();
    }

    private void ShowDetails()
    {
        var marked = Marked;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].SetSelected(i == marked);
            _rows[i].SetLit(i == _hovered);
        }

        var index = _hovered != None ? _hovered : marked;
        if (index == _detailed || index < 0 || index >= _choices.Count)
        {
            return;
        }

        _detailed = index;
        ShellTheme.Clear(_details);
        Details(_choices[index], index);
    }

    /// <summary>
    /// The highlighted choice: its picture and name, its command in a slot of one height, then the bot's readings now and with it.
    /// Everything above the readings is as tall whichever row is highlighted, so the command stays under the pointer.
    /// </summary>
    private void Details(FittingChoice choice, int index)
    {
        _details.AddChild(BoxSection.Create("On this bot", out var body));

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        body.AddChild(head);
        head.AddChild(Art(choice) is { } art
            ? LineArtThumb.Create(art, FittingBox.ImageSize, ShellPalette.Projection)
            : new IconSlot("control", "close", FittingBox.ImageSize, ShellPalette.TextDim));
        var name = Wrapped(choice.Label, ShellTheme.Strong);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(name);

        if (FittingWords.Standing(choice) is { } standing)
        {
            // As tall as the button at least. A disabled button read almost as an enabled one, so the words stand alone.
            var words = Wrapped(standing, ShellTheme.Caption);
            words.CustomMinimumSize = new Vector2(0, ShellPalette.ActionButtonHeight);
            words.HorizontalAlignment = HorizontalAlignment.Center;
            words.VerticalAlignment = VerticalAlignment.Center;
            if (choice.Refusal is not null && !choice.InBox)
            {
                words.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
            }

            body.AddChild(words);
        }
        else
        {
            var text = FittingWords.Command(choice);
            var button = new Button
            {
                Text = text,
                TooltipText = text,
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            ShellTheme.ApplyPrimary(button);
            button.Pressed += () => Take(index);
            body.AddChild(button);
        }

        foreach (var figure in choice.Figures)
        {
            // Two lines, because now and with it side by side with the label ask for more than the zone's width.
            var reading = new VBoxContainer();
            reading.AddThemeConstantOverride("separation", 0);
            reading.AddChild(ShellTheme.Text(figure.Label, ShellTheme.Caption));
            var value = Wrapped(FittingWords.Reading(figure), ShellTheme.Value);
            value.AddThemeColorOverride("font_color", figure.Changes ? ShellPalette.TextTitle : ShellPalette.TextDim);
            reading.AddChild(value);
            body.AddChild(reading);
        }

        if (choice.Patterns is { } patterns)
        {
            body.AddChild(Wrapped(patterns, ShellTheme.Caption));
        }

        if (choice.LackWith is { } lack)
        {
            var line = Wrapped(lack, ShellTheme.Micro);
            line.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
            body.AddChild(line);
        }
    }

    /// <summary>A label that wraps, because the side zone's width is fixed and nothing in it may ask for more.</summary>
    private static Label Wrapped(string text, string style)
    {
        var label = ShellTheme.Text(text, style);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
