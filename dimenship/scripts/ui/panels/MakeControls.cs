using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What a factory or a reactor is asked to make, and the orders with work left in it
/// (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decisions 1 to 3): a picker, an amount, what
/// the order takes, MAKE HERE, and the queue the press adds to. Production was ordered on a tab of its own, from
/// where neither the vessel nor the facility's own work could be seen.
/// <para>
/// Every rule is <see cref="MakeHereModel"/>'s, which the shell keeps on <see cref="ShellContext.MakeHere"/>. Built
/// once, when the inspector mounts, and refreshed per snapshot, as <see cref="RoomControls"/> is.
/// </para>
/// </summary>
public sealed partial class MakeControls : VBoxContainer
{
    private const double MostUnits = 1_000_000;

    private readonly ShellContext _context;
    private readonly OptionButton _item;
    private readonly SpinBox _quantity;
    private readonly VBoxContainer _takes;
    private readonly Button _make;
    private readonly Label _empty;
    private readonly OrderCards _queue;

    private WorldSnapshot? _snapshot;
    private IReadOnlyList<MakeTarget> _offered = Array.Empty<MakeTarget>();
    private MakeTarget? _stepped;

    /// <summary>True while a refresh writes the controls, whose change signals are the player's requests.</summary>
    private bool _syncing;

    public MakeControls(ShellContext context)
    {
        _context = context;
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        var item = RoomControls.Row(this, "MAKE");
        _item = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FitToLongestItem = false };
        _item.ItemSelected += index => Ask(() => Model.Select((int)index));
        item.AddChild(_item);

