using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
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
    /// acknowledging the briefing: Launch Pad 1 built and the extraction bot made and in the
    /// hangar, nothing yet launched. It is reached by playing the demo and stopping the
    /// play-through there.
    /// </summary>
    public static DemoDirector OnTheRiftBeat(Vessel vessel)
    {
        var director = PublisherDemo.CreateDirector();
        try
        {
            DemoPlaythrough.Run(vessel.Engine, Vessel.Catalog, director,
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
    /// LAUNCH on the rift beat, as the presenter does it: the extraction bot the demo assembled is
    /// in the hangar, so there is nothing to load or wait for, and the craft is away from Launch
    /// Pad 1 at its first tick, Preparing. The director is returned for the caller that goes on to
    /// press F8.
    /// </summary>
    public static DemoDirector LaunchFromDockA(Vessel vessel)
    {
        var director = OnTheRiftBeat(vessel);
        var engine = vessel.Engine;
        Assert.That(engine.Free(Vessel.Hangar, new ItemId("extraction_bot")), Is.EqualTo(1_000),
            "the demo's ASSEMBLE put the bot in the hangar");

        var launch = engine.Execute(Launches.Of(engine, new ExecutorId("dock_a"), Rift));
        Assert.That(launch, Is.Not.InstanceOf<CommandRefused>(), (launch as CommandRefused)?.Reason);
        return director;
    }

    /// <summary>
    /// A second craft from Launch Pad 2, which is built directly and crewed with a bot put in the
    /// hangar (<see cref="Vessel.PutInHangar"/>) as <see cref="Vessel.LaunchToTheDayBehind"/> does for
    /// Launch Pad 1: the demo's own path builds one pad, and playing it through again for a second
    /// would test the demo and not the monitor.
    /// </summary>
    public static void LaunchFromDockB(Vessel vessel)
    {
        var pad = new ExecutorId("dock_b");

        vessel.Commission(pad);
        vessel.PutInHangar(new ItemId("extraction_bot"));

        var launch = vessel.Engine.Execute(Launches.Of(vessel.Engine, pad, Rift));
        Assert.That(launch, Is.Not.InstanceOf<CommandRefused>(), (launch as CommandRefused)?.Reason);
    }

    /// <summary>A trip to the Rift flown and home, as the snapshot then carries it.</summary>
    public static MissionState HomeFromTheRift(Vessel vessel)
    {
        LaunchFromDockA(vessel);
        AdvanceUntilAllHome(vessel.Engine);
        return vessel.Engine.Snapshot.Missions.Single();
    }

    /// <summary>Ticks until no mission is under way: every craft home and unloaded.</summary>
    public static void AdvanceUntilAllHome(SimulationEngine engine)
    {
        while (engine.Snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
            engine.Advance(1);
    }
}
