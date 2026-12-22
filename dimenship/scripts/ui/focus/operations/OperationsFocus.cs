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
/// The Operations view (room programs spec, "What the player sees" and Decisions 2 and 3): the orders in
/// rank order on the left, each with its jobs and how many each has made, and the composer that writes a
/// new one on the right.
/// <para>
/// <b>This is not a concept mock.</b> Unlike <see cref="ProgramsFocus"/> and <see cref="LoadoutsFocus"/>
/// it calls into the running kernel: the composer plans through <see cref="ShellContext.PlanOrder"/>
/// (bound to <see cref="SimulationDriver.PlanOrder"/>) and places, ranks, holds and cancels through
/// <see cref="ShellActions.Execute"/>. Every rule is a model's or the kernel's: the composer's state is
/// <see cref="OrderComposerModel"/>, the list is <see cref="OrderList"/>, the warnings are
/// <see cref="WaitText.Warnings"/> and a refusal is the kernel's sentence. This view lays them out.
/// </para>
/// <para>
/// <b>What it deliberately does not offer.</b> An order placed keeps its jobs, their rooms and its
/// quantity: there is no amend, no move, no priority and no line picker, not even disabled (the plan's
/// addendum, item 8). Before approval the player chooses the quantity and each job's room, and nothing
/// else; a room left alone is the one the planner picked.
/// </para>
/// <para>
/// The panel identifier stays <c>processes</c> although the view is titled Operations, because the
/// identifier is written into saved layout files.
/// </para>
/// </summary>
public sealed partial class OperationsFocus : PanelBase
{
    private ShellContext? _context;
    private WorldSnapshot? _lastSnapshot;

    /// <summary>The composer's state and rules. Everything else here is a widget over it or over the snapshot.</summary>
    private OrderComposerModel _model = null!;

    // ---- The order list -------------------------------------------------------------------------
    private ScrollContainer _orderScroll = null!;
    private VBoxContainer _orderListBody = null!;
    private Label _noOrders = null!;
    private Label _listRefusal = null!;
    private readonly Dictionary<OrderId, OrderCard> _cards = new();
    /// <summary>
    /// The armed CANCEL, armed for an order and for whether cancelling it scraps a run
    /// (<see cref="OrderList.CancelScrapsARun"/>): a run starting or finishing under an armed CANCEL changes
    /// what the second press would cost, so it disarms (task 11 fix round 1, items 3 and 6).
    /// </summary>
    private readonly SubjectGate<(OrderId, bool)> _cancelGate = new();

    /// <summary>
    /// The order the inspector's VIEW ORDER asked to see, outlined until the player presses another card
    /// or touches the composer (fix round 1, item 1).
    /// </summary>
    private OrderId? _highlighted;

    /// <summary>Scroll to the highlighted card once, when it is first drawn, and never again: every snapshot did.</summary>
    private bool _scrollToHighlight;

    // ---- The composer ---------------------------------------------------------------------------
    private Button _buildToggle = null!;
    private Button _produceToggle = null!;
    private Control _buildTargetRow = null!;
    private OptionButton _buildTarget = null!;
    private Control _produceTargetRow = null!;
    private OptionButton _produceTarget = null!;
    private SpinBox _quantity = null!;
    private Control _capabilityRow = null!;
    private Label _capability = null!;
    private VBoxContainer _jobsBody = null!;
    private PanelContainer _rawsBox = null!;
    private VBoxContainer _rawsBody = null!;
    private PanelContainer _usesBox = null!;
    private VBoxContainer _usesBody = null!;
    private VBoxContainer _warningsBody = null!;
    private Label _refusal = null!;
    private Button _approve = null!;
    private Button _discard = null!;

    /// <summary>The job rows, kept while the plan's recipes stay the same so an open room picker is not rebuilt under the cursor.</summary>
    private readonly List<JobRow> _jobRows = new();

    public override PanelId Id => ShellRoot.ProcessesId;

    public override string Title => "Operations";

