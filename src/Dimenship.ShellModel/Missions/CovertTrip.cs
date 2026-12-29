using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>A stretch of the work, in permille of it.</summary>
public sealed record Span(int Start, int End)
{
    public bool Holds(int permille) => Start <= permille && permille < End;
}

/// <summary>When a bot's camouflage works: it comes on over <paramref name="On"/>, holds, and goes off over <paramref name="Off"/>.</summary>
public sealed record Disguise(Span On, Span Off);

/// <summary>What the recording's clock reads, in seconds after midnight, at a permille of the work.</summary>
public sealed record TimecodeKey(int Permille, int Seconds);

/// <summary>What the bot is doing under cover at a moment. A whole second of timecode, so a pose changes when the numerals do.</summary>
/// <param name="DisguisePermille">How far it has become a ceiling light: 0 a machine, 1000 a light.</param>
public sealed record CovertPose(bool Recording, int DisguisePermille, int TimecodeSeconds)
{
    /// <summary>Whether it passes for a light, which the feed's header says in words so that colour is never the only sign.</summary>
    public bool Disguised => DisguisePermille >= 1000;

    /// <summary>The timecode as a recorder writes it.</summary>
    public string Timecode => FormattableString.Invariant(
        $"{TimecodeSeconds / 3600:00}:{TimecodeSeconds / 60 % 60:00}:{TimecodeSeconds % 60:00}");
}

/// <summary>
/// A trip on which the bot is not to be seen: everything about the evidence mission that is not a bot going from place to
/// place (<c>2026-12-17-evidence-drone-design.md</c>). It is authored whole and always succeeds, so there is nothing here to
/// resolve: when the bot is a light, when it records, what the recording's clock reads, and who walks through it.
/// </summary>
/// <param name="Disguise">When the bot passes for a light, or null for a bot with nothing to hide it, which does all the rest as a machine.</param>
/// <param name="Ripples">When the way in from the next stratum stands open.</param>
/// <param name="Timecode">
/// The clock's keys, in order, linear between. Half an hour of night is filmed in half a minute, so the numerals run fast
/// over the empty corridor and at one second a second while someone is in it; nothing else on the scene changes speed.
/// </param>
/// <param name="Walk">The witness's walk: moves, and holds where she stops.</param>
/// <param name="LabOpens">When the door she comes out of swings open.</param>
/// <param name="LabShuts">When it swings shut behind her.</param>
/// <param name="Errand">What she does at the door she leaves by, which stands wedged open from then on.</param>
public sealed record CovertTrip(
    Disguise? Disguise,
    Span Recording,
    IReadOnlyList<Span> Ripples,
    IReadOnlyList<TimecodeKey> Timecode,
    IReadOnlyList<Gaze> Gazes,
    IReadOnlyList<TimelineEvent> Walk,
    Span LabOpens,
    Span LabShuts,
    DoorErrand Errand)
{
    /// <summary>The place the ripple stands on, which every covert trip's scene must place.</summary>
    public const string Ripple = "ripple";

    /// <summary>What the bot is doing at <paramref name="permille"/> of the work and <paramref name="subPermille"/> thousandths of the next.</summary>
    public CovertPose At(int permille, int subPermille = 0)
    {
        var micro = (permille * 1000L) + Math.Clamp(subPermille, 0, 999);
        var worn = Disguise is { } disguise ? Through(disguise.On, micro) - Through(disguise.Off, micro) : 0;
        return new CovertPose(Recording.Holds(permille), worn, Seconds(micro));
    }

    /// <summary>The bot's <paramref name="events"/> as the flight that draws them, stood on the scene's <paramref name="places"/>.</summary>
    public static IReadOnlyList<HoverLeg> FlightOf(IReadOnlyList<TimelineEvent> events, IReadOnlyDictionary<string, (int X, int Y)> places) =>
        events.Select(e => new HoverLeg(ActOf(e.Kind), places[e.From], places[e.To], e.Start, e.End)).ToArray();

    /// <summary>The witness's walk as the gait that draws it, stood on the scene's <paramref name="places"/>.</summary>
    public IReadOnlyList<WalkLeg> WalkOn(IReadOnlyDictionary<string, (int X, int Y)> places) =>
        Walk.Select(e => new WalkLeg(places[e.From], places[e.To], e.Start, e.End)).ToArray();

    private static HoverAct ActOf(TimelineEventKind kind) => kind switch
    {
        TimelineEventKind.Hover => HoverAct.Fly,
        TimelineEventKind.Look => HoverAct.Look,
        TimelineEventKind.Rise => HoverAct.Rise,
        TimelineEventKind.Grip => HoverAct.Grip,
        TimelineEventKind.Cling => HoverAct.Cling,
        TimelineEventKind.Drop => HoverAct.Drop,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not something a covert bot does."),
    };

    private static int Through(Span span, long micro) =>
        (int)Math.Clamp((micro - (span.Start * 1000L)) / (span.End - span.Start), 0, 1000);

    private int Seconds(long micro)
    {
        var before = Timecode[0];
        foreach (var key in Timecode)
        {
            var at = key.Permille * 1000L;
            if (micro < at)
            {
                var from = before.Permille * 1000L;
                return before == key ? key.Seconds : (int)(before.Seconds + ((key.Seconds - before.Seconds) * (micro - from) / (at - from)));
            }

            before = key;
        }

        return before.Seconds;
    }
}
