using Dimenship.Core.Programs;

namespace Dimenship.Core.Content;

/// <summary>
/// Whether something is closed to the player by the story (launch holoscreen spec, step C, for a site;
/// <c>docs/superpowers/specs/2026-12-27-bots-fight-a-drone-swarm-design.md</c>, Decision 20, for what bots are made for and
/// of): the one question over the flag it names in content, a scenario's <see cref="Scenario.StoryLocks"/> and the story flags
/// a world has recorded.
/// <para>
/// A thing is closed only when all three say so: the campaign honours locks, content names a flag for it,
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
/// <para>
/// A site, a computer's scan, a purpose and a fitting that is no tool name their own flag. <b>A tool is closed with the purpose it is for, and a program
/// with the purpose it is written for</b>, and neither has a flag in content: two flags for one trade would one day open a weapon nobody
/// can launch with, or a program for a bot nobody can build.
/// </para>
/// </summary>
public static class StoryLock
{
    /// <summary>
    /// The flag <paramref name="site"/> waits for, or null when it is open: null when
    /// <paramref name="storyLocks"/> is false, when the site has no <see cref="StratumDefinition.Unlock"/>,
    /// or when <paramref name="flags"/> holds it.
    /// </summary>
    public static string? ClosedBy(StratumDefinition site, bool storyLocks, IReadOnlyCollection<string> flags) =>
        Waits(site.Unlock, storyLocks, flags);

    /// <summary>The flag a purpose waits for, or null when it is open.</summary>
    public static string? ClosedBy(PurposeDefinition purpose, bool storyLocks, IReadOnlyCollection<string> flags) =>
        Waits(purpose.Unlock, storyLocks, flags);

    /// <summary>The flag a fitting waits for, or null when it is open: a tool's is its purpose's.</summary>
    public static string? ClosedBy(FittingDefinition fitting, ContentCatalog catalog, bool storyLocks, IReadOnlyCollection<string> flags) =>
        fitting.Tool is { } tool
            ? catalog.Purpose(tool.Purpose) is { } purpose ? ClosedBy(purpose, storyLocks, flags) : null
            : Waits(fitting.Unlock, storyLocks, flags);

    /// <summary>The flag a computer's scan waits for, or null when it is open.</summary>
    public static string? ClosedBy(ComputerScan scan, bool storyLocks, IReadOnlyCollection<string> flags) =>
        Waits(scan.Unlock, storyLocks, flags);

    /// <summary>
    /// Whether anything waits for this flag: a site, or a computer's scan. The one answer for the command that records a flag and the
    /// check of a loaded save, or a flag the game had just recorded would refuse its own save. A purpose and a fitting are not asked: the
    /// loader lets them name only a flag some site waits for.
    /// </summary>
    public static bool IsWaitedFor(string flag, ContentCatalog catalog) =>
        catalog.Strata.Any(s => s.Unlock == flag) || catalog.Computers.Any(c => c.Scan.Unlock == flag);

    /// <summary>The flag a program of this kind waits for, or null when it is open: its purpose's, and none for a facility's.</summary>
    public static string? ClosedBy(ProgramFor program, ContentCatalog catalog, bool storyLocks, IReadOnlyCollection<string> flags) =>
        program.Purpose is { } work && catalog.Purpose(work) is { } purpose ? ClosedBy(purpose, storyLocks, flags) : null;

    /// <summary>
    /// The first fitting of a build the story keeps back, in socket order, or null when it may be ordered. The refusal names it, so a
    /// player told of one is not left to guess which of five.
    /// </summary>
    public static FittingDefinition? FirstClosed(BotBuild build, ContentCatalog catalog, bool storyLocks, IReadOnlyCollection<string> flags) =>
        build.Sockets.Select(s => s.Fitting is { } id ? catalog.Fitting(id) : null)
            .FirstOrDefault(f => f is not null && ClosedBy(f, catalog, storyLocks, flags) is not null);

    /// <summary>What a command that names something closed is refused with, a site, a part or a purpose alike.</summary>
    public static string Refusal(string label) => $"{label} is closed until the story reaches it.";

    private static string? Waits(string? unlock, bool storyLocks, IReadOnlyCollection<string> flags) =>
        storyLocks && unlock is { } flag && !flags.Contains(flag) ? flag : null;

    /// <summary>The same test as <see cref="ClosedBy(StratumDefinition, bool, IReadOnlyCollection{string})"/>, as a bool: true when the site is open.</summary>
    public static bool IsOpen(StratumDefinition site, bool storyLocks, IReadOnlyCollection<string> flags) =>
        ClosedBy(site, storyLocks, flags) is null;
}
