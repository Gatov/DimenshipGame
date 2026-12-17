using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// EJECT in the main hold's inspector (room programs spec, Decision 5; the owner, 2026-12-17): any item
/// in storage, Scrap included, an amount in whole units, and a two-press EJECT whose first press says
/// what the second costs (<c>EJECT 500 kg MATTER MIX: GONE FOR GOOD</c>). One item picker over every item
/// the hold holds rather than a stepper per row, because the inspector is a fixed width and fourteen
/// steppers beside fourteen readings would not fit it.
/// <para>
/// It decides nothing the kernel decides. The stepper goes up to what the hold has, not to what is free,
/// so a player who asks for goods a room has called and not loaded is told why by the kernel's refusal
/// rather than finding the stepper stopped short for no reason it gives (task 11 addendum, item 6).
/// Built once and refreshed per snapshot, as <see cref="PadControls"/> is; any change of item or amount
/// disarms the press.
/// </para>
/// </summary>
public sealed partial class EjectControls : VBoxContainer
{
    private readonly ShellContext _context;
    private readonly OptionButton _item;
    private readonly SpinBox _amount;
    private readonly Button _eject;
    private readonly Label _feedback;
    private readonly ConfirmGate _gate = new();

    private List<ItemId> _items = new();
    private bool _syncing;

    public EjectControls(ShellContext context)
    {
        _context = context;
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        AddChild(ShellTheme.Text("EJECT", ShellTheme.Caption));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(row);

        _item = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FocusMode = FocusModeEnum.None };
        _item.ItemSelected += _ =>
        {
            Disarm();
            _syncing = true;
            _amount!.Value = 1;
            _syncing = false;
        };
        row.AddChild(_item);

        _amount = new SpinBox { MinValue = 1, Step = 1, CustomMinimumSize = new Vector2(110, 0), UpdateOnTextChanged = false };
        _amount.ValueChanged += _ =>
        {
            if (!_syncing)
            {
                Disarm();
            }
        };
        row.AddChild(_amount);

        _eject = new Button
        {
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        ShellTheme.ApplyGlass(_eject);
        _eject.Pressed += OnEjectPressed;
        AddChild(_eject);

        _feedback = new Label
        {
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Prose,
        };
        _feedback.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _feedback.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        AddChild(_feedback);
    }

    /// <summary>The item list is every item the hold has any of, in catalog order, rebuilt only when that set changes.</summary>
    public void Refresh(StorageState hold)
    {
        var present = hold.Items.Where(i => i.Amount > 0).ToList();
        var ids = present.Select(i => i.Id).ToList();
        if (!ids.SequenceEqual(_items))
        {
            var chosen = Chosen;
            _items = ids;
            _item.Clear();
            foreach (var id in ids)
            {
                _item.AddItem(Labels.Item(id));
            }

            var at = chosen is { } keep ? ids.IndexOf(keep) : -1;
            if (ids.Count > 0)
            {
                _item.Select(at >= 0 ? at : 0);
            }

            if (at < 0)
            {
                Disarm();
            }
        }

        Visible = ids.Count > 0;
        if (Chosen is not { } item)
        {
            return;
        }

        var stock = present.First(i => i.Id == item);
        var whole = System.Math.Max(1, stock.Amount / Units.MilliPerUnit);
        _syncing = true;
        _amount.MaxValue = whole;
        _amount.Suffix = Labels.UnitSuffix(item);
        _syncing = false;
        Relabel();
    }

    private ItemId? Chosen => _item.Selected >= 0 && _item.Selected < _items.Count ? _items[_item.Selected] : null;

    private long Quantity => (long)_amount.Value * Units.MilliPerUnit;

    private void OnEjectPressed()
    {
        if (Chosen is not { } item)
        {
            return;
        }

        if (!_gate.Press())
        {
            Relabel();
            return;
        }

        var refused = _context.Actions.Execute(new EjectStock(item, Quantity)) as CommandRefused;
        _feedback.Text = refused is null ? string.Empty : Labels.Refusal(refused);
        _feedback.Visible = refused is not null;
        Relabel();
    }

    private void Disarm()
    {
        _gate.Disarm();
        _feedback.Visible = false;
        Relabel();
    }

    /// <summary><c>EJECT 500 kg MATTER MIX</c>, and on the arming press its consequence after it.</summary>
    private void Relabel()
    {
        if (Chosen is not { } item)
        {
            _eject.Text = "EJECT";
            return;
        }

        var what = $"EJECT {Labels.Quantity(item, Quantity)} {Labels.Item(item)}";
        _eject.Text = _gate.Armed ? $"{what}: GONE FOR GOOD" : what;
        _eject.TooltipText = _eject.Text;
        _eject.AddThemeColorOverride("font_color", _gate.Armed ? ShellPalette.StateFault : ShellPalette.TextPrimary);
    }
}
