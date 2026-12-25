using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The loadout composer: a template library on the left, the frame drawn with a box per socket in
/// the middle, and in the side zone a panel of its own (<see cref="LoadoutSidePanel"/>, issue #93):
/// the template's overview and the frames it could be built on, or, with a socket selected, the
/// fittings the socket accepts, each with the statistics of the one highlighted before it is taken.
/// <para>
/// <b>This is a concept mock.</b> It composes loadout templates and nothing builds them. There is
/// no robot, no socket storage, no refit, no production order and no persistence — a template
/// edited here changes nothing about the vessel, and closing the game forgets it. It exists to
/// answer one question before the system underneath it is designed: whether filling sockets against
/// a live rollup is a pleasant way to spend the time between missions.
/// </para>
/// <para>
/// One thing here is real. The build cost is compared against
/// <see cref="WorldSnapshot.Resources"/>, so the <i>held</i> column is the vessel's actual stock
/// and moves as it produces and spends. Everything else — frames, sockets, fittings, prices — is
/// invented, and <see cref="LoadoutCatalog"/> says so.
/// </para>
/// <para>
/// The two bot templates are the exception to "nothing builds them". They are <b>recipe-bound</b>
/// (<see cref="LoadoutDraft.Recipe"/>): locked against every edit but the evidence bot's tool
/// (<see cref="LoadoutDraft.OpenSocket"/>), costed from the factory's recipe
/// rather than from their frame and fittings, and ASSEMBLE places that recipe's order through
/// <see cref="ShellActions.Execute"/> as BUILD does. Locked in this view, at each entry point
/// that would change a template, so a picker never opens over a bill the factory sets.
/// </para>
/// <para>
/// The panel identifier stays <c>robotics</c> and so does the title: the identifier is written into
/// saved layout files, and the title is what <see cref="ShellRoot"/> orders the focus views by for
/// the <c>Ctrl+1..9</c> accelerators. Renaming either would move something a player has already
/// learned in exchange for nothing.
/// </para>
/// <para>
/// See <c>docs/superpowers/specs/2026-08-21-loadout-composer-mock-design.md</c>, including its
/// <i>Not built</i> list.
/// </para>
/// </summary>
public sealed partial class LoadoutsFocus : PanelBase
{
    /// <summary>
    /// Bounded, and per template. Undo is discarded when the selection changes for the reason
    /// <see cref="ProgramsFocus"/> gives: a player who edits three templates and expects Ctrl+Z to
    /// walk backwards across all three is expecting a document model this editor does not have.
    /// </summary>
    private const int UndoLimit = 64;

    private readonly List<LoadoutDraft> _templates = LoadoutLibrary.Create();
    private readonly List<LoadoutDraft> _undo = new();
    private readonly List<LoadoutDraft> _redo = new();

    private TemplateList _library = null!;
    private LoadoutStage _stage = null!;
    private RollupGrid _rollup = null!;
    private CostBox _cost = null!;
    private Label _name = null!;
    private Label _verdict = null!;
    private Label _frameName = null!;

    /// <summary>
    /// The panel lent to the side zone while this view is mounted, or null before
    /// <see cref="OnMount"/> and after <see cref="OnUnmount"/>: the zone frees it on reclaim, and a
    /// refresh reaching a freed panel would be an error after every view switch.
    /// </summary>
    private LoadoutSidePanel? _side;

    /// <summary>
    /// Whether the details drawer is open. Session-local by being static: the shell frees a focus
    /// view on every switch, and a drawer that closed itself each time the player looked away would
    /// be a preference nobody set. Deliberately not in <c>user://layout.json</c>, which describes
    /// zones and never a focus view's interior.
    /// </summary>
    private static bool _detailsOpen;

    private readonly VesselStock _stock = new();
    private LoadoutStrip _strip = null!;
    private PanelContainer _drawer = null!;
    private Label _caption = null!;
    private Button _queue = null!;

    /// <summary>
    /// ASSEMBLE's two presses. Any other selection disarms it, so a press armed on one bot can
    /// never confirm an order for another.
    /// </summary>
    private readonly ConfirmGate _assembleGate = new();

    /// <summary>
    /// The two seconds after an order in which ASSEMBLE reads QUEUING, as MAKE HERE does: the press is seen to have
    /// done something, and a double-click on CONFIRM ASSEMBLE cannot arm the next bot.
    /// </summary>
    private readonly QueuingHold _queuing = new();

