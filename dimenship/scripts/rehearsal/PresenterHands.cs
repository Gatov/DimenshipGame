using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Dimenship.Rehearsal;

/// <summary>
/// What the autopilot's hands can do on the shell, and nothing the shell would not allow a person:
/// find a control that is visible and enabled, click it where it stands, press a key, pick from a
/// site list. Each is looked up fresh when it is wanted and never held, because <c>Zone.Show</c>
/// frees a panel on every view change, and a node kept across one is a click on something already
/// gone.
/// <para>
/// <b>Clicks and keys are real input.</b> A click is a motion, a press and a release pushed into the
/// viewport at the control's on-screen centre, one frame apart, so it goes through the same hit
/// test, focus and handlers a mouse does, and a control a card or panel covers is not clicked by
/// reaching past the cover. Reading a control's own signal and emitting it would pass a rehearsal
/// over a button no one could press.
/// </para>
/// <para>
/// <b>There are two exceptions, each for its own reason.</b> <see cref="DropBefore"/> calls the drag
/// source's and the drop target's own handlers. A pushed mouse drag does not start a Godot drag
/// reliably (the engine wants motion over several frames and a drag threshold the pushed events do
/// not give it), and these are the very handlers a real drag ends in, so what is skipped is the
/// gesture and not the rule. A move that tried the gesture and sometimes failed would make a flaky
/// rehearsal, which is a report that cannot be believed either way. <see cref="PickSite"/> calls the
/// site list's <c>Select</c> and emits its <c>ItemSelected</c>, because an <c>OptionButton</c>'s
/// popup is a window of its own, and a pushed click would first have to find that window open and
/// then hit an item in it; the signal is what a pick from the popup ends in.
/// </para>
/// </summary>
public sealed class PresenterHands
{
    /// <summary>A control a move needs is given this long, in frame time, to appear after what opens it.</summary>
    public const long UiWaitMs = 5_000;

    private readonly Node _host;

    public PresenterHands(Node host)
    {
        _host = host;
    }