    public override void _Ready()
    {
        _model = new OrderComposerModel(
            ComposerTargets.Build(ShellContent.Catalog, ShellContent.DefaultVessel),
            ComposerTargets.Produce(ShellContent.Catalog, ShellContent.DefaultVessel, Labels.Item));

        var outer = new HSplitContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(outer);

        outer.AddChild(BuildOrderList());
        outer.AddChild(BuildComposer());

        ApplyModeChrome();
        UpdateTargetVisibility();
    }

    /// <summary>
    /// Binds the model to the kernel, puts back the composer as it was left (UX-01), and consumes
    /// <see cref="ShellContext.PendingOperationsTarget"/> (read once, then cleared). Controls are set
    /// without their change signals, because each handler is a change of what is asked and would unlock
    /// an order just placed.
    /// </summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;
        _model.Planner = context.PlanOrder;
        _model.Placer = plan => context.Actions.Execute(new PlaceOrder(plan));

        if (context.OperationsComposer is { } kept)
        {
            _model.FromState(kept);
        }

        if (context.PendingOperationsTarget is { } pending)
        {
            context.PendingOperationsTarget = null;
            if (pending.Order is { } order)
            {
                _highlighted = order;
                _scrollToHighlight = true;
            }
            else if (pending.BuildTarget is { } facility)
            {
                _model.OpenBuild(facility);
            }
        }