    /// <summary>The planner's refusal of the last confirmed ASSEMBLE, shown until the selection changes.</summary>
    private string? _assembleRefusal;

    private ShellContext? _context;
    private WorldSnapshot? _snapshot;

    /// <summary>
    /// The plan of the selected bot's order, as the snapshot and the recipe it was planned for left
    /// it. HANGAR FULL and the cost readouts' sources both read it, and planning walks the world, so
    /// it is planned once per snapshot (the shell replaces the snapshot wholesale, and reference
    /// inequality is the change test) and once per recipe, never per frame.
    /// </summary>
    private (WorldSnapshot? Snapshot, string Recipe, OrderPlan Plan)? _orderPlan;

    /// <summary>The last <see cref="RecipeSupply"/> shown, so a snapshot that moves no source redraws nothing.</summary>
    private IReadOnlyList<InputSupply>? _supply;

    /// <summary>The template as it stood before the edit in progress. What an undo entry is made of.</summary>
    private LoadoutDraft? _baseline;
    private int _selected;

    /// <summary>
    /// Which socket is selected, or <see cref="NoSocket"/>: the box drawn with the selection border,
    /// the one <c>Delete</c> clears, and the one the side panel describes. Kept rather than derived,
    /// so all three read one value. Nothing is selected on entry, so the side panel opens on the
    /// template's fittings rather than on whichever socket happened to be first.
    /// </summary>
    private int _socket = NoSocket;

    private const int NoSocket = -1;

    private const string ConceptCaption = "CONCEPT — NOTHING IS BUILT FROM THIS";

    /// <summary>
    /// Where a recipe-bound template's concept caption goes: the bot is built, by the factory and
    /// from its recipe, so the concept line would be false beside ASSEMBLE.
    /// </summary>
    private const string LockedCaption = "FACTORY RECIPE · LOCKED";

    /// <summary>The same for the evidence bot, whose tool is the player's to change.</summary>
    private const string ToolCaption = "FACTORY RECIPE · THE TOOL CAN CHANGE";

    public override PanelId Id => ShellRoot.RoboticsId;

    public override string Title => "Robotics";

    private LoadoutDraft? Current =>
        _selected >= 0 && _selected < _templates.Count ? _templates[_selected] : null;

    /// <summary>
    /// True when the selected template is recipe-bound and so cannot change frame. What a socket holds has a lock of
    /// its own (<see cref="LoadoutDraft.CanFit"/>), which leaves the evidence bot's tool open.
    /// </summary>
    private bool Locked => Current?.RecipeBound == true;

    /// <summary>
    /// Takes the context ASSEMBLE commands through, and lends the side zone this view's
    /// <see cref="LoadoutSidePanel"/>. The context arrives after <c>_Ready</c> (<c>Zone.Show</c> adds
    /// the panel, then mounts it), which is why the button's handler reads it here and not at
    /// construction, and why the side panel is first filled here and not by <c>_Ready</c>'s
    /// <see cref="Select"/>.
    /// </summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;

        // The templates are made afresh with the view, and the fit is the session's.
        if (_templates.Find(t => t.Recipe == CameraFit.Bot.Value) is { } evidence)
        {
            evidence.Fitted[ToolSocket(evidence)] = context.Parked.Find<EvidenceSocket>()?.Tool;
            _baseline = Current?.Clone();
        }

        _side = new LoadoutSidePanel(_stock)
        {
            BackRequested = () => SelectSocket(NoSocket),
            FrameChosen = SwapFrame,
            FittingChosen = fitting => Choose(_socket, fitting),
        };

