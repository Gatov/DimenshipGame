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
/// failed trip, its debrief, the fix and the second trip are one target of three minutes), so a
/// target names beat ids and sums them rather than being one beat's own number.
/// </summary>
public sealed record RehearsalTarget(int Number, string Name, IReadOnlyList<string> BeatIds, long TargetMs);

/// <summary>The D1 targets, in the order the demo plays them.</summary>
public static class RehearsalTargets
{
    /// <summary>
    /// The ten rows, summing to the publisher demo spec's 9:45. The demo that watches the night again
    /// (<c>docs/superpowers/specs/2026-12-14-demo-watches-the-night-again-design.md</c>, Decision 9)
    /// added the wait for Mara and her reply and rebalanced the rest from the last rehearsal's actual
    /// times to keep the total; its numbers are Claude's. Its first rehearsal ran the fail-and-fix stretch
    /// in 2:34 against the spec's 2:15 and the wait in 0:42 against 1:30, so 30 s moved from the wait to
    /// the stretch (2:45 and 1:00), the total unchanged. The debrief is part of the fix's stretch and
    /// has no row of its own, because a row of its own would count its time twice; every beat is in
    /// exactly one row (<c>D1_CountsEveryBeatOnce</c>).
    /// </summary>
    public static IReadOnlyList<RehearsalTarget> D1 { get; } = new[]
    {
        new RehearsalTarget(0, "Intro", new[] { "intro" }, 45_000),
        new RehearsalTarget(1, "Build the first Launch Pad", new[] { "build_pad" }, 60_000),
        new RehearsalTarget(2, "Assemble the extraction bot", new[] { "extraction_bot" }, 45_000),
        new RehearsalTarget(3, "Extraction mission", new[] { "rift" }, 60_000),
        new RehearsalTarget(4, "The lawyer", new[] { "lawyer" }, 30_000),
        new RehearsalTarget(5, "Assemble the evidence bot", new[] { "evidence_bot" }, 45_000),
        new RehearsalTarget(6, "Program it", new[] { "program" }, 45_000),
        new RehearsalTarget(7, "Fail, debrief, fix, succeed", new[] { "watch", "debrief", "fix", "lead" }, 165_000),
        new RehearsalTarget(8, "While Mara checks", new[] { "prepare" }, 60_000),
        new RehearsalTarget(9, "Mara's reply", new[] { "reply" }, 30_000),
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

        sb.Append($"Window: {resolution} · Presenter pace: briefing {Seconds(pace.ReadBriefingMs)} s, plate {Seconds(pace.ReadPlateMs)} s, debrief {Seconds(pace.ReadDebriefMs)} s\n\n");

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
