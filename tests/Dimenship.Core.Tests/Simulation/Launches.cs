using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Test support for a launch whose test does not care which bots fly: so many of the free ones, first in roster order. A
/// test about who flies names the bots itself. It reads the state and not the snapshot, because a test puts bots in a
/// hangar by hand and launches before a tick has drawn them.
/// </summary>
internal static class Launches
{
    /// <summary>
    /// The launch of <paramref name="count"/> bots whose tool does the site's work. Where fewer are free it names bots the vessel does not
    /// have, so a test of a launch refused before its bots are looked at needs none aboard. A site that takes no bot is sent none.
    /// </summary>
    public static LaunchExpedition Of(
        SimulationEngine engine, ExecutorId dock, StratumId site, int count = 1, IReadOnlyList<int>? bays = null)
    {
        var stratum = engine.Catalog.Stratum(site);
        if (stratum is { Purpose: null })
        {
            return new LaunchExpedition(dock, site, Array.Empty<BotId>(), bays);
        }

        var hangar = engine.State.Vessel.Facilities.FirstOrDefault(f => f.Id == dock)?.Hangar;
        var free = engine.State.Bots.Bots
            .Where(b => b.Hangar is not null && b.Hangar == hangar && BotReading.Of(engine.Catalog, b.Build).Purpose == stratum?.Purpose)
            .Select(b => b.Id)
            .Take(count)
            .ToList();
        var nobody = Enumerable.Range(0, count - free.Count).Select(i => new BotId(1_000_000 + i));
        return new LaunchExpedition(dock, site, free.Concat(nobody).ToList(), bays);
    }

    /// <summary>Sends that launch, which must be accepted, and answers its mission.</summary>
    public static MissionId Send(
        SimulationEngine engine, ExecutorId dock, StratumId site, int count = 1, IReadOnlyList<int>? bays = null)
    {
        var result = engine.Execute(Of(engine, dock, site, count, bays));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Missions.Missions[^1].Id;
    }
}
