using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The programming view (facility programs spec, Decision 9): whose program on the left, and beside it the editor of
/// that program, which is the one the vessel runs (<see cref="FacilityEditor"/>). The story's missions are in the list and have
/// no editor: a bot's mission is uploaded (<see cref="UploadedMission"/>), and no key does anything there.
/// <para>
/// What is picked and every edit not applied is the parked <see cref="ProgramScreen"/>'s and not this view's: the
/// zone frees the view on every change, and a half-written program went with it.
/// </para>
/// <para>
/// The panel identifier stays <c>doctrine</c> although the view is titled Programs: the identifier
/// is written into saved layout files, and renaming it would silently reset every player's layout
/// to gain nothing. The title change does move this view's accelerator, because
/// <see cref="ShellRoot"/> orders the focus views by title.
/// </para>
/// </summary>
public sealed partial class ProgramsFocus : PanelBase
{
    private ShellContext _context = null!;
    private ProgramScreen _screen = null!;
    private HSplitContainer _split = null!;
    private TargetList _list = null!;
    private FacilityEditor? _facility;
    private UploadedMission? _uploaded;

    /// <summary>The snapshot drawn, and the kind of facility it was drawn for.</summary>
    private WorldSnapshot? _drawn;
    private ProgramFor? _type;

    /// <summary>What to open on, until the first snapshot: the screen can pick only what it has seen.</summary>
    private PendingProgram? _wanted;

    public override PanelId Id => ShellRoot.DoctrineId;

    public override void _Ready()
    {
        // A splitter, so the player can trade the lists' width for the editor's. Its offset is session-local:
        // LayoutState describes zones, not the interior of a focus view.
        _split = new HSplitContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(_split);
    }

    /// <summary>
    /// Opens on what was asked for, else on what was last picked. The request is cleared as it is read, so a stale request cannot pick again on a later mount.
    /// </summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;
        _screen = context.Parked.Get(() => new ProgramScreen(context.Catalog, context.Actions.Execute));

        _wanted = context.Parked.Take<PendingProgram>();
        _list = new TargetList
        {
            Picked = facility => Press(() => _screen.Pick(facility)),
            PurposePicked = purpose => Press(() => _screen.PickPurpose(purpose)),
            Shown = program => Press(() => _screen.Show(program)),
            NewShown = () => Press(_screen.New),
        };
        _split.AddChild(_list);
    }

    /// <summary>
    /// Draws again only when the programs, who runs them or what can be made has changed, since a tick that rebuilt a
    /// block would take the focus from the number being typed in it. Any other snapshot only moves the job's mark.
    /// </summary>
    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        var same = _drawn is { } drawn && Same(drawn, snapshot);
        _screen.See(snapshot);
        if (_wanted is { } wanted)
        {
            _wanted = null;
            if (wanted.Facility is { } facility)
            {
                _screen.Pick(facility);
            }
            else if (wanted.Purpose is { } purpose)
            {
                _screen.PickPurpose(purpose);
            }
        }

        if (same)
        {
            _drawn = snapshot;
            _facility?.MarkJob();
            _facility?.MarkRecord();
            return;
        }

        Redraw(snapshot, afresh: _drawn is null || !_drawn.UnlockedRecipes.SequenceEqual(snapshot.UnlockedRecipes) || !SameWords(_drawn, snapshot));
    }

    /// <summary>
    /// Takes undo and redo from a number's box that has nothing typed in it (<see cref="NumberBox"/>). Before the box
    /// sees them, because a text box answers for both keys whether or not it has anything to undo.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, CtrlPressed: true, Keycode: Key.Z or Key.Y }
            && GetViewport().GuiGetFocusOwner() is LineEdit text && IsAncestorOf(text) && text.GetParent() is NumberBox { Typing: false })
        {
            _UnhandledKeyInput(@event);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        // A briefing or the settings menu over this view holds the shell's accelerators off, and an
        // edit key must obey it: Ctrl+Z under one would silently undo an edit.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || _context.Actions.Suspended)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Delete when !key.CtrlPressed:
                if (_facility?.DeleteSelection() ?? false)
                {
                    AcceptEvent();
                }

                break;

            case Key.Z when key.CtrlPressed:
                _facility?.Undo();
                AcceptEvent();
                break;

            case Key.Y when key.CtrlPressed:
                _facility?.Redo();
                AcceptEvent();
                break;
        }
    }

    private static bool Same(WorldSnapshot one, WorldSnapshot other) =>
        one.Programs.SequenceEqual(other.Programs)
        && one.Executors.Select(e => (e.Id, e.Program, e.Built, e.Label)).SequenceEqual(other.Executors.Select(e => (e.Id, e.Program, e.Built, e.Label)))
        && one.UnlockedRecipes.SequenceEqual(other.UnlockedRecipes)
        && one.Finds.SequenceEqual(other.Finds);

    /// <summary>Whether the palette would offer and mark the same: what is found, and the programs, one of which may have been the first to say it.</summary>
    private static bool SameWords(WorldSnapshot one, WorldSnapshot other) =>
        one.Finds.SequenceEqual(other.Finds) && (!other.StoryLocks || one.Programs.SequenceEqual(other.Programs));

    private void Press(System.Action press)
    {
        press();
        Redraw(_drawn!, afresh: false);
    }

    private void Redraw(WorldSnapshot snapshot, bool afresh)
    {
        _drawn = snapshot;
        _list.Refresh(_screen, snapshot);
        if (_screen.OnBot)
        {
            if (_uploaded is null)
            {
                Drop(ref _facility);
                _uploaded = new UploadedMission { Purpose = _screen.Catalog.Purpose(ProgramTargets.Evidence)!.Label };
                _split.AddChild(_uploaded);
            }

            return;
        }

        if (_facility is null)
        {
            Drop(ref _uploaded);
            _facility = new FacilityEditor(_screen) { Pressed = () => Redraw(_drawn!, afresh: false) };
            _split.AddChild(_facility);
            afresh = true;
        }

        afresh |= _type != _screen.Type;
        _type = _screen.Type;
        _facility.Refresh(snapshot, afresh);
    }

    private void Drop<T>(ref T? editor) where T : Node
    {
        if (editor is not null)
        {
            _split.RemoveChild(editor);
            editor.QueueFree();
            editor = null;
        }
    }
}

/// <summary>
/// The facility, or the purpose of the bots, <see cref="ProgramsFocus"/> should open on, parked by
/// <see cref="ShellActions.ProgramRequested"/> or <see cref="ShellActions.BotProgramRequested"/> and read
/// once, because the view that reads it does not exist yet when the button is pressed.
/// </summary>
public sealed record PendingProgram(ExecutorId? Facility, PurposeId? Purpose) : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;
}
