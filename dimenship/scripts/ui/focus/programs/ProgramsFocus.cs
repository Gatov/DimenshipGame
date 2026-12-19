using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The programming view (facility programs spec, Decision 9): whose program on the left, and beside it the editor of
/// that program. A facility's is the one the vessel runs (<see cref="FacilityEditor"/>); the Evidence Bot's is still
/// the preview it was (<see cref="MissionEditor"/>), which only its trip to the corridor reads.
/// <para>
/// What is picked and every edit not applied is <see cref="ShellContext.ProgramScreen"/>'s and not this view's: the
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
    private MissionEditor? _mission;

    /// <summary>The snapshot drawn, and the kind of facility it was drawn for.</summary>
    private WorldSnapshot? _drawn;
    private FacilityType? _type;

    /// <summary>The facility to open on, until the first snapshot: the screen can pick only what it has seen.</summary>
    private ExecutorId? _wanted;

    public override PanelId Id => ShellRoot.DoctrineId;

    public override string Title => "Programs";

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
    /// Opens on what was asked for, else on what was last picked. The pending key is cleared whether or not it
    /// matched, so a stale request cannot pick again on a later mount.
    /// </summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;
        var programs = context.Programs ??= ProgramLibrary.Create();
        var kept = context.ProgramScreen is not null;
        _screen = context.ProgramScreen ??= new ProgramScreen(ShellContent.Catalog, context.Actions.Execute);

        var wanted = context.PendingProgramKey ?? (kept ? null : context.SelectedProgramKey);
        context.PendingProgramKey = null;
        _wanted = context.PendingProgramTarget;
        context.PendingProgramTarget = null;
        if (_wanted is null && wanted == CorridorWatch.Key)
        {
            _screen.PickBot();
        }

        _list = new TargetList
        {
            BotProgram = programs[0].Name,
            Picked = facility => Press(() => _screen.Pick(facility)),
            BotPicked = () => Press(_screen.PickBot),
            Shown = program => Press(() => _screen.Show(program)),
            NewShown = () => Press(_screen.New),
        };
        _split.AddChild(_list);
        NameTheProgram();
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
            _screen.Pick(wanted);
        }

        if (same)
        {
            _drawn = snapshot;
            _facility?.MarkJob();
            return;
        }

        Redraw(snapshot, afresh: _drawn is null || !_drawn.UnlockedRecipes.SequenceEqual(snapshot.UnlockedRecipes));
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
        // edit key must obey it: Ctrl+Z under a debrief would silently undo the fix just made.
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || _context.Actions.Suspended)
        {
            return;
        }

        switch (key.Keycode)
        {
            case Key.Delete when !key.CtrlPressed:
                if (_mission?.DeleteSelection() ?? _facility?.DeleteSelection() ?? false)
                {
                    AcceptEvent();
                }

                break;

            case Key.Z when key.CtrlPressed:
                _mission?.Undo();
                _facility?.Undo();
                AcceptEvent();
                break;

            case Key.Y when key.CtrlPressed:
                _mission?.Redo();
                _facility?.Redo();
                AcceptEvent();
                break;
        }
    }

    private static bool Same(WorldSnapshot one, WorldSnapshot other) =>
        one.Programs.SequenceEqual(other.Programs)
        && one.Executors.Select(e => (e.Id, e.Program, e.Built, e.Label)).SequenceEqual(other.Executors.Select(e => (e.Id, e.Program, e.Built, e.Label)))
        && one.UnlockedRecipes.SequenceEqual(other.UnlockedRecipes);

    private void Press(System.Action press)
    {
        press();
        Redraw(_drawn!, afresh: false);
    }

    private void Redraw(WorldSnapshot snapshot, bool afresh)
    {
        _drawn = snapshot;
        NameTheProgram();
        _list.Refresh(_screen, snapshot);
        if (_screen.OnBot)
        {
            if (_mission is null)
            {
                Drop(ref _facility);
                _mission = new MissionEditor(_context.Programs!);
                _split.AddChild(_mission);
            }

            return;
        }

        if (_facility is null)
        {
            Drop(ref _mission);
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

    /// <summary>Says whether Corridor Watch is the program on screen, which the demo's director reads.</summary>
    private void NameTheProgram() => _context.SelectedProgramKey = _screen.OnBot ? CorridorWatch.Key : null;
}