        context.Actions.SideLent(_side);
        _side.ShowSummary(_strip);
        RefreshReadouts();
    }

    /// <summary>Gives the side zone back its own panel. The zone frees the lent one.</summary>
    public override void OnUnmount()
    {
        _side = null;
        _context?.Actions.SideReclaimed();
    }

    public override void _Ready()
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        var split = new HSplitContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddChild(split);

        _library = new TemplateList
        {
            Chosen = Select,
            NewRequested = AddTemplate,
        };
        split.AddChild(_library);

        split.AddChild(Composer());

        Select(0);
        _strip.SetDetails(_detailsOpen);
    }

    /// <summary>
    /// Only the vessel's material stock is taken, for the two cost readouts. Nothing else here is
    /// live: a template commands nothing, so there is nothing about the vessel for it to be out of
    /// date with. The two recipe-bound bots are the exception, but only for their ASSEMBLE, which
    /// reads the same snapshot to say whether its order is under way.
    /// </summary>
    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;

        // Both, never short-circuited: the stock has to take this snapshot either way.
        var stockMoved = _stock.Update(snapshot);
        var supplyMoved = !SameSupply(Supply(), _supply);

        if (stockMoved || supplyMoved)
        {
            RefreshReadouts();
        }
        else
        {
            // Stock unchanged, but an order's plan can start or finish without moving a resource.
            RefreshAssemble();
        }
    }

    /// <summary>Real time, so QUEUING ends in a paused game too.</summary>
    public override void _Process(double delta)
    {
        if (_queuing.Advance(FrameClock.StepMs(delta)))
        {
            RefreshAssemble();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        switch (key.Keycode)
        {
            // Before the shell sees it: ShellRoot._UnhandledInput takes Escape as "release focus",
            // and unhandled key input reaches this view first.
            // Back to the template's overview, before the shell takes Escape as "release focus".
            // In two steps for a keyboard player: from the side panel's list back to the socket's box
            // (focusing a box selects its socket, so the socket stays selected), then from the box
            // back to the overview.
            case Key.Escape when _socket != NoSocket:
                if (_side is not null && GetViewport().GuiGetFocusOwner() is { } owner && _side.IsAncestorOf(owner))
                {
                    _stage.FocusBox(_socket);
                }
                else
                {
                    SelectSocket(NoSocket);
                }

                AcceptEvent();
                break;

            case Key.Delete when !key.CtrlPressed:
                Remove(_socket);
                AcceptEvent();
                break;

            case Key.Z when key.CtrlPressed:
                Step(_undo, _redo);
                AcceptEvent();
                break;

            case Key.Y when key.CtrlPressed:
                Step(_redo, _undo);
                AcceptEvent();
                break;
        }
    }

    private Control Composer()
    {
        var column = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        column.AddChild(Header());
        column.AddChild(ShellTheme.Divider());

        // The stage and the drawer share one area so the drawer can lie over the stage's bottom
        // edge. A drawer that pushed the stage up would resize it, and a resized stage moves every
        // box — opening the details would rearrange the thing being examined.
        var area = new Control
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddChild(area);

        _stage = new LoadoutStage
        {
            SocketChosen = SelectSocket,
            SocketFocused = SelectSocket,
            SocketKeyed = _ => _side?.FocusList(),
            TabbedOut = () => _side?.FocusList(),
            BackgroundClicked = () => SelectSocket(NoSocket),
        };
        area.AddChild(_stage);
        _stage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        _drawer = new PanelContainer { Visible = _detailsOpen, MouseFilter = MouseFilterEnum.Stop };
        _drawer.AddThemeStyleboxOverride("panel", ShellTheme.Box());
        area.AddChild(_drawer);
        _drawer.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _drawer.GrowVertical = GrowDirection.Begin;

        var details = new HBoxContainer();
        details.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        _drawer.AddChild(details);

        _rollup = new RollupGrid { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        details.AddChild(_rollup);

        _cost = new CostBox(_stock) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        details.AddChild(_cost);

        _strip = new LoadoutStrip(_stock)
        {
            AssemblePressed = OnAssemblePressed,
            AssembleBackPressed = () =>
            {
                _assembleGate.Disarm();
                RefreshAssemble();
            },
            DetailsToggled = open =>
            {
                _detailsOpen = open;
                _drawer.Visible = open;
            },
        };

        // Not added here: the strip is the side panel's overview, shown while no socket is selected,
        // and the panel is lent and given it in OnMount. Built here all the same, so the refreshes _Ready starts have a strip to
        // reach; it draws nothing until it is in the tree.

        return column;
    }

    private Control Header()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        var titles = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        titles.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        row.AddChild(titles);

        _name = new Label
        {
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = ShellTheme.Heading,
        };
        titles.AddChild(_name);

        _frameName = new Label();
        _frameName.ThemeTypeVariation = ShellTheme.Caption;
        titles.AddChild(_frameName);


        var chip = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        chip.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: false));
        _verdict = new Label();
        _verdict.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        chip.AddChild(_verdict);
        row.AddChild(chip);

        // Said in words beside the control rather than left as a greyed button to guess at, the way
        // the programming view states its disabled ACTIVATE. For a free template there is no build
        // task to queue and no construction unit to queue it on; the recipe-bound bots swap this
        // caption for the locked one, because ASSEMBLE does place an order for them. The ticket's sketch leaves these three out; they stay,
        // because the mock's honesty is the one thing about it that is not presentation.
        _caption = new Label
        {
            Text = ConceptCaption,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            ThemeTypeVariation = ShellTheme.Caption,
        };
        row.AddChild(_caption);

        _queue = new Button
        {
            Text = "QUEUE BUILD",
            Disabled = true,
            FocusMode = FocusModeEnum.None,
        };
        row.AddChild(_queue);

        return row;
    }

    private void Select(int index)
    {
        _assembleGate.Disarm();
        _queuing.End();
        _assembleRefusal = null;
        _selected = index;
        _socket = NoSocket;
        _undo.Clear();
        _redo.Clear();
        _baseline = Current?.Clone();

        Rebuild();
    }

    private void AddTemplate()
    {
        _templates.Add(LoadoutLibrary.Empty(_templates.Count + 1));
        Select(_templates.Count - 1);
    }

    /// <summary>
    /// Keeps whatever the new frame has a socket of the same id and kind for, and drops the rest —
    /// see <see cref="LoadoutDraft.CarryOver"/>. A frame swap that emptied every socket would punish
    /// the player for looking.
    /// </summary>
    private void SwapFrame(FrameDef frame)
    {
        if (Locked || Current is not { } template || template.FrameId == frame.Id)
        {
            return;
        }

        template.Refit(LoadoutCatalog.Frame(template.FrameId), frame);
        _socket = NoSocket;
        RecordEdit();
    }

    private void Remove(int socket)
    {
        if (Current is not { } template
            || !template.CanFit(socket)
            || socket >= template.Fitted.Count
            || template.Fitted[socket] is null)
        {
            return;
        }

        template.Fitted[socket] = null;
        _socket = socket;
        RecordEdit();
    }

    private void SelectSocket(int socket)
    {
        if (_socket == socket)
        {
            return;
        }

        _socket = socket;
        Rebuild();
    }

    /// <summary>
    /// Records the state as it was before this edit, then redraws. The baseline is what makes an
    /// undo entry possible at all: the draft is mutated in place by whatever control changed it, so
    /// by the time this is called the only copy of the previous state is the one kept here.
    /// </summary>
    private void RecordEdit()
    {
        if (Current is null)
        {
            return;
        }

        if (_baseline is not null)
        {
            _undo.Add(_baseline);

            if (_undo.Count > UndoLimit)
            {
                _undo.RemoveAt(0);
            }
        }

        _redo.Clear();
        _baseline = Current.Clone();
        KeepTool();

        Rebuild();
    }

    private static int ToolSocket(LoadoutDraft template)
    {
        var sockets = LoadoutCatalog.Frame(template.FrameId).Sockets;
        return Enumerable.Range(0, sockets.Count).First(i => sockets[i].Id == template.OpenSocket);
    }

    /// <summary>
    /// Hands the evidence bot's tool to the session after every change of it, undo and redo included, which is where
    /// the next Robotics and the demo read it (<see cref="EvidenceSocket"/>).
    /// </summary>
    private void KeepTool()
    {
        if (_context is { } context && Current is { OpenSocket: not null } template)
        {
            context.Parked.Park(new EvidenceSocket(template.Fitted[ToolSocket(template)]));
        }
    }

    /// <summary>
    /// Undo and redo are the same move in opposite directions: take the top of one stack, push what
    /// is on screen onto the other, and swap the draft the library holds.
    /// </summary>
    private void Step(List<LoadoutDraft> from, List<LoadoutDraft> to)
    {
        if (from.Count == 0 || Current is null)
        {
            return;
        }

        var restored = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(Current.Clone());

        _templates[_selected] = restored;
        _baseline = restored.Clone();
        KeepTool();

        Rebuild();
    }

    private void Rebuild()
    {
        _library.Refresh(_templates, _selected);

        if (Current is not { } template)
        {
            _name.Text = "—";
            _verdict.Text = "—";
            return;
        }

        var rollup = LoadoutRollup.Of(template);

        _stage.Show(rollup.Frame, template, _socket);

        _name.Text = template.Name;
        _frameName.Text = rollup.Frame.Label;
        _verdict.Text = VerdictText.Of(rollup.Verdict);
        _verdict.AddThemeColorOverride("font_color", VerdictText.Colour(rollup.Verdict));

        var locked = template.RecipeBound;
        var caption = template.OpenSocket is not null ? ToolCaption : locked ? LockedCaption : ConceptCaption;

        if (_caption.Text != caption)
        {
            _caption.Text = caption;
        }

        // Disabled either way; hidden for a bot, where ASSEMBLE is the control that orders it.
        if (_queue.Visible == locked)
        {
            _queue.Visible = !locked;
        }

        RefreshReadouts();
    }

    /// <summary>
    /// The strip, the drawer and the side panel, recomputed together so they can never disagree.
    /// </summary>
    private void RefreshReadouts()
    {
        // The strip lives in the side panel, which the zone frees on reclaim: past OnUnmount there is
        // nothing left to draw on, and a press deferred from the panel can still arrive.
        if (Current is not { } template || !IsInstanceValid(_strip))
        {
            return;
        }

        RefreshSide();

        var rollup = LoadoutRollup.Of(template);
        var cost = LoadoutRollup.CostOf(template, CurrentOrder);

        _supply = Supply();
        // No preview: the strip is shown only while no socket is selected, and a candidate's effect on
        // the bot reads in the side panel's statistics (ON THIS BOT) instead.
        _strip.Refresh(rollup, cost, _supply);
        _rollup.Refresh(rollup);
        _cost.Refresh(cost, _supply);

        RefreshAssemble();
    }

    /// <summary>What the side panel shows, for the template and socket selected now.</summary>
    private void RefreshSide()
    {
        if (_side is not null && Current is { } template)
        {
            _side.Refresh(template, _socket);
        }
    }

    /// <summary>
    /// ASSEMBLE for the selected template: hidden unless it is recipe-bound and its recipe
    /// resolves, QUEUING just after an order, HANGAR FULL while the order's draft says the hangar has no
    /// room left for the bot, FIT CAMERA while the evidence bot has none, otherwise the two-press button. A full hangar also disarms the gate, so a
    /// press armed before cannot confirm into an order the kernel would refuse. Orders under way for the
    /// item are a line above it and stop nothing: a crew needs two bots, and the reading that stood in the
    /// button's place until the first was done left no way to queue the second.
    /// </summary>
    private void RefreshAssemble()
    {
        if (_strip is null || !IsInstanceValid(_strip))
        {
            return;
        }

        var state = AssembleState.Hidden;
        AssemblyProgress? progress = null;

        // A press armed with the camera in must not confirm once it is out, whatever the button reads meanwhile.
        if (!CameraIn)
        {
            _assembleGate.Disarm();
        }

        if (CurrentOrder is { } order)
        {
            progress = _snapshot is { } snapshot ? RecipeOrder.Progress(snapshot, order.Recipe.Output.Item) : null;
            if (_queuing.Active)
            {
                state = AssembleState.Queuing;
            }
            else if (HangarFull(order))
            {
                _assembleGate.Disarm();
                state = AssembleState.HangarFull;
            }
            else if (!CameraIn)
            {
                state = AssembleState.NeedsCamera;
            }
            else
            {
                state = _assembleGate.Armed ? AssembleState.Armed : AssembleState.Ready;
            }
        }

        _strip.SetAssemble(state, _assembleRefusal, progress);
    }

    /// <summary>Whether the selected bot has what it needs to be ordered: true for any but the evidence bot.</summary>
    private bool CameraIn =>
        Current is not { Recipe: { } recipe, OpenSocket: not null } template
        || CameraFit.Allows(new ItemId(recipe), template.Fitted[ToolSocket(template)]);

    /// <summary>
    /// Whether the planner refuses <paramref name="order"/> because the hangar is full (Ruling F-1,
    /// room programs Decision 7), read off the plan the order would be placed from rather than worked
    /// out here: the kernel's rule counts the bots away and the bots already ordered, and a copy of it
    /// in the view would be one more place for the two to disagree. False before the view is mounted.
    /// </summary>
    private bool HangarFull(RecipeOrder order) =>
        OrderPlanOf(order)?.Refusal == OrderPlanner.NoHangarPlace;

    /// <summary>
    /// The order for the selected bot, its purpose's basic set on its frame, beside what that takes; or null for a template
    /// only composed, and for a set the catalog does not have. Null before the first snapshot too, which draws the readouts
    /// again.
    /// </summary>
    private RecipeOrder? CurrentOrder
    {
        get
        {
            if (_context is not { } context || _snapshot is not { } snapshot || Current is not { Recipe: { } frame, Purpose: { } purpose }
                || context.Catalog.Purpose(new PurposeId(purpose))?.BasicSet(new ItemId(frame)) is not { } build)
            {
                return null;
            }

            var design = new BotDesign(build, null);
            return new RecipeOrder(JobRecipe.Of(context.Catalog, new Assemble(design)), BotOrder.New(snapshot, design));
        }
    }

    /// <summary>
    /// The plan ASSEMBLE would place for <paramref name="order"/>, planned through
    /// <see cref="ShellContext.PlanOrder"/>, and kept until the snapshot or the recipe changes. Null
    /// before the view is mounted.
    /// </summary>
    private OrderPlan? OrderPlanOf(RecipeOrder order)
    {
        if (_context is null)
        {
            return null;
        }

        var recipe = order.Recipe.Id.Value;
        if (_orderPlan is { } kept && ReferenceEquals(kept.Snapshot, _snapshot) && kept.Recipe == recipe)
        {
            return kept.Plan;
        }

        var plan = _context.PlanOrder(order.Request);
        _orderPlan = (_snapshot, recipe, plan);
        return plan;
    }

    /// <summary>
    /// Where each input of the selected bot's order comes from, read off its draft
    /// (<see cref="RecipeSupply"/>), or null for a template only composed, whose cost compares with
    /// the raw hold as it always has. The cost readouts once compared a bot's recipe with the raw hold
    /// too, and read SHORT over orders the planner then made from rock or void dust.
    /// </summary>
    private IReadOnlyList<InputSupply>? Supply() =>
        CurrentOrder is { } order
        && OrderPlanOf(order) is { } plan
            ? RecipeSupply.Of(plan, order.Recipe)
            : null;

    /// <summary>Two supply readings are the same when every input has the same source, in order.</summary>
    private static bool SameSupply(IReadOnlyList<InputSupply>? a, IReadOnlyList<InputSupply>? b) =>
        a is null || b is null
            ? a is null && b is null
            : a.Count == b.Count && a.Zip(b).All(pair => pair.First.Input == pair.Second.Input
                && pair.First.Source == pair.Second.Source);

    /// <summary>
    /// ASSEMBLE, then CONFIRM ASSEMBLE. The confirming press plans the recipe's order afresh and
    /// places it through <see cref="ShellActions.Execute"/>, and shows a refusal in the kernel's words;
    /// an accepted one turns the button to QUEUING, and the next snapshot counts it in the line above.
    /// </summary>
    private void OnAssemblePressed()
    {
        if (Current is not { RecipeBound: true } || !CameraIn)
        {
            return;
        }

        if (!_assembleGate.Press())
        {
            RefreshAssemble();
            return;
        }

        if (_context is { } context && CurrentOrder is { } order)
        {
            (var placed, _assembleRefusal) = context.Place(order.Request);
            if (placed is { } bot)
            {
                _queuing.Start(bot);
            }
        }

        RefreshAssemble();
    }

    /// <summary>
    /// A choice from the side panel's candidates. Choosing what is already fitted makes no undo
    /// entry, because an undo step that changes nothing is one the player has to press twice. The
    /// socket stays selected, so the panel then shows the new fitting as the equipped one.
    /// </summary>
    private void Choose(int socket, string? fitting)
    {
        if (Current is not { } template || !template.CanFit(socket) || socket >= template.Fitted.Count)
        {
            return;
        }

        var changed = template.Fitted[socket] != fitting;

        template.Fitted[socket] = fitting;
        _socket = socket;

        if (changed)
        {
            RecordEdit();
        }
        else
        {
            RefreshReadouts();
        }
    }
}
