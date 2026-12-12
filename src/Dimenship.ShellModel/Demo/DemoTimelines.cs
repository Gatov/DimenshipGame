using Dimenship.Core.Content;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The demo's mission scenes as timelines: the Rift's authored mining trip, and the archive's
/// bot laid out from the walk the debrief judges under one authored patrol.
/// </summary>
/// <remarks>
/// The archive's bot is built from <see cref="ArchiveRetrieval.Walk"/> and from nothing else, so
/// what is drawn is what the debrief says: an alarm exists exactly when the walk was scorched and a
/// sample exactly when it was recovered. The patrol is the same list for every program (publisher
/// demo spec D2), which is what makes the second run replay the first with only the program
/// different. What happens here is authored and confined to the far side of the launch (D6); none
/// of it is read by the kernel.
/// </remarks>
public static class DemoTimelines
{
    /// <summary>The permille of the work span at which the patrol reaches the shelf and leaves it.</summary>
    public const int PatrolArrives = 350, PatrolLeaves = 650;

    private const string Landing = ArchiveRetrieval.Landing, Seam = "seam";
    private const string PatrolPost = "patrol_post", PatrolWatch = "patrol_watch";

    private const int MoveLength = 200, WaitedLength = 50, SampleLength = 100, AlarmLength = 150, ReturnLength = 200;
    private const int WorkSpan = 1000;

    private static readonly StratumId RiftSite = new("shallow_rift");
    private static readonly StratumId ArchiveSite = new("native_archive");

    /// <summary>The sites that have a scene. A trip to any other has nothing to animate.</summary>
    public static IReadOnlyCollection<StratumId> Sites { get; } = new[] { RiftSite, ArchiveSite };

    /// <summary>
    /// The timeline of <paramref name="site"/>, or null for a site with no scene. The archive with
    /// no program is the preset's trip, so a scene shown before any launch has something to show.
    /// </summary>
    public static MissionTimeline? For(StratumId site, MissionProgram? program)
    {
        if (site == RiftSite)
            return Rift();
        if (site == ArchiveSite)
            return Archive(ArchiveRetrieval.Walk(program ?? ArchiveRetrieval.Preset));
        return null;
    }

    /// <summary>The Shallow Rift: out to the seam, mine, back. There is no patrol.</summary>
    public static MissionTimeline Rift() => new(
        new[]
        {
            new TimelineEvent(TimelineEventKind.Move, Landing, Seam, 0, 200),
            new TimelineEvent(TimelineEventKind.Mine, Seam, Seam, 200, 800),
            new TimelineEvent(TimelineEventKind.Return, Seam, Landing, 800, 1000),
        },
        Array.Empty<TimelineEvent>());

    /// <summary>
    /// The Native Strata Archive for <paramref name="walk"/>. The patrol does not read the walk.
    /// </summary>
    public static MissionTimeline Archive(MissionWalk walk) => new(BotEvents(walk), Patrol());

    private static IReadOnlyList<TimelineEvent> Patrol() => new[]
    {
        new TimelineEvent(TimelineEventKind.Move, PatrolPost, PatrolWatch, 150, PatrolArrives),
        new TimelineEvent(TimelineEventKind.Hold, PatrolWatch, PatrolWatch, PatrolArrives, PatrolLeaves),
        new TimelineEvent(TimelineEventKind.Move, PatrolWatch, PatrolPost, PatrolLeaves, 850),
    };

    /// <summary>
    /// Lays the walk's steps end to end from the start of the span, each beginning where the last
    /// ended. A bot that is not at the landing when its program ends is recalled, because the kernel
    /// brings it home either way and the craft must not leave without it. A layout longer than the
    /// span is scaled to fit rather than cut, so a long program is quicker, never truncated.
    /// </summary>
    private static IReadOnlyList<TimelineEvent> BotEvents(MissionWalk walk)
    {
        var events = new List<TimelineEvent>();
        var at = Landing;
        var t = 0;

        void Add(TimelineEventKind kind, string to, int length)
        {
            events.Add(new TimelineEvent(kind, at, to, t, t + length));
            t += length;
            at = to;
        }

        foreach (var step in walk.Steps)
        {
            switch (step.Kind)
            {
                case WalkStepKind.MoveTo:
                    Add(TimelineEventKind.Move, step.Waypoint ?? at, MoveLength);
                    break;
                case WalkStepKind.WaitForPatrol:
                    // Until the patrol has left, or a short beat when it already has.
                    Add(TimelineEventKind.Wait, at, t < PatrolLeaves ? PatrolLeaves - t : WaitedLength);
                    break;
                case WalkStepKind.TakeSample:
                    Add(TimelineEventKind.Sample, at, SampleLength);
                    break;
                case WalkStepKind.Scorched:
                    Add(TimelineEventKind.Alarm, at, AlarmLength);
                    Add(TimelineEventKind.Return, Landing, ReturnLength);
                    break;
                case WalkStepKind.ReturnToCraft:
                    Add(TimelineEventKind.Return, Landing, ReturnLength);
                    break;
            }
        }

        if (at != Landing)
            Add(TimelineEventKind.Return, Landing, ReturnLength);

        if (t <= WorkSpan)
            return events;

        var scaled = events
            .Select(e => e with { Start = e.Start * WorkSpan / t, End = e.End * WorkSpan / t })
            .ToList();
        scaled[^1] = scaled[^1] with { End = WorkSpan };
        return scaled;
    }
}
