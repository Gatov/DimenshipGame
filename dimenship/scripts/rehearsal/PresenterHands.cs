using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Dimenship.Rehearsal;

/// <summary>
/// What the autopilot's hands can do on the shell, and nothing the shell would not allow a person:
/// find a control that is visible and enabled, click it where it stands, drag it onto another, press a key.
/// Each is looked up fresh when it is wanted and never held, because <c>Zone.Show</c>
/// frees a panel on every view change, and a node kept across one is a click on something already
/// gone.
/// <para>
/// <b>Clicks and keys are real input.</b> A click is a motion, a press and a release pushed into the
/// viewport at the control's on-screen centre, one frame apart, so it goes through the same hit
/// test, focus and handlers a mouse does, and a control a card or panel covers is not clicked by
/// reaching past the cover. Reading a control's own signal and emitting it would pass a rehearsal
/// over a button no one could press.
/// </para>
/// </summary>
public sealed class PresenterHands
{
    /// <summary>A control a move needs is given this long, in frame time, to appear after what opens it.</summary>
    public const long UiWaitMs = 5_000;

    /// <summary>The device these hands' mouse events say they are from, which no real mouse has: what tells a hand on the computer's own mouse from them.</summary>
    public const int Device = 4711;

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
    /// as it is on screen now, through its viewport. The motion comes first, a frame ahead,
    /// because a press with no hover before it is not what a mouse does, and a control that arms on
    /// hover would never be armed.
    /// </summary>
    public async Task Click(Control control)
    {
        await ScrollTo(control);
        await ClickAt(control, control.Size / 2);
    }

    /// <summary>
    /// As <see cref="Click"/>, at <paramref name="at"/> in the control's own coordinates and not at its centre: for a
    /// link in the log and a place on a replay's lanes, which are places on a control and no control themselves. The
    /// place is the caller's to have asked of the control that draws it. Nothing is scrolled: a place asked for is one
    /// already on screen.
    /// </summary>
    public async Task ClickAt(Control control, Vector2 at)
    {
        var viewport = control.GetViewport();
        var onScreen = control.GetGlobalTransformWithCanvas() * at;

        await Move(viewport, onScreen, Vector2.Zero, 0);

        // The hover again, the press and the release with no frame between them. The computer's own mouse is read between frames, and one that moved after the press
        // took the pointer off the button, so the release let go of nothing and the press was lost: a rehearsal then stopped a step or a whole beat later.
        PushMotion(viewport, onScreen, Vector2.Zero, 0);
        PushLeftButton(viewport, onScreen, pressed: true);
        PushLeftButton(viewport, onScreen, pressed: false);
        await NextFrame();
    }

    /// <summary>
    /// Drags <paramref name="from"/> onto <paramref name="to"/>: a press at the centre of the one, a short pull, the way
    /// to the centre of the other and a release there, one frame apart. The motions carry the held button and how far
    /// they went, because the engine starts a drag once the <i>relative</i> motion under a held button adds up to its
    /// threshold, and a motion that gave only its position would move the pointer and never pick anything up. The last
    /// motion goes nowhere: it is the one that finds what lies under the pointer now that the block is in hand.
    /// </summary>
    public async Task Drag(Control from, Control to)
    {
        await ScrollTo(to);
        await ScrollTo(from);
        var viewport = from.GetViewport();
        var start = Centre(from);

        await Move(viewport, start, Vector2.Zero, 0);
        await LeftButton(viewport, start, pressed: true);

        var pull = new Vector2(PullPx, 0);
        await Move(viewport, start + pull, pull, MouseButtonMask.Left);

        // Read after the pull and not before: the place a block lands may be drawn again once something is in hand.
        var end = to.GetGlobalTransformWithCanvas() * (to.Size / 2);

        // The computer's own cursor goes there too, for this moment, and then back where it was. With something in hand the
        // engine takes the control under the pointer from the event and the place on it from that cursor, so a block let go
        // on one half of another read as one let go far below it, where it may not stand.
        var cursor = viewport.GetMousePosition();
        viewport.WarpMouse(end);
        await Move(viewport, end, end - start - pull, MouseButtonMask.Left);
        await Move(viewport, end, Vector2.Zero, MouseButtonMask.Left);
        await LeftButton(viewport, end, pressed: false);
        viewport.WarpMouse(cursor);
    }

