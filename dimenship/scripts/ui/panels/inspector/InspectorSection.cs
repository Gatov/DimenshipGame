using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Inspector;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What the inspector shows for one kind of subject (<see cref="InspectorSubject"/>): the rows the model answers, and
/// between or under them the controls that go with that subject. On its own it is rows and nothing else.
/// <para>
/// A section and its controls are built once and then shown or hidden, never rebuilt, and they are hidden only when what
/// is selected changes: hiding an <see cref="OptionButton"/> closes its list and hiding a <see cref="BaseButton"/> drops
/// the press in progress, so a section hidden and shown again on a snapshot would lose the player's click.
/// </para>
/// </summary>
public partial class InspectorSection : VBoxContainer
{
    private readonly RowList _rows = new();
    private readonly RowList _tail = new();

    public InspectorSection()
    {
        Visible = false;
        AddChild(_rows);
        AddChild(_tail);
    }

    /// <summary>
    /// Puts a control between the rows and the tail, after those already there, and hands it back. One that goes under the
    /// tail is added as any child is.
    /// </summary>
    protected T Between<T>(T control)
        where T : Control
    {
        AddChild(control);
        MoveChild(control, _tail.GetIndex());
        return control;
    }

    /// <summary>Draws <paramref name="view"/>, which is of this section's subject.</summary>
    public virtual void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        _rows.Show(view.Rows);
        _tail.Show(view.Tail);
    }

    /// <summary>
    /// Puts every control here back to rest. Called when the selection changes and when the section is hidden: an open
    /// card, an armed second press or a refusal must not be waiting when the selection comes back to it.
    /// </summary>
    public virtual void Reset()
    {
    }
}