        var quantity = RoomControls.Row(this, "QTY");
        _quantity = new SpinBox
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MaxValue = MostUnits,
            Alignment = HorizontalAlignment.Right,
            UpdateOnTextChanged = false,
        };
        _quantity.ValueChanged += value => Ask(() => Model.SetQuantity((long)Math.Round(value * Units.MilliPerUnit)));

        // Enter keeps the focus in the box, and Space, the pause key, would then go on typing into it.
        _quantity.GetLineEdit().TextSubmitted += _ => _quantity.GetLineEdit().ReleaseFocus();

        // The arrows are the box's own and give its text the focus; a click in the text never comes here.
        _quantity.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left })
            {
                _quantity.GetLineEdit().ReleaseFocus();
            }
        };
        quantity.AddChild(_quantity);

        _takes = RoomControls.Listing();
        AddChild(_takes);

        // It never takes the focus: a focused button is pressed by Space, which is the pause key.
        _make = new Button { FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyPrimary(_make);
        _make.Pressed += OnMakePressed;
        AddChild(_make);

        var head = RoomControls.Row(this, "QUEUE");
        head.GetChild<Label>(0).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var all = new Button { Text = "ALL ORDERS", FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(all);
        all.Pressed += () =>
        {
            context.Actions.SelectionChanged.Invoke(null);
            context.Actions.InspectRequested.Invoke();
        };
        head.AddChild(all);

        _empty = ShellTheme.Text("EMPTY", ShellTheme.Note);
        AddChild(_empty);
        _queue = new OrderCards(context, OrderCardRest.Jobs);
        AddChild(_queue);

        // A panel closed in the middle of the two seconds and opened again finishes them.
        SetProcess(Model.Queuing.Active);
    }

    /// <summary>Read off the context each time and never kept: a demo jump drops it with the world it speaks of.</summary>
    private MakeHereModel Model => _context.MakeHere ??= new MakeHereModel(
        kind => MakeTargets.For(ShellContent.Catalog, ShellLaunch.Scenario ?? ShellContent.DefaultVessel, kind, Labels.Item))
    {
        Planner = _context.PlanOrder,
        Placer = plan => _context.Actions.Execute(new PlaceOrder(plan)),
    };

    /// <summary>
    /// Brings the form and the queue in line with <paramref name="executor"/>. False, and nothing drawn, for a
    /// facility whose kind makes nothing to order.
    /// </summary>
    public bool Refresh(WorldSnapshot snapshot, ExecutorState executor)
    {
        _snapshot = snapshot;
        if (Model.Show(executor.Id, executor.Type))
        {
            // A selection made without the pointer on the graph (the status bar's) leaves the box its focus, and a
            // box being typed in is not written: it showed the last facility's 48 beside a reactor. What was typed
            // there was for the other facility, so leaving the box here asks nothing of this one.
            _syncing = true;
            _quantity.GetLineEdit().ReleaseFocus();
            _syncing = false;
        }

        if (Model.Targets.Count == 0)
        {
            return false;
        }

        Model.Refresh();
        Render();
        return true;
    }

    /// <summary>The selection changed, or the controls were hidden: the queue's open card closes and its cancel disarms.</summary>
    public void Reset() => _queue.Reset();

    /// <summary>Runs only while a press is being shown as QUEUING, in real time, so it ends in a paused game too.</summary>
    public override void _Process(double delta)
    {
        if (Model.Queuing.Advance(FrameClock.StepMs(delta)))
        {
            Render();
        }

        SetProcess(Model.Queuing.Active);
    }

    /// <summary>A change of what is asked, planned and drawn at once, because a paused game delivers no snapshot.</summary>
    private void Ask(Action change)
    {
        if (_syncing)
        {
            return;
        }

        change();
        Model.Refresh();
        Render(typed: true);
    }

    /// <summary>
    /// An amount typed and not submitted is taken first: the button leaves the box its focus, so without this
    /// 48 typed over 16 would order 16. The box then gives the focus up, as it does on Enter, or the next Space would
    /// be typed into it and not pause.
    /// </summary>
    private void OnMakePressed()
    {
        _quantity.Apply();
        _quantity.GetLineEdit().ReleaseFocus();
        Model.Place();
        SetProcess(Model.Queuing.Active);
        Render();
    }

    private void Render(bool typed = false)
    {
        if (_snapshot is not { } snapshot || Model.Facility is not { } facility)
        {
            return;
        }

        RenderAsked(typed);
        RenderTakes(snapshot, facility);

        var queuing = Model.Queuing.Active;
        _make.Text = queuing ? "QUEUING" : "MAKE HERE";
        _make.Disabled = queuing || Model.Plan is not { Refusal: null };

        var here = OrderList.At(OrderList.For(snapshot, ShellContent.Catalog), facility);
        _empty.Visible = here.Count == 0;
        _queue.Visible = here.Count > 0;
        _queue.Refresh(snapshot, here, here, facility, Model.Queuing.Order);
    }

    /// <summary>
    /// The picker and the amount. The items are set again only when the kind changes, or a snapshot would close the
    /// list under the pointer, and a refresh leaves the amount alone while the player is typing in it.
    /// <paramref name="typed"/> is the player's own change, which is always written back: 20 becomes 32.
    /// </summary>
    private void RenderAsked(bool typed)
    {
        _syncing = true;
        if (!ReferenceEquals(_offered, Model.Targets))
        {
            _offered = Model.Targets;
            _item.Clear();
            foreach (var target in _offered)
            {
                _item.AddItem(target.Label);
            }
        }

        if (_item.Selected != Model.Index)
        {
            _item.Select(Model.Index);
        }

        _item.TooltipText = Model.Target?.Label ?? string.Empty;
        var editing = !typed && _quantity.GetLineEdit().HasFocus();
        if (Model.Target is { } asked && !editing)
        {
            if (_stepped != asked)
            {
                _stepped = asked;
                var run = asked.PerRun / (double)Units.MilliPerUnit;
                _quantity.Step = asked.PerRun % Units.MilliPerUnit == 0 ? 1 : 0.01;
                _quantity.MinValue = run;
                _quantity.CustomArrowStep = run;
                _quantity.Suffix = Labels.UnitSuffix(asked.Item);
            }

            _quantity.Value = Model.Quantity / (double)Units.MilliPerUnit;
        }

        _syncing = false;
    }

    /// <summary>
    /// What the order takes and what else it makes, from the plan the button places (Decision 2), one wrapping line
    /// each. The labels are reused while the count holds.
    /// </summary>
    private void RenderTakes(WorldSnapshot snapshot, ExecutorId facility)
    {
        var lines = Takes(snapshot, facility).ToList();
        if (_takes.GetChildCount() != lines.Count)
        {
            ShellTheme.Clear(_takes);
            foreach (var _ in lines)
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
                line.AddChild(new IconSlot(IconSlot.RowSize, ShellPalette.TextDim) { SizeFlagsVertical = SizeFlags.ShrinkBegin });
                var words = ShellTheme.Text(string.Empty, ShellTheme.Caption);
                words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                line.AddChild(words);
                _takes.AddChild(line);
            }
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var line = _takes.GetChild(i);
            var icon = line.GetChild<IconSlot>(0);
            if (lines[i].Item is { } item)
            {
                icon.SetIcon("item", item.Value);
            }
            else
            {
                icon.Clear();
            }

            var words = line.GetChild<Label>(1);
            words.Text = lines[i].Words;
            words.AddThemeColorOverride("font_color", lines[i].Colour);
        }
    }

    private IEnumerable<(ItemId? Item, string Words, Color Colour)> Takes(WorldSnapshot snapshot, ExecutorId facility)
    {
        if (Model.Plan is { } plan)
        {
            foreach (var raw in plan.Raws)
            {
                yield return (raw.Item,
                    $"{Labels.Quantity(raw.Item, raw.Needed)} {Labels.Item(raw.Item)} · {WaitText.Raw(raw, plan, ShellContent.Catalog)}",
                    raw.Source is RawSource.MineOrWait or RawSource.MineOnly ? ShellPalette.StateWarn : ShellPalette.TextDim);
            }

            // A raw material's line already says what storage has of it.
            foreach (var use in plan.Uses.Where(u => plan.Raws.All(r => r.Item != u.Item)))
            {
                yield return (use.Item, $"{Labels.Quantity(use.Item, use.Quantity)} {Labels.Item(use.Item)} · IN STORAGE", ShellPalette.TextDim);
            }

            foreach (var shortage in plan.Shortages)
            {
                yield return (shortage.Item, $"WILL WAIT FOR {Labels.Quantity(shortage.Item, shortage.Quantity)} {Labels.Item(shortage.Item)}", ShellPalette.StateWarn);
            }

            foreach (var job in plan.Jobs.Where(j => j.Room != facility))
            {
                var output = ShellContent.Catalog.Schematics.Get(job.Schematic).Output;
                var room = snapshot.Executors.FirstOrDefault(e => e.Id == job.Room)?.Label ?? job.Room.Value;
                yield return (output.Item, $"ALSO MAKES {Labels.Pieces(job.Runs * output.Quantity, output.Item)} · {room.ToUpperInvariant()}", ShellPalette.TextDim);
            }

            foreach (var warning in WaitText.Warnings(plan, snapshot, ShellContent.Catalog))
            {
                yield return (null, warning, ShellPalette.StateWarn);
            }

            if (plan.Refusal is { } refusal)
            {
                yield return (null, $"REFUSED: {refusal}", ShellPalette.StateFault);
            }
        }

        if (Model.Refused is { } refused && refused != Model.Plan?.Refusal)
        {
            yield return (null, $"REFUSED: {refused}", ShellPalette.StateFault);
        }

        if (Model.Replanned)
        {
            yield return (null, "THE VESSEL CHANGED SINCE THIS WAS SHOWN. PRESS AGAIN TO ORDER THIS.", ShellPalette.StateWarn);
        }
    }
}
