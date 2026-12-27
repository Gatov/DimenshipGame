using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Inspector;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What a factory or a reactor is asked to make, and the tasks it has
/// (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decisions 1 to 3): a picker, an amount, the runs
/// it comes to, what the order takes, MAKE HERE, and the queue the press adds to. Production was ordered on a tab of its own, from
/// where neither the vessel nor the facility's own work could be seen.
/// <para>
/// Every rule is <see cref="MakeHereModel"/>'s, which is parked, since the inspector is freed when the side panel changes. Built
/// once, when the inspector mounts, and refreshed per snapshot, as <see cref="RoomControls"/> is.
/// </para>
/// </summary>
public sealed partial class MakeControls : VBoxContainer
{
    private const double MostUnits = 1_000_000;

    private readonly ContentCatalog _catalog;
    private readonly MakeHereModel _model;
    private readonly OptionButton _item;
    private readonly AmountBox _quantity;
    private readonly VBoxContainer _takes;
    private readonly Button _make;
    private readonly OrderCards _queue;

    private WorldSnapshot? _snapshot;
    private IReadOnlyList<QueueLine> _tasks = Array.Empty<QueueLine>();
    private IReadOnlyList<MakeTarget> _offered = Array.Empty<MakeTarget>();
    private MakeTarget? _stepped;

    /// <summary>True while a refresh writes the controls, whose change signals are the player's requests.</summary>
    private bool _syncing;

    public MakeControls(ShellContext context)
    {
        _catalog = context.Catalog;
        // Kept for as long as the panel is: a demo jump drops the model and mounts the panel afresh.
        _model = context.Parked.Get(() => NewModel(context));
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        var item = RoomControls.Row(this, "MAKE");
        _item = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FitToLongestItem = false };
        _item.ItemSelected += index => Ask(() => _model.Select((int)index));
        item.AddChild(_item);

