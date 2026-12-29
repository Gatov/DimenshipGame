using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>A trip's crew by name, which its report, its log and the Programs screen all speak by.</summary>
public class CrewNamesTests
{
    [Test]
    public void ACrew_IsNamedByTheBayEachFlewFrom()
    {
        var engine = FieldVessel.Builder().Engine();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 1, new[] { 2 });

        Assert.That(CrewNames.Of(engine.Snapshot.Missions.Single(), engine.Snapshot),
            Is.EqualTo(new Dictionary<int, string> { [2] = engine.Snapshot.Bots[0].Name }));
    }

    [Test]
    public void ATripThatNamesNoBots_StillReads()
    {
        var engine = FieldVessel.Builder().Engine();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift);
        var crewless = engine.Snapshot.Missions.Single() with { Bots = Array.Empty<BotId>() };

        Assert.That(CrewNames.Of(crewless, engine.Snapshot), Is.Empty);
        Assert.That(RunNote.Text(new RunNote(RunNoteKind.HoldFull), CrewNames.Of(crewless, engine.Snapshot)), Is.EqualTo("THE HOLD IS FULL"));
    }
}