    /// <summary>
    /// The first button in tree order that is visible, enabled, and whose text starts with
    /// <paramref name="prefix"/> in any case. A disabled button is not found because a presenter
    /// cannot press one, and a move that could would report a demo that cannot be played.
    /// </summary>
    public Godot.Button? Button(string prefix) =>
        All<Godot.Button>("Button").FirstOrDefault(button =>
            !button.Disabled
            && button.IsVisibleInTree()
            && button.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    /// <summary>The first visible label in tree order whose text contains <paramref name="text"/>, in any case.</summary>
    public Control? Label(string text) =>
        All<Godot.Label>("Label").FirstOrDefault(label =>
            label.IsVisibleInTree() && label.Text.Contains(text, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Pushes a mouse motion, then a left press, then a release, at the centre of <paramref name="control"/>
    /// as it is on screen now, through its viewport and one frame apart. The motion comes first
    /// because a press with no hover before it is not what a mouse does, and a control that arms on
    /// hover would never be armed.
    /// </summary>
    public async Task Click(Control control)
    {
        // A control scrolled out of its container is visible to the tree and not to the eye, and a
        // click at its centre lands on whatever is there instead. A presenter scrolls to it first.
        for (var parent = control.GetParent(); parent is not null; parent = parent.GetParent())
        {
            if (parent is ScrollContainer scroll)
            {
                scroll.EnsureControlVisible(control);
                await NextFrame();
                await NextFrame();
            }
        }

        var viewport = control.GetViewport();
        var at = control.GetGlobalTransformWithCanvas() * (control.Size / 2);

        viewport.PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, true);
        await NextFrame();

        foreach (var pressed in new[] { true, false })
        {
            viewport.PushInput(new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left,
                ButtonMask = pressed ? MouseButtonMask.Left : 0,
                Pressed = pressed,
                Position = at,
                GlobalPosition = at,
            }, true);
            await NextFrame();
        }
    }

    /// <summary>A key press, then its release, one frame apart.</summary>
    public async Task Key(Godot.Key key)
    {
        foreach (var pressed in new[] { true, false })
        {
            Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });
            await NextFrame();
        }
    }

    /// <summary>
    /// Picks the first item containing <paramref name="text"/> in the visible option list that holds
    /// one, by <c>Select</c> and the <c>ItemSelected</c> signal, which is what a pick from its popup
    /// ends in. A popup is a window of its own, and a pushed click would have to find it open first.
    /// </summary>
    public bool PickSite(string text)
    {
        foreach (var options in All<OptionButton>("OptionButton"))
        {
            if (options.Disabled || !options.IsVisibleInTree())
            {
                continue;
            }

            for (var i = 0; i < options.ItemCount; i++)
            {
                if (options.GetItemText(i).Contains(text, StringComparison.OrdinalIgnoreCase))
                {
                    options.Select(i);
                    options.EmitSignal(OptionButton.SignalName.ItemSelected, (long)i);
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Opens the palette's ACTIONS tab, takes the entry whose label contains
    /// <paramref name="paletteEntry"/>, and drops it on the top edge of the block whose label
    /// contains <paramref name="blockText"/>, which the block reads as "before me". Answers false
    /// when either is not on screen or the block refuses the drop: a refusal is the move failing,
    /// never a drop forced past it.
    /// </summary>
    public async Task<bool> DropBefore(string paletteEntry, string blockText)
    {
        if (await Until(() => Button("ACTIONS"), UiWaitMs) is not { } tab)
        {
            return false;
        }

        await Click(tab);
        await Pause(300);

        // The entry class is private to the palette; its drag source is found as the panel above
        // the label, which is all that is needed of it.
        var entryLabel = await Until(() => Label(paletteEntry), UiWaitMs);
        var entry = Ancestor<PanelContainer>(entryLabel, panel => panel.GetType().Name == "Entry");
        var block = Ancestor<Dimenship.Ui.BlockView>(await Until(() => Label(blockText), UiWaitMs), _ => true);
        if (entry is null || block is null)
        {
            return false;
        }

        // The drag source asks for a preview, which the engine refuses with one logged error when
        // no drag is under way (there is none: this is the handler without the gesture). Nothing is
        // added to the viewport by the refusal, so there is nothing to clear afterwards.
        var payload = entry._GetDragData(new Vector2(5, 5));

        var at = new Vector2(block.Size.X / 2, 2);
        if (payload.VariantType == Variant.Type.Nil || !block._CanDropData(at, payload))
        {
            return false;
        }

        block._DropData(at, payload);
        return true;
    }

    /// <summary>
    /// Polls <paramref name="find"/> once a frame until it answers something or <paramref name="timeoutMs"/>
    /// of frame time has passed. The shell builds a view a frame or two after the button that opens
    /// it, and a lookup made at once would call a control missing that is merely not there yet.
    /// </summary>
    public async Task<T?> Until<T>(Func<T?> find, long timeoutMs) where T : class
    {
        double waited = 0;
        while (true)
        {
            if (find() is { } found)
            {
                return found;
            }

            if (waited * 1000 > timeoutMs)
            {
                return null;
            }

            await NextFrame();
            waited += _host.GetProcessDeltaTime();
        }
    }

    /// <summary>As <see cref="Until{T}"/>, for a condition with no control to give back.</summary>
    public async Task<bool> Until(Func<bool> condition, long timeoutMs) =>
        await Until(() => condition() ? Found : null, timeoutMs) is not null;

    private static readonly object Found = new();

    private static T? Ancestor<T>(Node? from, Func<T, bool> accept) where T : Node
    {
        for (var node = from; node is not null; node = node.GetParent())
        {
            if (node is T found && accept(found))
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>
    /// Every node of the engine class <paramref name="engineClass"/> under the root, in tree order,
    /// found by the engine's own walk: one native call where a managed recursion marshalled a child
    /// array per node on every poll frame.
    /// </summary>
    private IEnumerable<T> All<T>(string engineClass) where T : Node =>
        _host.GetTree().Root.FindChildren("*", engineClass, true, false).OfType<T>();

    /// <summary>One frame, awaited.</summary>
    public async Task NextFrame() =>
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>A pause of the hands' own, on a game-time timer, with nothing awaited from the game.</summary>
    public async Task Pause(long ms) =>
        await _host.ToSignal(_host.GetTree().CreateTimer(ms / 1000.0), SceneTreeTimer.SignalName.Timeout);
}