        var quantity = RoomControls.Row(this, "QTY");
        _quantity = new AmountBox
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            MaxValue = MostUnits,
            Alignment = HorizontalAlignment.Right,
        };
        _quantity.ValueChanged += value => Ask(() => _model.SetQuantity((long)Math.Round(value * Units.MilliPerUnit)));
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
        all.Pressed += () => context.Actions.SelectionChanged.Invoke(null);
        head.AddChild(all);

        _queue = new OrderCards(context, OrderCardRest.Jobs, "EMPTY");
        AddChild(_queue);
    }

    /// <summary>Of the context alone: the model outlives these controls, and a delegate that held them would keep a freed panel.</summary>
    private static MakeHereModel NewModel(ShellContext context) => new(
        (snapshot, machine) => MakeTargets.For(context.Catalog, snapshot, machine, Labels.Item),
        context.PlanOrder,
        plan => context.Actions.Execute(new PlaceOrder(plan)));

    /// <summary>
    /// A panel closed in the middle of the two seconds and opened again finishes them. Here and not in the
    /// constructor: Godot turns processing on at READY for any node that overrides <c>_Process</c>.
    /// </summary>
    public override void _Ready() => SetProcess(_model.Queuing.Active);

    /// <summary>
    /// Brings the form and the queue, <paramref name="tasks"/>, in line with <paramref name="executor"/>. False, and nothing
    /// drawn, for a facility whose kind makes nothing to order.
    /// </summary>
    public bool Refresh(WorldSnapshot snapshot, ExecutorState executor, IReadOnlyList<QueueLine> tasks)
    {
        _snapshot = snapshot;
        _tasks = tasks;
        if (_model.Show(snapshot, executor))
        {
            // A selection made without the pointer on the graph (the status bar's) leaves the box its focus, and a
            // box being typed in is not written: it showed the last facility's 48 beside a reactor. What was typed
            // there was for the other facility, so leaving the box here asks nothing of this one.
            _syncing = true;
            _quantity.Release();
            _syncing = false;
        }

        if (_model.Targets.Count == 0)
        {
            return false;
        }

        _model.Refresh();
        Render();
        return true;
    }

    /// <summary>The selection changed, or the controls were hidden: the queue's open card closes and its cancel disarms.</summary>
    public void Reset() => _queue.Reset();

    /// <summary>Runs only while a press is being shown as QUEUING, in real time, so it ends in a paused game too.</summary>
    public override void _Process(double delta)
    {
        if (_model.Queuing.Advance(FrameClock.StepMs(delta)))
        {
            Render();
        }

        SetProcess(_model.Queuing.Active);
    }

    /// <summary>A change of what is asked, planned and drawn at once, because a paused game delivers no snapshot.</summary>
    private void Ask(Action change)
    {
        if (_syncing)
        {
            return;
        }

        change();
        _model.Refresh();
        Render(typed: true);
    }

    /// <summary>
    /// An amount typed and not submitted is taken first: the button leaves the box its focus, so without this
    /// 48 typed over 16 would order 16.
    /// </summary>
    private void OnMakePressed()
    {
        _quantity.Commit();
        _model.Place();
        SetProcess(_model.Queuing.Active);
        Render();
    }

    private void Render(bool typed = false)
    {
        if (_snapshot is not { } snapshot || _model.Facility is not { } facility)
        {
            return;
        }

        RenderAsked(typed);
        RenderTakes(snapshot, facility);

        var queuing = _model.Queuing.Active;
        _make.Text = queuing ? "QUEUING" : "MAKE HERE";
        _make.Disabled = queuing || _model.Plan is not { Refusal: null };

        var here = OrderList.At(OrderList.For(snapshot, _catalog), facility);
        _queue.Refresh(snapshot, here, facility, _model.Queuing.Order, tasks: _tasks);
    }

    /// <summary>
    /// The picker and the amount. The items are set again only when the kind changes, or a snapshot would close the
    /// list under the pointer, and a refresh leaves the amount alone while the player is typing in it.
    /// <paramref name="typed"/> is the player's own change, which is always written back: 4.5 Components become 5.
    /// </summary>
    private void RenderAsked(bool typed)
    {
        _syncing = true;
        if (!ReferenceEquals(_offered, _model.Targets))
        {
            _offered = _model.Targets;
            _item.Clear();
            foreach (var target in _offered)
            {
                _item.AddItem(target.Label);
            }
        }

        if (_item.Selected != _model.Index)
        {
            _item.Select(_model.Index);
        }

        _item.TooltipText = _model.Target?.Label ?? string.Empty;
        var editing = !typed && _quantity.Typing;
        if (_model.Target is { } asked && !editing)
        {
            if (_stepped != asked)
            {
                _stepped = asked;
                // As fine as the least that can be made: a step coarser than it would round 0.025 kg up to two of them.
                _quantity.Step = asked.Lot % Units.MilliPerUnit == 0 ? 1 : asked.Lot % 10 == 0 ? 0.01 : 0.001;
                _quantity.MinValue = asked.Lot / (double)Units.MilliPerUnit;
                _quantity.CustomArrowStep = _model.Step / (double)Units.MilliPerUnit;
                _quantity.Suffix = Labels.UnitSuffix(asked.Item);
            }

            _quantity.Value = _model.Quantity / (double)Units.MilliPerUnit;
        }

        _syncing = false;
    }

    /// <summary>
    /// How the amount divides into runs and what limits one (batch size spec, Decision 10), then what the order takes and where
    /// that comes from, from the plan the button places (Decision 2), one wrapping line each. The labels are reused while the count holds.
    /// </summary>
    private void RenderTakes(WorldSnapshot snapshot, ExecutorId facility)
    {
        var lines = Takes(snapshot, facility).ToList();
        ShellTheme.Rows(_takes, lines.Count, static () =>
        {
            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            line.AddChild(new IconSlot(IconSlot.RowSize, ShellPalette.TextDim) { SizeFlagsVertical = SizeFlags.ShrinkBegin });
            var words = ShellTheme.Text(string.Empty, ShellTheme.Caption);
            words.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            words.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            line.AddChild(words);
            return line;
        });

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
            ShellTheme.Tint(words, lines[i].Colour);
        }
    }

    private IEnumerable<(ItemId? Item, string Words, Color Colour)> Takes(WorldSnapshot snapshot, ExecutorId facility)
    {
        foreach (var line in new[] { _model.Runs, _model.Most }.OfType<string>())
        {
            yield return (null, line, ShellPalette.TextDim);
        }

        if (_model.Plan is { } plan)
        {
            foreach (var taken in plan.Takes)
            {
                yield return (taken.Item,
                    $"{Labels.Amount(taken.Item, taken.Asked)} · {WaitText.Takes(taken, _catalog)}",
                    taken is { Lacked: > 0, BeingMade: false } ? ShellPalette.StateWarn : ShellPalette.TextDim);
            }

            // What the whole order loses (issue #98): only a reactor's job loses anything it can say.
            if (RecipeLoss.Total(plan.Job, _catalog) is { } lost)
            {
                yield return (null, lost, ShellPalette.TextDim);
            }

            foreach (var warning in WaitText.Warnings(plan, snapshot, _catalog))
            {
                yield return (null, warning, ShellPalette.StateWarn);
            }

            if (plan.Refusal is { } refusal)
            {
                yield return (null, Labels.Refusal(refusal), ShellPalette.StateFault);
            }
        }

        if (_model.Refused is { } refused && refused != _model.Plan?.Refusal)
        {
            yield return (null, Labels.Refusal(refused), ShellPalette.StateFault);
        }

        if (_model.Replanned)
        {
            yield return (null, "THE VESSEL CHANGED SINCE THIS WAS SHOWN. PRESS AGAIN TO ORDER THIS.", ShellPalette.StateWarn);
        }
    }
}