        SyncControls();
    }

    /// <summary>Parks the composer for the next mount (UX-01).</summary>
    public override void OnUnmount()
    {
        if (_context is not null)
        {
            _context.OperationsComposer = _model.ToState();
        }
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        RefreshOrderList(snapshot);
        RefreshComposer();
    }

    // ---- The order list ---------------------------------------------------------------------------

    private Control BuildOrderList()
    {
        var column = new VBoxContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(340, 0),
        };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        column.AddChild(ShellTheme.Text("ORDERS", ShellTheme.Caption));
        column.AddChild(ShellTheme.Divider());

        _listRefusal = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Caption,
            Visible = false,
        };
        _listRefusal.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        column.AddChild(_listRefusal);

        _orderScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(_orderScroll);

        _orderListBody = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _orderListBody.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        _orderScroll.AddChild(_orderListBody);

        _noOrders = ShellTheme.Text("NO ORDERS YET", ShellTheme.Note);
        _orderListBody.AddChild(_noOrders);

        return column;
    }

    /// <summary>
    /// Brings the cards in line with <see cref="OrderList.For"/>: one card per unfinished order, in rank
    /// order, recycled by order id so a button under the cursor survives a tick. A card whose order
    /// finished or was cancelled goes, and so does an armed CANCEL for it.
    /// </summary>
    private void RefreshOrderList(WorldSnapshot snapshot)
    {
        var rows = OrderList.For(snapshot, ShellContent.Catalog);
        var live = rows.Select(r => r.Id).ToHashSet();

        foreach (var gone in _cards.Keys.Where(id => !live.Contains(id)).ToList())
        {
            _cards[gone].Root.QueueFree();
            _cards.Remove(gone);
        }

        // The armed CANCEL follows what its second press would do: gone with its order, and disarmed when
        // the order's Scrap warning would change.
        if (_cancelGate.ArmedFor(out var armed))
        {
            if (!live.Contains(armed.Item1))
            {
                _cancelGate.Disarm();
            }
            else
            {
                _cancelGate.See((armed.Item1, OrderList.CancelScrapsARun(snapshot, ShellContent.Catalog, armed.Item1)));
            }
        }

        _noOrders.Visible = rows.Count == 0;
        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (!_cards.TryGetValue(row.Id, out var card))
            {
                card = NewCard(row.Id);
                _cards[row.Id] = card;
                _orderListBody.AddChild(card.Root);
            }

            _orderListBody.MoveChild(card.Root, i + 1);
            Fill(card, row, last: i == rows.Count - 1, snapshot);
        }

        if (_scrollToHighlight && _highlighted is { } highlighted && _cards.ContainsKey(highlighted))
        {
            _scrollToHighlight = false;
            _ = ScrollToHighlightNextFrame(highlighted);
        }
    }

    /// <summary>
    /// The one scroll to a highlighted order, a process frame after its card was made. A card added this
    /// frame has no size or place until its containers sort, at the end of the frame, and
    /// <c>EnsureControlVisible</c> on it then scrolled nowhere (task 11 fix round 2): a deferred call in the
    /// same frame was too early, and nothing tried again. It scrolls once, only if the panel is still in the
    /// tree (a view change frees it), the order is still highlighted and its card still stands.
    /// </summary>
    private async System.Threading.Tasks.Task ScrollToHighlightNextFrame(OrderId order)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this) || !IsInsideTree() || _highlighted != order
            || !_cards.TryGetValue(order, out var card) || !IsInstanceValid(card.Root))
        {
            return;
        }

        _orderScroll.EnsureControlVisible(card.Root);
    }

    private OrderCard NewCard(OrderId id)
    {
        var root = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var body = new VBoxContainer();
        body.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        root.AddChild(body);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        body.AddChild(head);

        var name = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ClipText = true,
            ThemeTypeVariation = ShellTheme.Strong,
        };
        head.AddChild(name);

        var progress = new Label { ThemeTypeVariation = ShellTheme.Value };
        head.AddChild(progress);

        var status = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Caption,
        };
        body.AddChild(status);

        var jobs = new VBoxContainer();
        jobs.AddThemeConstantOverride("separation", 0);
        body.AddChild(jobs);

        var buttons = new HBoxContainer();
        buttons.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        body.AddChild(buttons);

        var card = new OrderCard(id, root, name, progress, status, jobs,
            CardButton("UP"), CardButton("DOWN"), CardButton("HOLD"),
            new ConfirmRow { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        buttons.AddChild(card.Up);
        buttons.AddChild(card.Down);
        buttons.AddChild(card.Hold);
        buttons.AddChild(card.Cancel);

        card.Up.Pressed += () => Rank(card, -1);
        card.Down.Pressed += () => Rank(card, +1);
        card.Hold.Pressed += () =>
        {
            CardPressed(card);
            _cancelGate.Disarm();
            Issue(card.Held ? new ReleaseOrder(card.Id) : new HoldOrder(card.Id));
        };
        card.Cancel.Pressed += () => PressCancel(card);
        card.Cancel.BackPressed += () =>
        {
            _cancelGate.Disarm();
            if (_lastSnapshot is { } snapshot)
            {
                RefreshOrderList(snapshot);
            }
        };
        return card;
    }

    private static Button CardButton(string text)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(button);
        return button;
    }

    private void Fill(OrderCard card, OrderRow row, bool last, WorldSnapshot snapshot)
    {
        card.Place = row.Place;
        card.Held = row.Held;
        card.Name.Text = row.Name;
        card.Name.TooltipText = row.Name;
        card.Progress.Text = $"{Labels.ShortQuantity(row.Goal.Item, row.Done)} / {Labels.ShortQuantity(row.Goal.Item, row.Goal.Quantity)}";
        card.Status.Text = row.Status;
        card.Status.AddThemeColorOverride("font_color", StatusColour(row));
        card.Root.AddThemeStyleboxOverride("panel", ShellTheme.Block(ShellPalette.BgGlass, highlighted: row.Id == _highlighted));

        FillJobs(card.Jobs, row.Jobs);

        var armed = _cancelGate.ArmedFor(out var subject) && subject.Item1 == row.Id;
        card.Up.Visible = !armed;
        card.Down.Visible = !armed;
        card.Hold.Visible = !armed;
        card.Up.Disabled = row.Place == 0;
        card.Down.Disabled = last;
        card.Hold.Text = row.Held ? "RELEASE" : "HOLD";
        card.Cancel.Refresh(
            "CANCEL ORDER",
            "CONFIRM CANCEL",
            armed,
            cost: armed ? OrderList.CancelCost(snapshot, ShellContent.Catalog, row.Id) : null,
            resting: CommandLook.Secondary);
    }

    /// <summary>
    /// An order's jobs, one line each: what it makes and in which room, how many runs of how many, and
    /// <c>← NOW</c> on the one a room is working. The labels are reused while the count holds.
    /// </summary>
    private static void FillJobs(VBoxContainer body, IReadOnlyList<OrderJobRow> jobs)
    {
        if (body.GetChildCount() != jobs.Count)
        {
            ShellTheme.Clear(body);
            foreach (var _ in jobs)
            {
                var line = new HBoxContainer();
                line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
                line.AddChild(new Label
                {
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                    ClipText = true,
                    ThemeTypeVariation = ShellTheme.Caption,
                });
                line.AddChild(new Label { ThemeTypeVariation = ShellTheme.Value });
                var now = ShellTheme.Text("← NOW", ShellTheme.Caption);
                now.AddThemeColorOverride("font_color", ShellPalette.StateOk);
                line.AddChild(now);
                body.AddChild(line);
            }
        }

        for (var i = 0; i < jobs.Count; i++)
        {
            var job = jobs[i];
            var line = body.GetChild(i);
            var what = line.GetChild<Label>(0);
            what.Text = $"{Labels.Job(job.Schematic)} · {job.RoomLabel.ToUpperInvariant()}";
            what.TooltipText = $"{Labels.Recipe(job.Schematic)} · {job.RoomLabel.ToUpperInvariant()}";
            line.GetChild<Label>(1).Text = $"{job.Made}/{job.Runs}";
            line.GetChild<Label>(2).Visible = job.Now;
        }
    }

    /// <summary>Held reads as routine and waiting as a warning (UX-04's colour vocabulary); making and delivering are working.</summary>
    private static Color StatusColour(OrderRow row) =>
        row.Held ? ShellPalette.TextPrimary
        : row.Status.StartsWith("WAITING", StringComparison.Ordinal) ? ShellPalette.StateWarn
        : ShellPalette.StateOk;

    private void Rank(OrderCard card, int by)
    {
        CardPressed(card);
        _cancelGate.Disarm();
        Issue(new RankOrder(card.Id, card.Place + by));
    }

    /// <summary>
    /// CANCEL ORDER arms on its first press, saying what the second will cost (<see cref="OrderList.CancelCost"/>),
    /// and cancels on the second, only if that cost is still what it said. A press on another order's
    /// CANCEL ORDER moves the arming there rather than cancelling either. It takes two presses even when it
    /// costs nothing: the card goes and the next one slides up under the pointer, so with one press a
    /// double-click would cancel two orders.
    /// </summary>
    private void PressCancel(OrderCard card)
    {
        CardPressed(card);
        if (_lastSnapshot is not { } snapshot)
        {
            return;
        }

        if (_cancelGate.Press((card.Id, OrderList.CancelScrapsARun(snapshot, ShellContent.Catalog, card.Id))))
        {
            Issue(new CancelOrder(card.Id));
        }

        RefreshOrderList(_lastSnapshot);
    }

    /// <summary>A press on a card other than the highlighted one lets the highlight go.</summary>
    private void CardPressed(OrderCard card)
    {
        if (_highlighted is { } highlighted && highlighted != card.Id)
        {
            _highlighted = null;
        }
    }

    /// <summary>
    /// Any change in the composer: the highlight goes and an armed CANCEL disarms, because the player has
    /// moved on from both. The list is redrawn when either changed.
    /// </summary>
    private void ComposerTouched()
    {
        var changed = _highlighted is not null | _cancelGate.Disarm();
        _highlighted = null;
        if (changed && _lastSnapshot is { } snapshot)
        {
            RefreshOrderList(snapshot);
        }
    }

    /// <summary>Sends one command, and shows the kernel's refusal above the list until the next command.</summary>
    private void Issue(Command command)
    {
        if (_context is null)
        {
            return;
        }

        var result = _context.Actions.Execute(command);
        _listRefusal.Visible = result is CommandRefused;
        _listRefusal.Text = result is CommandRefused refused ? Labels.Refusal(refused) : string.Empty;
    }

    // ---- The composer -----------------------------------------------------------------------------

    private Control BuildComposer()
    {
        var column = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        column.AddChild(ShellTheme.Text("NEW ORDER", ShellTheme.Caption));
        column.AddChild(ModeToggle());

        _buildTargetRow = BuildTargetRow();
        column.AddChild(_buildTargetRow);
        _produceTargetRow = ProduceTargetRow();
        column.AddChild(_produceTargetRow);

        var (capabilityRow, capability) = WrappedRow("CAPABILITY GAINED");
        _capabilityRow = capabilityRow;
        _capability = capability;
        column.AddChild(capabilityRow);

        column.AddChild(ShellTheme.Divider());

        // Scrolled, so a long job list never pushes APPROVE off the panel at the smallest window.
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);

        var sections = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sections.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        scroll.AddChild(sections);

        sections.AddChild(BoxSection.Create("ORDERED WORK", out _jobsBody));
        _rawsBox = BoxSection.Create("RAW MATERIALS", out _rawsBody);
        sections.AddChild(_rawsBox);
        _usesBox = BoxSection.Create("FROM STORAGE", out _usesBody);
        sections.AddChild(_usesBox);
        sections.AddChild(BoxSection.Create("WARNINGS", out _warningsBody));

        _refusal = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Caption,
            Visible = false,
        };
        sections.AddChild(_refusal);

        column.AddChild(ApproveRow());
        return column;
    }

    private Control ModeToggle()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        row.AddChild(ShellTheme.Text("MODE:", ShellTheme.Caption));

        _buildToggle = CardButton("BUILD");
        _buildToggle.Pressed += () => SetMode(true);
        row.AddChild(_buildToggle);

        _produceToggle = CardButton("PRODUCE");
        _produceToggle.Pressed += () => SetMode(false);
        row.AddChild(_produceToggle);
        return row;
    }

    private void SetMode(bool build)
    {
        ComposerTouched();
        if (!_model.SetMode(build))
        {
            return;
        }

        ApplyModeChrome();
        UpdateTargetVisibility();
        RefreshComposer();
    }

    /// <summary>Selection is a border colour, the rule every tab in the shell follows: growth would shift the row.</summary>
    private void ApplyModeChrome()
    {
        _buildToggle.AddThemeStyleboxOverride("normal", ShellTheme.Block(ShellPalette.BgGlass, highlighted: _model.BuildMode));
        _buildToggle.AddThemeColorOverride("font_color", _model.BuildMode ? ShellPalette.TextTitle : ShellPalette.TextDim);
        _produceToggle.AddThemeStyleboxOverride("normal", ShellTheme.Block(ShellPalette.BgGlass, highlighted: !_model.BuildMode));
        _produceToggle.AddThemeColorOverride("font_color", !_model.BuildMode ? ShellPalette.TextTitle : ShellPalette.TextDim);
    }

    private void UpdateTargetVisibility()
    {
        _buildTargetRow.Visible = _model.BuildMode;
        _produceTargetRow.Visible = !_model.BuildMode;
        _capabilityRow.Visible = _model.BuildMode;
    }

    private Control BuildTargetRow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        row.AddChild(ShellTheme.Text("SLOT:", ShellTheme.Caption));

        _buildTarget = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        PopulateBuildOptions();
        _buildTarget.ItemSelected += index =>
        {
            ComposerTouched();
            _model.SelectBuildTarget((int)index);
            RefreshComposer();
        };
        row.AddChild(_buildTarget);
        return row;
    }

    private Control ProduceTargetRow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        row.AddChild(ShellTheme.Text("MAKE:", ShellTheme.Caption));

        _produceTarget = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        foreach (var target in _model.ProduceTargets)
        {
            _produceTarget.AddItem(target.Label.ToUpperInvariant());
        }

        if (_model.ProduceTargets.Count == 0)
        {
            _produceTarget.AddItem("NOTHING UNLOCKED");
            _produceTarget.Disabled = true;
        }

        _produceTarget.ItemSelected += index =>
        {
            ComposerTouched();
            _model.SelectProduceTarget((int)index);
            _quantity.Suffix = QuantitySuffix();
            RefreshComposer();
        };
        row.AddChild(_produceTarget);

        row.AddChild(ShellTheme.Text("QTY:", ShellTheme.Caption));
        _quantity = new SpinBox
        {
            MinValue = 1,
            MaxValue = 1_000_000,
            Step = 1,
            Value = _model.QuantityUnits,
            CustomMinimumSize = new Vector2(96, 0),
            Suffix = QuantitySuffix(),
            UpdateOnTextChanged = false,
        };
        _quantity.ValueChanged += amount =>
        {
            ComposerTouched();
            _model.SetQuantity((long)amount);
            RefreshComposer();
        };
        row.AddChild(_quantity);
        return row;
    }

    private string QuantitySuffix() =>
        _model.SelectedProduceTarget is { } target ? Labels.UnitSuffix(target.Item) : string.Empty;

    private Control ApproveRow()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        row.AddChild(new Label
        {
            Text = "A NEW ORDER JOINS THE BOTTOM OF THE LIST",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ClipText = true,
            ThemeTypeVariation = ShellTheme.Caption,
        });

        _discard = new Button { Text = "DISCARD", FocusMode = FocusModeEnum.None };
        ShellTheme.ApplySecondary(_discard);
        _discard.Pressed += OnDiscardPressed;
        row.AddChild(_discard);

        _approve = new Button { Text = "APPROVE", Disabled = true };
        ShellTheme.ApplyPrimary(_approve);
        _approve.Pressed += OnApprovePressed;
        row.AddChild(_approve);
        return row;
    }

    /// <summary>
    /// Places the order through <see cref="OrderComposerModel.Approve"/>, which plans again first and,
    /// when the world moved since the plan was shown, shows the new plan and places nothing on this press.
    /// </summary>
    private void OnApprovePressed()
    {
        ComposerTouched();
        _model.Approve();
        Render();
    }

    /// <summary>Resets the composer and puts the pickers back to their first entries, without their signals.</summary>
    private void OnDiscardPressed()
    {
        ComposerTouched();
        _model.Discard();
        SyncControls();
    }

    /// <summary>Sets every control to what the model holds, raising none of their change signals.</summary>
    private void SyncControls()
    {
        ApplyModeChrome();
        UpdateTargetVisibility();
        PopulateBuildOptions();
        if (_model.ProduceTargets.Count > 0)
        {
            _produceTarget.Select(Math.Clamp(_model.ProduceIndex, 0, _model.ProduceTargets.Count - 1));
        }

        _quantity.SetValueNoSignal(_model.QuantityUnits);
        _quantity.Suffix = QuantitySuffix();
        RefreshComposer();
    }

    /// <summary>The model brought up to date with the last snapshot, then drawn; the slot picker is rebuilt only when its list changed.</summary>
    private void RefreshComposer()
    {
        if (_model.Refresh(_lastSnapshot))
        {
            PopulateBuildOptions();
        }

        Render();
    }

    private void Render()
    {
        _capability.Text = _model.SelectedBuildTarget?.Purpose ?? "—";
        var plan = _model.Plan;
        var snapshot = _lastSnapshot;

        RenderJobs(plan, snapshot);

        ShellTheme.Clear(_rawsBody);
        ShellTheme.Clear(_usesBody);
        ShellTheme.Clear(_warningsBody);
        _rawsBox.Visible = plan is { Raws.Count: > 0 };
        _usesBox.Visible = true;
        if (plan is null || snapshot is null)
        {
            _usesBody.AddChild(ShellTheme.Text("—", ShellTheme.Note));
            _warningsBody.AddChild(ShellTheme.Text("—", ShellTheme.Note));
            _refusal.Visible = false;
            _approve.Disabled = true;
            return;
        }

        foreach (var raw in plan.Raws)
        {
            _rawsBody.AddChild(BoxSection.Row(Labels.Item(raw.Item), Labels.Quantity(raw.Item, raw.Needed)));
            var source = new Label
            {
                Text = WaitText.Raw(raw, plan, ShellContent.Catalog),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Right,
                ThemeTypeVariation = ShellTheme.Caption,
            };
            if (raw.Source is RawSource.MineOrWait or RawSource.MineOnly)
            {
                source.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
            }

            _rawsBody.AddChild(source);
        }

        // A raw material's line above says what storage has of it, so it is not listed a second time.
        var uses = plan.Uses.Where(u => plan.Raws.All(r => r.Item != u.Item)).ToList();
        _usesBox.Visible = uses.Count > 0 || plan.Raws.Count == 0;
        foreach (var use in uses)
        {
            _usesBody.AddChild(BoxSection.Row(Labels.Item(use.Item), Labels.Quantity(use.Item, use.Quantity)));
        }

        if (plan.Uses.Count == 0)
        {
            _usesBody.AddChild(ShellTheme.Text("NOTHING", ShellTheme.Note));
        }

        var warnings = WaitText.Warnings(plan, snapshot, ShellContent.Catalog);
        foreach (var warning in warnings)
        {
            var line = new Label
            {
                Text = warning,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                ThemeTypeVariation = ShellTheme.Caption,
            };
            line.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
            _warningsBody.AddChild(line);
        }

        if (warnings.Count == 0)
        {
            _warningsBody.AddChild(ShellTheme.Text("NONE", ShellTheme.Note));
        }

        // The kernel's words, as it worded them (ruling R26): the planner's refusal, or the one placing met.
        var refusal = plan.Refusal ?? _model.Refused;
        _refusal.Visible = refusal is not null || _model.Replanned || _model.ApproveLocked;
        _refusal.Text = refusal is not null ? $"REFUSED: {refusal}"
            : _model.Replanned ? "THE VESSEL CHANGED SINCE THIS PLAN WAS SHOWN. THIS IS THE PLAN NOW: APPROVE AGAIN TO PLACE IT."
            : _model.ApproveLocked ? "PLACED. CHANGE WHAT IS ASKED TO ORDER AGAIN."
            : string.Empty;
        _refusal.AddThemeColorOverride("font_color",
            refusal is not null ? ShellPalette.StateFault : _model.Replanned ? ShellPalette.StateWarn : ShellPalette.TextDim);

        _approve.Disabled = _model.ApproveLocked || plan.Refusal is not null;
    }

    /// <summary>
    /// The plan's jobs, makers first, each with what it runs and a picker of the rooms that can run it,
    /// set to the room the plan has it in: the planner's pick until the player makes their own. The rows
    /// are kept while the recipes stay the same, so a picker the player has open is not rebuilt under them.
    /// </summary>
    private void RenderJobs(OrderPlan? plan, WorldSnapshot? snapshot)
    {
        // A room picker whose list the player has open is not touched, not even re-selected, until it
        // closes: a snapshot every tick moved the selection under the cursor (fix round 1, item 9).
        if (_jobRows.Any(r => r.Picker.GetPopup().Visible))
        {
            return;
        }

        var jobs = plan?.Jobs ?? Array.Empty<PlannedJob>();
        if (snapshot is null || !jobs.Select(j => j.Schematic).SequenceEqual(_jobRows.Select(r => r.Recipe))
            || jobs.Any(j => !RoomOptions(j, snapshot).SequenceEqual(_jobRows.First(r => r.Recipe == j.Schematic).Rooms)))
        {
            ShellTheme.Clear(_jobsBody);
            _jobRows.Clear();
            if (snapshot is not null)
            {
                foreach (var job in jobs)
                {
                    _jobRows.Add(NewJobRow(job, snapshot));
                }
            }
        }

        if (jobs.Count == 0)
        {
            ShellTheme.Clear(_jobsBody);
            _jobsBody.AddChild(ShellTheme.Text(plan is null ? "—" : "NONE: STORAGE COVERS IT", ShellTheme.Note));
            return;
        }

        foreach (var (job, row) in jobs.Zip(_jobRows))
        {
            row.What.Text = $"{Labels.Recipe(job.Schematic)} ×{job.Runs}";
            row.What.TooltipText = row.What.Text;
            var at = row.Rooms.IndexOf(job.Room);
            if (at >= 0 && row.Picker.Selected != at)
            {
                row.Picker.Select(at);
            }
        }
    }

    private static List<ExecutorId> RoomOptions(PlannedJob job, WorldSnapshot snapshot) =>
        ShellContent.Catalog.Schematics.TryGet(job.Schematic, out var recipe)
            ? OrderComposerModel.RoomsFor(recipe, snapshot).Select(e => e.Id).ToList()
            : new List<ExecutorId> { job.Room };

    private JobRow NewJobRow(PlannedJob job, WorldSnapshot snapshot)
    {
        var line = new VBoxContainer();
        line.AddThemeConstantOverride("separation", 0);
        var what = new Label
        {
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ClipText = true,
            ThemeTypeVariation = ShellTheme.Strong,
        };
        line.AddChild(what);

        var pick = new HBoxContainer();
        pick.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        pick.AddChild(ShellTheme.Text("ROOM:", ShellTheme.Caption));
        var picker = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, FocusMode = FocusModeEnum.None };
        var rooms = RoomOptions(job, snapshot);
        foreach (var room in rooms)
        {
            var label = snapshot.Executors.FirstOrDefault(e => e.Id == room)?.Label ?? room.Value;
            picker.AddItem(label.ToUpperInvariant());
        }

        var recipe = job.Schematic;
        picker.ItemSelected += index =>
        {
            ComposerTouched();
            _model.SetRoom(recipe, rooms[(int)index]);
            RefreshComposer();
        };
        pick.AddChild(picker);
        line.AddChild(pick);

        _jobsBody.AddChild(line);
        return new JobRow(recipe, rooms, what, picker);
    }

    /// <summary>Rebuilds the slot picker from the model's visible build targets, only when that list changed.</summary>
    private void PopulateBuildOptions()
    {
        _buildTarget.Clear();
        foreach (var target in _model.VisibleBuildTargets)
        {
            _buildTarget.AddItem(target.Label.ToUpperInvariant());
        }

        if (_model.VisibleBuildTargets.Count == 0)
        {
            _buildTarget.AddItem("NOTHING LEFT TO BUILD");
            _buildTarget.Disabled = true;
            return;
        }

        _buildTarget.Disabled = false;
        _buildTarget.Select(Math.Clamp(_model.BuildIndex, 0, _model.VisibleBuildTargets.Count - 1));
    }

    // ---- Helpers ----------------------------------------------------------------------------------

    /// <summary>A caption over a wrapping value, for a sentence such as a facility's purpose.</summary>
    private static (Control Row, Label Value) WrappedRow(string label)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        column.AddChild(ShellTheme.Text(label, ShellTheme.Caption));
        var value = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, ThemeTypeVariation = ShellTheme.Strong };
        column.AddChild(value);
        return (column, value);
    }

    /// <summary>One order's card in the list, kept across snapshots by its order's id.</summary>
    private sealed class OrderCard(
        OrderId id, PanelContainer root, Label name, Label progress, Label status, VBoxContainer jobs,
        Button up, Button down, Button hold, ConfirmRow cancel)
    {
        public OrderId Id { get; } = id;
        public PanelContainer Root { get; } = root;
        public Label Name { get; } = name;
        public Label Progress { get; } = progress;
        public Label Status { get; } = status;
        public VBoxContainer Jobs { get; } = jobs;
        public Button Up { get; } = up;
        public Button Down { get; } = down;
        public Button Hold { get; } = hold;
        public ConfirmRow Cancel { get; } = cancel;
        public int Place { get; set; }
        public bool Held { get; set; }
    }

    /// <summary>One job of the plan being written: its recipe, the rooms offered for it, and its two controls.</summary>
    private sealed record JobRow(SchematicId Recipe, List<ExecutorId> Rooms, Label What, OptionButton Picker);
}
