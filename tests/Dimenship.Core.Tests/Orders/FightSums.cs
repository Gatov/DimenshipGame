using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What a fight did to its crew, added up from its shots and the content's strengths (drone swarm spec, Decisions 4 to 6). Test support for
/// the witnesses of random play: it reads which shots hit whom and who left the craft, and never what the run says broke, who it
/// says is down or whether it says the trip was lost, nor the roster, so that a break the kernel forgot is found and not agreed with.
/// </summary>
internal static class FightSums
{
    /// <summary>The order the kinds of fitting break in.</summary>
    private static readonly SocketKind[] Order = { SocketKind.Defense, SocketKind.Tool, SocketKind.Sensor, SocketKind.Power, SocketKind.Thruster };

    /// <summary>What each bot of a finished trip comes home as, in the trip's order: the build it left with and what broke, or null for one that is lost.</summary>
    public static IReadOnlyList<BotBuild?> Homecoming(ContentCatalog catalog, MissionState trip)
    {
        if (trip.Run is not { } run || run.Shots.Count == 0)
        {
            return trip.Builds;
        }

        var after = trip.Builds.Select((build, i) => Hit(catalog, build, run.Shots.Where(s => s.ByDrone && s.Target == i + 1).Sum(s => s.Damage))).ToList();
        var left = run.Bots.Select(legs => legs.Any(leg => leg.Kind != LegKind.Docked)).ToList();
        var allFell = left.Contains(true) && after.Where((_, i) => left[i]).All(a => a.Down);
        return after.Select((a, i) => allFell && left[i] ? null : a.Build).ToList();
    }

    private static (BotBuild Build, bool Down) Hit(ContentCatalog catalog, BotBuild build, long damage)
    {
        FittingDefinition Part(FittingId id) => catalog.Fittings.Single(f => f.Id == id);

        var sockets = build.Sockets.ToList();
        var down = false;
        foreach (var kind in Order)
        {
            for (var i = 0; i < sockets.Count && !down; i++)
            {
                if (sockets[i] is not { Fitting: { } id, Broken: false } || Part(id) is not { } part || part.Kind != kind)
                {
                    continue;
                }

                damage -= part.Strength!.Value;
                if (damage < 0)
                {
                    return (build with { Sockets = sockets }, false);
                }

                sockets[i] = sockets[i] with { Broken = true };
                var whole = sockets.Where(s => s is { Fitting: not null, Broken: false }).Select(s => Part(s.Fitting!.Value)).ToList();
                var supplied = catalog.Items.Single(item => item.Id == build.Frame).Frame!.Power + whole.Where(f => f.Power > 0).Sum(f => f.Power);
                down = whole.SingleOrDefault(f => f.Kind == SocketKind.Thruster) is not { } thruster || supplied < -thruster.Power;
            }
        }

        return (build with { Sockets = sockets }, down);
    }
}