    /// <summary>How far a drag is pulled before it sets off, past the engine's own threshold of 10.</summary>
    private const int PullPx = 20;

    /// <summary>
    /// A control scrolled out of its container is visible to the tree and not to the eye, and a click at its centre
    /// lands on whatever is there instead. A presenter scrolls to it first.
    /// </summary>
    private async Task ScrollTo(Control control)
    {
        for (var parent = control.GetParent(); parent is not null; parent = parent.GetParent())
        {
            if (parent is ScrollContainer scroll)
            {
                scroll.EnsureControlVisible(control);
                await NextFrame();
                await NextFrame();
            }
        }
    }

    /// <summary>Where the centre of a control is on screen now.</summary>
    private static Vector2 Centre(Control control) => control.GetGlobalTransformWithCanvas() * (control.Size / 2);

    private async Task Move(Viewport viewport, Vector2 at, Vector2 relative, MouseButtonMask held)
    {
        PushMotion(viewport, at, relative, held);
        await NextFrame();
    }

    private static void PushMotion(Viewport viewport, Vector2 at, Vector2 relative, MouseButtonMask held) =>
        viewport.PushInput(new InputEventMouseMotion { Device = Device, Position = at, GlobalPosition = at, Relative = relative, ButtonMask = held }, true);

    private async Task LeftButton(Viewport viewport, Vector2 at, bool pressed)
    {
        PushLeftButton(viewport, at, pressed);
        await NextFrame();
    }

    private static void PushLeftButton(Viewport viewport, Vector2 at, bool pressed) =>
        viewport.PushInput(new InputEventMouseButton
        {
            Device = Device,
            ButtonIndex = MouseButton.Left,
            ButtonMask = pressed ? MouseButtonMask.Left : 0,
            Pressed = pressed,
            Position = at,
            GlobalPosition = at,
        }, true);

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
    /// Types over everything in the text box that has the focus, and gives it with Enter. Each key carries the character it writes, since a text box takes the character
    /// and not the key.
    /// </summary>
    public async Task TypeOver(string text)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.A, PhysicalKeycode = Godot.Key.A, CtrlPressed = true, Pressed = true });
        await NextFrame();
        Input.ParseInputEvent(new InputEventKey { Keycode = Godot.Key.A, PhysicalKeycode = Godot.Key.A, CtrlPressed = true, Pressed = false });
        await NextFrame();
        foreach (var letter in text)
        {
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = (Godot.Key)letter, PhysicalKeycode = (Godot.Key)letter, Unicode = letter, Pressed = pressed });
                await NextFrame();
            }
        }

        await Key(Godot.Key.Enter);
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

    /// <summary>
    /// Every node of the engine class <paramref name="engineClass"/> under the root, in tree order,
    /// found by the engine's own walk: one native call where a managed recursion marshalled a child
    /// array per node on every poll frame.
    /// </summary>
    public IEnumerable<T> All<T>(string engineClass) where T : Node =>
        _host.GetTree().Root.FindChildren("*", engineClass, true, false).OfType<T>();

    /// <summary>One frame, awaited.</summary>
    public async Task NextFrame() =>
        await _host.ToSignal(_host.GetTree(), SceneTree.SignalName.ProcessFrame);

    /// <summary>A pause of the hands' own, on a game-time timer, with nothing awaited from the game.</summary>
    public async Task Pause(long ms) =>
        await _host.ToSignal(_host.GetTree().CreateTimer(ms / 1000.0), SceneTreeTimer.SignalName.Timeout);
}
