using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The routes a test takes to a craft that is away, shared by the files that watch one, so a launch
/// is one call and every file reads one craft the same way.
/// </summary>
internal static class Missions
{
    public static readonly StratumId Rift = new("shallow_rift");

    private sealed class Reached : Exception;

    /// <summary>
    /// The vessel's engine with the director tracking the rift beat, as a presenter finds it after
    /// acknowledging the briefing: Launch Pad 1 built and the extraction bot made, nothing yet
    /// loaded. It is reached by playing the demo and stopping the play-through there.
    /// </summary>
    public static DemoDirector OnTheRiftBeat(Vessel vessel)
    {
        var director = PublisherDemo.CreateDirector();
        try
        {
            DemoPlaythrough.Run(vessel.Engine, Vessel.Catalog, Vessel.Scenario, director,
                ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix,
                beforeObserve: (d, _) =>
                {
                    if (d.Current.Id == "rift" && d.Stage == DirectorStage.Tracking)
                        throw new Reached();
                });
        }
        catch (Reached)
        {
            return director;
        }

        throw new InvalidOperationException("The play-through never reached the rift beat.");
    }

    /// <summary>
    /// LOAD, F8, LAUNCH on the rift beat, as the presenter does it: the craft is away from Launch Pad 1
    /// at its first tick, Preparing. The director is returned for the caller that goes on to press F8.
    /// </summary>
    public static DemoDirector LaunchFromDockA(Vessel vessel)
    {
        var director = OnTheRiftBeat(vessel);
        var engine = vessel.Engine;
        var rift = Vessel.Catalog.Stratum(Rift)!;

        foreach (var load in PadCargo.Load(engine.Snapshot, rift, new StorageId("dock_a_hold")))
            Assert.That(engine.Execute(load), Is.Not.InstanceOf<CommandRefused>());
        director.Observe(engine.Snapshot, ArchiveRetrieval.Preset, false);
        FastForward.Run(() => engine.Snapshot, () => engine.Advance(1),
            snapshot => director.WouldTick(snapshot, ArchiveRetrieval.Preset, programOpen: false));
        director.Observe(engine.Snapshot, ArchiveRetrieval.Preset, false);

        var launch = engine.Execute(new LaunchExpedition(new ExecutorId("dock_a"), Rift));
        Assert.That(launch, Is.Not.InstanceOf<CommandRefused>(), (launch as CommandRefused)?.Reason);
        return director;
    }

    /// <summary>
    /// A second craft from Launch Pad 2, which is built and stocked with a bot directly as
    /// <see cref="Vessel.LaunchToTheArchive"/> does for Launch Pad 1: the demo's own path builds one
    /// pad, and playing it through again for a second would test the demo and not the monitor.
    /// </summary>
    public static void LaunchFromDockB(Vessel vessel)
    {
        var pad = new ExecutorId("dock_b");
        var bot = new ItemId("extraction_bot");

        vessel.Commission(pad);
        vessel.Engine.State.Vessel.Storages.Single(s => s.Id == new StorageId("dock_b_hold"))
            .Stock.Add(new StoredItem(bot, 1_000));

        var launch = vessel.Engine.Execute(new LaunchExpedition(pad, Rift));
        Assert.That(launch, Is.Not.InstanceOf<CommandRefused>(), (launch as CommandRefused)?.Reason);
    }

    /// <summary>Ticks until no mission is under way: every craft home and unloaded.</summary>
    public static void AdvanceUntilAllHome(SimulationEngine engine)
    {
        while (engine.Snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
            engine.Advance(1);
    }
}
