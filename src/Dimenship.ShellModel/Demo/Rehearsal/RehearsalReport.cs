using System.Globalization;
using System.Text;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The numbers a rehearsal is judged against, taken from the spec's wording and not tuned to what
/// the demo happens to do. "Under ten minutes" is <see cref="TotalMs"/>; "a still screen for more
/// than a few seconds" is <see cref="StillMs"/>, this plan's reading of a few; "slow by its third
/// appearance" is <see cref="LateBriefingFrom"/>, and from that briefing on a reveal may take the
/// later pace's whole length plus <see cref="LateBriefingSlackMs"/> and no more. Limits that lived
/// in the report's comparisons would let a retune of one pass without anyone seeing the number move.
/// </summary>
public sealed record RehearsalLimits(long TotalMs, long StillMs, int LateBriefingFrom, long LateBriefingSlackMs)
{
    /// <summary>The spec's own limits.</summary>
    public static readonly RehearsalLimits Spec = new(600_000, 3_000, 3, 200);
}

/// <summary>
/// One of the demo spec's D1 beat-time targets: a numbered, named stretch of the demo, the director's
/// beats it is made of, and the time it is meant to take. A stretch can span several beats (the
/// corridor trip and the recording it brings are one target), so a
/// target names beat ids and sums them rather than being one beat's own number.
/// </summary>
public sealed record RehearsalTarget(int Number, string Name, IReadOnlyList<string> BeatIds, long TargetMs);

/// <summary>The D1 targets, in the order the demo plays them.</summary>
public static class RehearsalTargets
{
    /// <summary>
    /// The eleven rows, summing to 10:00 (<c>docs/superpowers/specs/2026-12-24-demo-teaches-the-miners-design.md</c>,
    /// Decision 6). They were set from a rehearsal: the two mining trips ran over 1:00 and have 1:15, and the pad, the
    /// lawyer and the evidence bot ran well under and have 0:30. The miners' lesson has 1:30, which is its run with the
    /// trip's replay and the simulation in it and 18 s of talk, rounded up to 15 s, and the intro has 0:30, since what
    /// one row gains another gives up (<c>2026-12-27-demo-shows-why-and-tries-it-design.md</c>, Decision 7). A short beat that belongs to its neighbour shares its
    /// row, because a row of its own would hold a target too small to judge; every beat is in exactly
    /// one row (<c>D1_CountsEveryBeatOnce</c>).
    /// </summary>
    public static IReadOnlyList<RehearsalTarget> D1 { get; } = new[]
    {
        new RehearsalTarget(0, "Intro", new[] { "intro" }, 30_000),
        new RehearsalTarget(1, "Build the first Launch Pad", new[] { "build_pad" }, 30_000),
        new RehearsalTarget(2, "Assemble the extraction bot", new[] { "extraction_bot" }, 45_000),
        new RehearsalTarget(3, "Extraction mission", new[] { "rift" }, 75_000),
        new RehearsalTarget(4, "Teach the pad to unload itself", new[] { "automate_pad" }, 45_000),
        new RehearsalTarget(5, "The lawyer", new[] { "lawyer" }, 30_000),
        new RehearsalTarget(6, "Assemble the evidence bot", new[] { "evidence_bot" }, 30_000),
        new RehearsalTarget(7, "Watch the night again", new[] { "watch", "lead", "answer" }, 105_000),
        new RehearsalTarget(8, "While Mara checks", new[] { "prepare" }, 75_000),
        new RehearsalTarget(9, "Teach the miners", new[] { "tune_miners" }, 90_000),
        new RehearsalTarget(10, "Mara's reply", new[] { "reply" }, 45_000),
    };
}

/// <summary>One target's line in the report: what it was given, how long it ran and how much of that the game spent.</summary>
public sealed record RehearsalRow(int Number, string Name, long TargetMs, long RunMs, long WaitingMs);

