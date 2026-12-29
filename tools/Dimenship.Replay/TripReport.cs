using System.Security.Cryptography;
using System.Text;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Trips;
using static Dimenship.Replay.ReplayReport;
using static System.FormattableString;

namespace Dimenship.Replay;

/// <summary>
/// Every shipped rock field and fight flown over many seeds and written out whole: the legs, the reasons, the shots, what broke, what
/// landed and the player's own report of it. <c>tools/replay-diff.sh</c> compares it with the base's, so that a refactor of the flight, the cut
/// or the fight is held to the trips it flew before.
/// <para>
/// The replay scripts are no substitute. They fly only the crews their policies launch, only to the mine, and their reports have the
/// tonnage of a trip and nothing of how it was flown. This has no vessel and no clock: a trip is a function of the site, the crew and the
/// seed (<see cref="FieldRun"/>), so it is asked for directly.
/// </para>
/// <para>
/// A crew is one bot or as many as the site and the craft take, each on one basic set of the site's purpose and the first program shipped
/// for it. Those are the builds a player starts with, and content already holds them to being fit for the work, so a retune cannot leave
/// this list naming a bot that no longer flies.
/// </para>
/// </summary>
public static class TripReport
{
    public const int Seeds = 50;

    public static string Format(ContentCatalog catalog, int seeds = Seeds)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var pad = catalog.Facilities.First(f => f.CraftBays > 0);
        var text = new StringBuilder();
        Line(text, "# Trips");
        Line(text);
        Line(text, $"- Content version: `{catalog.ContentVersion}`");
        foreach (var site in catalog.Strata.Where(s => s.Field is not null))
        {
            var purpose = site.Purpose!.Value;
            var program = catalog.FirstProgramFor(ProgramFor.OfPurpose(purpose))!;
            foreach (var set in catalog.Purpose(purpose)!.BasicSets)
            {
                foreach (var bots in new[] { 1, Math.Min(site.BotLimit, pad.CraftBays!.Value) }.Distinct())
                {
                    var crew = Enumerable.Range(1, bots).Select(bay => new CrewMember(set, program, bay)).ToList();
                    for (var seed = 1; seed <= seeds; seed++)
                    {
                        Line(text);
                        Line(text, Invariant($"## {site.Id}, {bots} x {set.Frame}, seed {seed}"));
                        Line(text);
                        Trip(text, FieldTrace.Of(site, pad, crew, catalog, (ulong)seed));
                    }
                }
            }
        }

        return text.ToString();
    }

    private static void Trip(StringBuilder text, FieldTrace trace)
    {
        var run = trace.Run;
        Line(text, Invariant($"Landed {run.Landed} of {run.Hold} {run.Item} in {run.WorkTicks} ticks{(run.Lost ? ", lost" : "")}"));
        for (var i = 0; i < run.Rocks.Count; i++)
        {
            Line(text, Invariant($"- rock {i + 1} at {At(run.Rocks[i].At)} of {run.Rocks[i].Load}"));
        }

        for (var bot = 0; bot < run.Bots.Count; bot++)
        {
            var name = Invariant($"bot {bot + 1}");
            Legs(text, name, run.Bots[bot]);
            foreach (var entry in trace.Bots[bot])
            {
                Line(text, $"- {name} why {Why(entry)}");
            }

            var end = run.Outcomes[bot];
            var broken = end.Broken.Count == 0 ? "nothing" : string.Join(", ", end.Broken.Select(p => $"{p.Socket} {p.Kind}"));
            Line(text, Invariant($"- {name} left: {end.Left}, down: {Tick(end.DownAt, "never")}, broken: {broken}"));
        }

        if (run.Swarm is not null)
        {
            Fight(text, run);
        }

        var crew = run.Bays.ToDictionary(bay => bay, bay => Invariant($"BOT {bay}"));
        foreach (var note in run.Report)
        {
            Line(text, Invariant($"- told at {Tick(note.At, "the end")}: {RunNoteText.Of(note, crew)}"));
        }
    }

    /// <summary>
    /// The drones, each shot, and where every flier was at every tick. A steered flight does not go straight between a leg's two ends, and its
    /// path is a place and a speed a tick, so the path is written as its hash: enough to say that a flight changed, where the legs and
    /// the shots beside it say how.
    /// </summary>
    private static void Fight(StringBuilder text, FieldRun run)
    {
        for (var bot = 0; bot < run.Bots.Count; bot++)
        {
            Line(text, Invariant($"- bot {bot + 1} path {Hash(run.BotPath(bot))}"));
        }

        for (var drone = 0; drone < run.Drones.Count; drone++)
        {
            var name = Invariant($"drone {drone + 1}");
            Legs(text, name, run.Drones[drone]);
            Line(text, Invariant($"- {name} path {Hash(run.DronePath(drone))}, down: {Tick(run.DroneDownAt(drone), "never")}"));
        }

        foreach (var shot in run.Shots)
        {
            var (from, to) = shot.ByDrone ? ("drone", "bot") : ("bot", "drone");
            Line(text, Invariant($"- shot at {shot.At}, {from} {shot.Shooter} on {to} {shot.Target} for {shot.Damage}"));
        }
    }

    private static void Legs(StringBuilder text, string name, IReadOnlyList<BotLeg> legs)
    {
        foreach (var leg in legs)
        {
            Line(text, Invariant(
                $"- {name} {leg.Kind} {leg.Start} to {leg.End}, {(leg.IsScrap ? "scrap" : "target")} {leg.Rock}, {At(leg.From)} to {At(leg.To)}, cargo {leg.CargoBefore} to {leg.CargoAfter}"));
        }
    }

    /// <summary>
    /// One entry of a bot's trace. The numbers a candidate was weighed by are written in the order of their names, since a dictionary
    /// promises none and a report may not differ by it.
    /// </summary>
    private static string Why(TraceEntry entry)
    {
        var weighed = entry.Weighed?.Candidates.Select(c => Invariant(
            $"{c.Number} ({string.Join(" ", c.Numbers.OrderBy(n => n.Key, StringComparer.Ordinal).Select(n => Invariant($"{n.Key} {n.Value}")))}) {(c.Place is { } place ? Invariant($"placed {place}") : Invariant($"refused by {c.RefusedBy}"))}"));
        return Invariant($"{entry.Cause} at {entry.At}, target {entry.Rock}, action {entry.Action}, picked at {entry.PickedAt}, recall {entry.Recall}, lack {entry.Lack}")
            + (weighed is null ? "" : $", of {string.Join("; ", weighed)}");
    }

    private static string Tick(long? at, string without) => at is { } tick ? Invariant($"{tick}") : without;

    private static string At(FieldPoint point) => Invariant($"({point.X}, {point.Y})");

    private static string Hash(IReadOnlyList<Flier> path) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        string.Join("\n", path.Select(f => Invariant($"{f.At.X} {f.At.Y} {f.Velocity.X} {f.Velocity.Y}"))))));
}
