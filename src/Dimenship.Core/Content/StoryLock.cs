namespace Dimenship.Core.Content;

/// <summary>
/// Whether a site is closed to launches by the story (launch holoscreen spec, step C): the one
/// question over a site's <see cref="StratumDefinition.Unlock"/>, a scenario's
/// <see cref="Scenario.StoryLocks"/> and the story flags a world has recorded.
/// <para>
/// A site is closed only when all three say so: the campaign honours locks, the site names a flag,
/// and that flag has not been recorded. It answers the <b>flag a site waits for</b> and not just a
/// bool, because the launch's refusal and the holoscreen's locked reason are worded from it and
/// neither should read the site's field a second way. It is pure and holds nothing, so the engine's
/// launch check, the shell's composer and the plate's trigger all ask the same function, and a rule
/// that one of them re-derived would one day hide a launch the kernel takes or offer one it refuses.
/// </para>
/// <para>
/// The kernel never decides when a story beat happens. Nothing here reads a clock or a tick; the
/// flags are whatever the shell has told the world.
/// </para>
/// </summary>
public static class StoryLock
{
    /// <summary>
    /// The flag <paramref name="site"/> waits for, or null when it is open: null when
    /// <paramref name="storyLocks"/> is false, when the site has no <see cref="StratumDefinition.Unlock"/>,
    /// or when <paramref name="flags"/> holds it.
    /// </summary>
    public static string? ClosedBy(StratumDefinition site, bool storyLocks, IReadOnlyCollection<string> flags)
    {
        if (!storyLocks || site.Unlock is not { } flag)
        {
            return null;
        }

        return flags.Contains(flag) ? null : flag;
    }

    /// <summary>The same test as <see cref="ClosedBy"/>, as a bool: true when the site is open.</summary>
    public static bool IsOpen(StratumDefinition site, bool storyLocks, IReadOnlyCollection<string> flags) =>
        ClosedBy(site, storyLocks, flags) is null;
}
