using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// How a program's fights came out (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 5), over every trip the vessel keeps:
/// how many it flew and won, and their bills in one. It is added up from the trips and stored nowhere, as a bot's record is.
/// <para>
/// <b>A fight counts when the program that flew it has this one's id and this one's rules.</b> By the id alone a program just rewritten would be
/// credited with what its old rules won, and a player who changes a line to see what it does would never see it. What a rule is called is no part of
/// that, since a renamed one flies as it did. A trip keeps its own copy of the rules, so
/// both can be asked.
/// </para>
/// <para>
/// <b>And only while it flies today as it flew</b> (<see cref="MissionReplay.FliesOtherwise"/>). A run is worked out again under today's catalog, so of a
/// trip from before a retune it would tell a fight that never happened. What either rule leaves out is counted and said, or an edit would
/// look like a record that was lost.
/// </para>
/// <para>
/// In a crew of two each program has its own bots' share of the bill, and the fight and its win once.
/// </para>
/// </summary>
/// <param name="Bill">The bills of the fights counted, in one, and null while there are none.</param>
/// <param name="EarlierRules">Fights left out because the program was edited since. One the numbers have changed for too is counted here alone.</param>
/// <param name="OlderNumbers">Fights left out because the catalog was retuned since.</param>
public sealed record ProgramRecord(int Fights, int Won, FightBill? Bill, int EarlierRules, int OlderNumbers)
{
    /// <summary>
    /// The record of <paramref name="program"/> as the vessel runs it, or null when no fight that is home was flown by a program of its id, which is
    /// every program that is no fighter's. A fight still away is not counted: its run is known from the arrival, and would tell how it ends.
    /// </summary>
    public static ProgramRecord? Of(WorldSnapshot snapshot, ContentCatalog catalog, FacilityProgram program)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(program);
        var record = new ProgramRecord(0, 0, null, 0, 0);
        foreach (var trip in snapshot.Missions)
        {
            if (!MissionPhases.IsHome(trip.Phase) || trip.Run is not { Swarm: not null } run || trip.Crew is not { } crew)
            {
                continue;
            }

            // Only a bot that left the craft flew its program: one kept aboard has fought nothing, whatever its crewmate won.
            var flown = crew.Where((p, bot) => p.Id == program.Id && run.Outcomes[bot].Left).FirstOrDefault();
            if (flown is null)
            {
                continue;
            }

            if (!ProgramEditor.SameSteps(flown.Rules, program.Rules))
            {
                record = record with { EarlierRules = record.EarlierRules + 1 };
            }
            else if (catalog.Stratum(trip.Site) is not { } site || MissionReplay.FliesOtherwise(trip, site))
            {
                record = record with { OlderNumbers = record.OlderNumbers + 1 };
            }
            else
            {
                var bill = FightBill.Of(trip, catalog, bot => crew[bot].Id == program.Id)!;
                record = record with
                {
                    Fights = record.Fights + 1,
                    Won = record.Won + (IsWon(run) ? 1 : 0),
                    Bill = record.Bill?.And(bill) ?? bill,
                };
            }
        }

        return record is { Fights: 0, EarlierRules: 0, OlderNumbers: 0 } ? null : record;
    }

    /// <summary>Every drone is down and somebody is left to say so, whatever was gathered after.</summary>
    private static bool IsWon(FieldRun run) => !run.Lost && Enumerable.Range(0, run.Drones.Count).All(drone => run.DroneDownAt(drone) is not null);

    /// <summary>What the Programs screen shows: the fights with their bill, and under it what was left out, when anything was.</summary>
    public IReadOnlyList<string> Lines(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var lines = new List<string>
        {
            Bill is null
                ? "NO FIGHTS YET WITH THESE RULES"
                : string.Join(" · ", Bill.Lines(catalog).Prepend($"{Won} WON").Prepend(Fights == 1 ? "1 FIGHT" : $"{Fights} FIGHTS")),
        };
        var left = new List<string>();
        if (EarlierRules > 0)
        {
            left.Add($"{EarlierRules} WITH EARLIER RULES");
        }

        if (OlderNumbers > 0)
        {
            left.Add($"{OlderNumbers} UNDER OLDER NUMBERS");
        }

        if (left.Count > 0)
        {
            lines.Add($"NOT COUNTED: {string.Join(", ", left)}");
        }

        return lines;
    }
}
