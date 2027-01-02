namespace Dimenship.Shell;

/// <summary>
/// Where a modal surface stands among the others, lowest first. A surface opens over the layers below its own and never
/// over its own or one above, so two of a kind cannot stack and a new surface needs a layer here and no edit to another's.
/// </summary>
public enum ModalLayer
{
    /// <summary>A demo's briefing or plate, which comes up when a beat completes, whatever is open.</summary>
    Demo,

    /// <summary>The launch holoscreen.</summary>
    Launch,

    /// <summary>A story plate on the glass: a scenario's intro, or the lawyer's.</summary>
    Plate,

    /// <summary>The settings menu, which may be wanted over anything.</summary>
    Settings,
}

/// <summary>
/// Which modal surfaces are up, and so whether the shell's accelerators are held. The keys are held while any surface is,
/// worked out here each time: a flag each surface set and cleared would let one closing over another hand Space to a
/// vessel the player cannot see.
/// </summary>
public sealed class ModalStack
{
    private readonly List<Hold> _holds = new();

    /// <summary>
    /// A surface has come up or gone. Raised after the change, so a listener reads <see cref="Any"/> as it now is, and
    /// works out what it shows from that each time, as the keys are: the shell shuts its chrome to the keyboard on it,
    /// and a frame's wait for the next look would leave a control of the shell unable to take the keyboard in the frame
    /// a surface closes, which is the frame a briefing's button opens the screen it names.
    /// </summary>
    public event Action? Changed;

    /// <summary>Whether any surface is up.</summary>
    public bool Any => _holds.Count > 0;

    public bool IsOpen(ModalLayer layer) => _holds.Any(h => h.Layer == layer);

    /// <summary>Whether a surface of <paramref name="layer"/> may open now: nothing of its layer or above is up.</summary>
    public bool MayOpen(ModalLayer layer) => _holds.All(h => h.Layer < layer);

    /// <summary>
    /// A surface is up until it disposes what this answers. It does not ask <see cref="MayOpen"/>, because a briefing
    /// comes up under whatever is there; a surface the player opens asks first.
    /// </summary>
    public IDisposable Open(ModalLayer layer)
    {
        var hold = new Hold(this, layer);
        _holds.Add(hold);
        Changed?.Invoke();
        return hold;
    }

    private sealed class Hold(ModalStack stack, ModalLayer layer) : IDisposable
    {
        public ModalLayer Layer { get; } = layer;

        /// <summary>Lets go of this hold and no other; a second time does nothing.</summary>
        public void Dispose()
        {
            if (stack._holds.Remove(this))
            {
                stack.Changed?.Invoke();
            }
        }
    }
}
