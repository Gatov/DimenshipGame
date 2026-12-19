namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What a presenter can ask of the demo from the keyboard: put the current beat back as it opened,
/// step to the beat before or after it, or run the factory through the wait in front of them. It is
/// an enum in the engine-free assembly so the key table (F5 to F8) and the kit that answers it
/// agree on the set of commands without either knowing how the other is built. Members are appended,
/// never inserted.
/// </summary>
public enum PresenterCommand
{
    /// <summary>Reload the checkpoint of the beat on screen.</summary>
    Reset,

    /// <summary>Reload the checkpoint of the beat before it.</summary>
    Previous,

    /// <summary>Reload the checkpoint of the beat after it.</summary>
    Next,

    /// <summary>Advance time through the wait in progress and stop where it ends.</summary>
    FastForward,
}