/// <summary>
/// A rehearsal's verdict on the demo: a table against the D1 targets, the findings the limits turn
/// up, and, when the autopilot could not get through, where it stopped. It is a pure function of the
/// <see cref="RehearsalLog"/>, so a report is the same whether the run was live or recorded, and it
/// is written in the invariant culture with every line ending <c>\n</c>, because a report that
/// differs between the build laptop and the meeting laptop cannot be diffed.
/// </summary>
public sealed record RehearsalReport(
    IReadOnlyList<RehearsalRow> Rows,
    long TotalMs,
    IReadOnlyList<string> Findings,
    IReadOnlyList<long> BriefingRevealMs,
    string? Incomplete)
{
    /// <summary>
    /// Judges a log. A row sums every span whose beat id its target lists, and the total is the sum
    /// of the rows, so a beat no target names does not count toward a limit nothing displays.
    /// Findings are in a fixed order (total, runs, waiting, stills, briefings) so two reports of one
    /// run read alike. A length a finding judges against a limit is printed rounded up and the limit
    /// as the table prints it, so the sentence can never show a value over its limit as equal to it.
    /// </summary>
    public static RehearsalReport Of(RehearsalLog log, IReadOnlyList<RehearsalTarget> targets, RehearsalLimits limits)
    {
        var rows = new List<RehearsalRow>();
        foreach (var target in targets)
        {
            long run = 0, waiting = 0;
            foreach (var span in log.Beats)
            {
                if (target.BeatIds.Contains(span.BeatId))
                {
                    run += span.EndMs - span.StartMs;
                    waiting += span.WaitingMs;
                }
            }

            rows.Add(new RehearsalRow(target.Number, target.Name, target.TargetMs, run, waiting));
        }

        var total = rows.Sum(r => r.RunMs);
        var findings = new List<string>();

        if (total > limits.TotalMs)
        {
            findings.Add($"Total {ClockOver(total)} is over {Clock(limits.TotalMs)}");
        }

        foreach (var row in rows.Where(r => r.RunMs > r.TargetMs))
        {
            findings.Add($"Beat {Number(row.Number)} ({row.Name}) ran {ClockOver(row.RunMs)} against a target of {Clock(row.TargetMs)}");
        }

        foreach (var row in rows.Where(r => r.WaitingMs > r.TargetMs))
        {
            findings.Add($"Beat {Number(row.Number)} ({row.Name}) spent {ClockOver(row.WaitingMs)} waiting on the game, more than its target of {Clock(row.TargetMs)}");
        }

        foreach (var still in log.Stills.Where(s => s.LengthMs >= limits.StillMs))
        {
            findings.Add($"Nothing moved for {SecondsOver(still.LengthMs)} s at {Clock(still.StartMs)} in {still.BeatId}");
        }

        var budget = GlassMotion.Total(GlassPace.Later, true) + limits.LateBriefingSlackMs;
        for (var i = 0; i < log.BriefingRevealMs.Count; i++)
        {
            var ordinal = i + 1;
            if (ordinal >= limits.LateBriefingFrom && log.BriefingRevealMs[i] > budget)
            {
                findings.Add($"Briefing {Number(ordinal)} took {SecondsOver(log.BriefingRevealMs[i])} s to reveal, over {Seconds(budget)} s");
            }
        }

        string? incomplete = null;
        if (log.Stopped is { } stopped)
        {
            incomplete = $"could not {stopped.Step} ({stopped.Reason}) in {stopped.BeatId} at {Clock(stopped.AtMs)}";
        }
        else if (!log.Finished)
        {
            incomplete = "the demo did not finish";
        }

        return new RehearsalReport(rows, total, findings, log.BriefingRevealMs.ToArray(), incomplete);
    }

    /// <summary>2 if the run could not finish, else 1 if it has any finding, else 0: the exit status a script can branch on.</summary>
    public int ExitCode => Incomplete is not null ? 2 : Findings.Count > 0 ? 1 : 0;

    /// <summary>
    /// The report as Markdown. The presenter pace is printed with the window because the numbers are
    /// only the numbers of that pace at that size.
    /// </summary>
    public string ToMarkdown(string resolution, PresenterPace pace)
    {
        var sb = new StringBuilder();
        sb.Append("# Demo rehearsal\n\n");

        var result = Incomplete is not null
            ? $"INCOMPLETE — {Incomplete}"
            : Findings.Count > 0 ? $"FINDINGS ({Number(Findings.Count)})" : "CLEAN";
        sb.Append("Result: ").Append(result).Append("\n\n");

        sb.Append($"Window: {resolution} · Presenter pace: briefing {Seconds(pace.ReadBriefingMs)} s, plate {Seconds(pace.ReadPlateMs)} s\n\n");

        sb.Append("| # | Beat | Target | Run | Waiting |\n");
        sb.Append("| --- | --- | --- | --- | --- |\n");
        foreach (var row in Rows)
        {
            sb.Append($"| {Number(row.Number)} | {row.Name} | {Clock(row.TargetMs)} | {Clock(row.RunMs)} | {Clock(row.WaitingMs)} |\n");
        }

        sb.Append($"| | Total | {Clock(Rows.Sum(r => r.TargetMs))} | {Clock(TotalMs)} | |\n\n");

        sb.Append("## Findings\n");
        if (Findings.Count == 0)
        {
            sb.Append("- none\n");
        }

        foreach (var finding in Findings)
        {
            sb.Append("- ").Append(finding).Append('\n');
        }

        sb.Append("\n## Briefings\n");
        if (BriefingRevealMs.Count == 0)
        {
            sb.Append("- none\n");
        }

        for (var i = 0; i < BriefingRevealMs.Count; i++)
        {
            sb.Append($"{Number(i + 1)}. {Seconds(BriefingRevealMs[i])} s\n");
        }

        return sb.ToString();
    }

    private static string Number(long n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// m:ss, the seconds floored, from integers alone. The table, the limits and every time of day
    /// print this way, so a row reads the same in every report of one run.
    /// </summary>
    private static string Clock(long ms) => ClockOfSeconds(ms / 1000);

    /// <summary>
    /// m:ss with the seconds rounded up, for a value a finding judges over a limit. Floored, a beat
    /// one millisecond over its half minute printed "ran 0:30 against a target of 0:30", a finding
    /// that contradicts itself; rounded up, a value over its limit never prints equal to or under it.
    /// </summary>
    private static string ClockOver(long ms) => ClockOfSeconds((ms + 999) / 1000);

    private static string ClockOfSeconds(long whole) =>
        string.Create(CultureInfo.InvariantCulture, $"{whole / 60}:{whole % 60:00}");

    /// <summary>Seconds to one decimal, the tenth floored, from integers alone.</summary>
    private static string Seconds(long ms) => SecondsOfTenths(ms / 100);

    /// <summary>
    /// Seconds to one decimal with the tenth rounded up, for a length a finding judges against a
    /// limit, for the reason <see cref="ClockOver"/> gives: a reveal one millisecond over its budget
    /// printed the same tenth on both sides of "over".
    /// </summary>
    private static string SecondsOver(long ms) => SecondsOfTenths((ms + 99) / 100);

    private static string SecondsOfTenths(long tenths) =>
        string.Create(CultureInfo.InvariantCulture, $"{tenths / 10}.{tenths % 10}");
}
