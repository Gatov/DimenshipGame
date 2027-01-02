using System;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Robotics screen: the roster on the left, the card of the bot picked beside it, and in the side zone, borrowed while
/// this view is up, what the socket picked can hold (bot equipment spec, Decision 10).
/// <para>
/// Everything shown and every press is <see cref="RoboticsScreen"/>'s, which is parked with the world and outlives this view.
/// Two things are owed to it. <b>After a press that changed the world it is shown the newest snapshot at once</b>, or it would
/// go on offering the order just placed. <b>And as the view closes, its armed button is taken back</b>: nobody shows it
/// snapshots while it is closed, so the next press could otherwise send off a bot that had flown and come home since.
/// </para>
/// <para>
/// Its identifier and title stay what they were: the one is written into saved layout files, and the title decides which of
/// <c>Ctrl+1..9</c> opens it.
/// </para>
/// </summary>
public sealed partial class RoboticsFocus : PanelBase
{
    private ShellContext _context = null!;
    private RoboticsScreen _screen = null!;
    private WorldSnapshot _seen = null!;
    private RosterList _roster = null!;
    private BotCardView _card = null!;

    /// <summary>The panel lent to the side zone, null once given back: the zone frees it, and a refresh must not reach it then.</summary>
    private SocketSidePanel? _side;

    public override PanelId Id => ShellRoot.RoboticsId;

    /// <summary>Built here and not in <c>_Ready</c>, which runs before the context is given: the card's order has its commands.</summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;
        _screen = context.Parked.Get(() => new RoboticsScreen(context.Catalog, context.Actions.Execute, context.PlanOrder));

        var split = new HSplitContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(split);

        _roster = new RosterList { Picked = Pick, NewBot = () => Press(_screen.NewBot) };
        split.AddChild(_roster);
        _card = new BotCardView(context)
        {
            NameTyped = name => Send(() => _screen.Rename(name)),
            ProgramGiven = program => Send(() => _screen.GiveProgram(program)),
            AutoFitted = purpose => Press(() => _screen.AutoFit(purpose)),
            NewBot = () => Press(_screen.NewBot),
            Discarded = () => Press(_screen.Discard),
            FramePicked = frame => Press(() => _screen.UseFrame(frame)),
            CopyWanted = () => Press(() => _screen.CreateCopy()),
            CopiedFrom = bot => Press(() => _screen.CopyFrom(bot)),
            SocketChosen = PickSocket,
            SocketLeft = () => PickSocket(null),
            ListWanted = () => _side?.FocusList(),
            Ordered = () => Send(_screen.Press),
            BackPressed = () => Press(_screen.Back),
            PlanCleared = () => Press(_screen.ClearPlan),
            RepairPlanned = () => Press(() => _screen.Repair()),
        };
        split.AddChild(_card);

        _side = new SocketSidePanel { Taken = choice => Press(() => _screen.Take(choice.Fitting)) };
        context.Actions.SideLent(_side);

        See(context.Snapshot());
    }

    /// <summary>Takes back an armed order and gives the side zone its own panel again, which frees the lent one.</summary>
    public override void OnUnmount()
    {
        _side = null;
        _screen.Back();
        _context.Actions.SideReclaimed();
    }

    public override void OnSnapshot(WorldSnapshot snapshot) => See(snapshot);

    /// <summary>Real time, so QUEUING ends in a paused game too.</summary>
    public override void _Process(double delta)
    {
        if (_side is not null && _screen.Advance(FrameClock.StepMs(delta)))
        {
            Redraw();
        }
    }

    /// <summary>
    /// <c>Esc</c> goes back a step before the shell takes it to release the focus: from the side panel's list to the socket's box,
    /// then to no socket. <c>Delete</c> empties the socket picked.
    /// </summary>
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || _side is null || _context.Actions.Suspended
            || Picked is not { } picked)
        {
            return;
        }

        var inList = GetViewport().GuiGetFocusOwner() is { } owner && _side.IsAncestorOf(owner);
        switch (key.Keycode)
        {
            case Key.Escape:
                if (inList)
                {
                    _card.Stage.FocusBox(picked.Socket);
                }
                else
                {
                    PickSocket(null);
                }

                AcceptEvent();
                break;

            case Key.Delete when !key.CtrlPressed:
                Press(() => _screen.Take(null));
                AcceptEvent();
                if (inList)
                {
                    // The list was made again, and the row that had the focus went with it.
                    _side.FocusList();
                }

                break;
        }
    }

    private SocketBox? Picked => _screen.Card?.Boxes.FirstOrDefault(box => box.Picked);

    private void Pick(RosterRow row)
    {
        if (row.Bot is { } bot)
        {
            Press(() => _screen.Pick(bot));
        }
        else if (row.IsDraft)
        {
            Press(_screen.PickDraft);
        }
    }

    /// <summary>
    /// Nothing for the socket picked already: a box says it was chosen as it takes the focus and again as it is clicked, and
    /// every press the model hears of takes an armed order back.
    /// </summary>
    private void PickSocket(string? socket)
    {
        if (Picked?.Socket != socket)
        {
            Press(() => _screen.PickSocket(socket));
        }
    }

    private void See(WorldSnapshot snapshot)
    {
        _seen = snapshot;
        _screen.See(snapshot);
        Redraw();
    }

    private void Press(Action press)
    {
        press();
        Redraw();
    }

    /// <summary>A press that may change the world: when it did, the screen is shown the world as it is now before it is drawn again.</summary>
    private void Send(Func<bool> press)
    {
        if (press())
        {
            See(_context.Snapshot());
        }
        else
        {
            Redraw();
        }
    }

    private void Redraw()
    {
        var card = _screen.Card;
        _roster.Refresh(_screen.Roster, _screen.HangarCount, _screen.Queuing.Order, offersNew: !_screen.NothingYet);
        _card.Refresh(card, FittingWords.NoCard(_screen.Roster), _screen.NothingYet, _screen.AutoFits, _screen.Refused, _seen, _screen.Queuing.Order);

        if (_side is null)
        {
            return;
        }

        var picked = Picked;
        var choices = _screen.Choices;
        _side.Refresh($"{card?.Bot}|{picked?.Socket}", picked?.Kind, FittingWords.Hint(card, choices), choices);
    }
}
