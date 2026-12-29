namespace Dimenship.ShellModel.Launch;

/// <summary>
/// Why a mission type or a site on the launch holoscreen cannot be chosen: <paramref name="Tag"/> is what it waits for in capitals, and
/// <paramref name="Reason"/> the sentence under it, which says what would open it. They come together because there is more than one kind of lock: a
/// view that chose the tag itself would one day write that a request is awaited over a site the player has only to scan for.
/// </summary>
public sealed record LaunchLock(string Tag, string Reason);
