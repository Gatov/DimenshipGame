using System;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The foot of a bot's card: what is planned or drawn, what it takes, and the button that orders it, or the card of the refit
/// already ordered. The words, and whether the button is armed, are the model's; this lays them out.
/// </summary>
public sealed partial class CardStripView : VBoxContainer
{
    private const int ButtonWidth = 300;

    /// <summary>
    /// The button and two lines under it, kept whether or not they are there. The strip's foot stands still and the button's
    /// place is measured from it, so one that grew as the button armed would lift it from under the second press.
    /// </summary>
    private const int ButtonHeight = ShellPalette.ActionButtonHeight + 40;

    /// <summary>An order's card is laid out for the inspector, and its buttons would run the whole width of this one.</summary>
    private const int OrderWidth = 420;

    private readonly ShellContext _context;

    private Label _headline = null!;
    private Button _clear = null!;
    private VBoxContainer _clearRoom = null!;
    private Button _repair = null!;
    private VBoxContainer _takes = null!;
    private Label _notes = null!;
    private Label _warnings = null!;
    private Label _refusal = null!;
    private ConfirmRow _button = null!;
    private OrderCards _order = null!;

    public CardStripView(ShellContext context) => _context = context;

    /// <summary>The order's button was pressed, at rest or armed.</summary>
    public required Action Pressed { get; init; }

    /// <summary>BACK was pressed on the armed button.</summary>
    public required Action BackPressed { get; init; }

    public required Action Cleared { get; init; }

    /// <summary>REPAIR was pressed, which plans and orders nothing.</summary>
    public required Action Repaired { get; init; }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        AddChild(row);

        var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        words.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        row.AddChild(words);
        _headline = Wrapped(ShellTheme.Strong);
        words.AddChild(_headline);
        _takes = new VBoxContainer();
        _takes.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        words.AddChild(_takes);
        _notes = Wrapped(ShellTheme.Micro);
        words.AddChild(_notes);
        _warnings = Wrapped(ShellTheme.Caption);
        _warnings.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
        words.AddChild(_warnings);
        _refusal = ShellTheme.RefusalLine();
        words.AddChild(_refusal);

        // Both at the foot of the row. The lines beside them come and go, a refusal among them, which the arming press takes
        // away: hung from the top, the button would then drop as the strip above its foot grew shorter.
        // CLEAR stands in a room as tall as the order button's, or its own foot would be level with the lines under that one.
        _clearRoom = new VBoxContainer { CustomMinimumSize = new Vector2(0, ButtonHeight), SizeFlagsVertical = SizeFlags.ShrinkEnd };
        _clearRoom.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        row.AddChild(_clearRoom);
        _clear = new Button { Text = "CLEAR" };
        ShellTheme.ApplySecondary(_clear);
        Ladder.OnPress(_clear, () => Cleared());
        _clearRoom.AddChild(_clear);
        _repair = new Button { Text = CardWords.Repair };
        ShellTheme.ApplySecondary(_repair);
        Ladder.OnPress(_repair, () => Repaired());
        _clearRoom.AddChild(_repair);

        _button = new ConfirmRow { CustomMinimumSize = new Vector2(ButtonWidth, ButtonHeight), SizeFlagsVertical = SizeFlags.ShrinkEnd };
        _button.Pressed += () => Pressed();
        _button.BackPressed += () => BackPressed();
        row.AddChild(_button);

        _order = new OrderCards(_context, OrderCardRest.AlwaysOpen)
        {
            Visible = false,
            CustomMinimumSize = new Vector2(OrderWidth, 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        AddChild(_order);
    }

    /// <param name="outlined">The order just placed.</param>
    public void Refresh(CardStrip strip, WorldSnapshot snapshot, OrderId? outlined)
    {
        _headline.Text = strip.Headline;
        _clear.Visible = strip.CanClear;
        _repair.Visible = strip.CanRepair;
        _clearRoom.Visible = strip.CanClear || strip.CanRepair;

        ShellTheme.Rows(_takes, strip.Takes.Count, static () =>
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            line.AddChild(new IconSlot(IconSlot.RowSize, ShellPalette.TextDim));
            var words = Wrapped(ShellTheme.Caption);
            words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            line.AddChild(words);
            return line;
        });
        for (var i = 0; i < strip.Takes.Count; i++)
        {
            var (line, take) = (_takes.GetChild(i), strip.Takes[i]);
            line.GetChild<IconSlot>(0).SetIcon("item", take.Item.Value);
            var words = line.GetChild<Label>(1);
            words.Text = $"{Labels.Item(take.Item).ToUpperInvariant()} {take.Amount} · {take.Words}";
            ShellTheme.Tint(words, take.Source == InputSource.Short ? ShellPalette.StateWarn : ShellPalette.TextDim);
        }

        _takes.Visible = strip.Takes.Count > 0;
        _notes.Text = string.Join("\n", strip.Notes);
        _notes.Visible = strip.Notes.Count > 0;
        _warnings.Text = string.Join("\n", strip.Warnings);
        _warnings.Visible = strip.Warnings.Count > 0;
        _refusal.Text = strip.Refusal is { } refusal ? Labels.Refusal(refusal) : string.Empty;
        _refusal.Visible = strip.Refusal is not null;

        _button.Visible = strip.Button is not null;
        if (strip.Button is { } button)
        {
            _button.Refresh(button.Text, button.Confirm, button.Armed, cost: button.Caution, disabled: !button.Enabled);
        }

        _order.Visible = strip.Order is not null;
        if (strip.Order is { } order)
        {
            _order.Refresh(snapshot, new[] { order }, outlined: outlined, among: OrderList.For(snapshot, _context.Catalog));
        }
        else
        {
            // Put to rest, or a cancel armed on one refit's card would be waiting on the next one's.
            _order.Reset();
        }
    }

    /// <summary>A label that wraps: a line asking for its whole width would widen the card past its zone.</summary>
    private static Label Wrapped(string style)
    {
        var label = ShellTheme.Text(string.Empty, style);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return label;
    }
}
