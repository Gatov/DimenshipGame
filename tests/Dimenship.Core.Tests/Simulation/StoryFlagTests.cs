using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The story lock in the kernel (launch holoscreen spec, step C): the world remembers the story's
/// flags, a launch to a site still waiting for its flag is refused, and <see cref="RecordStoryFlag"/>
/// is the one way a flag is recorded. The kernel never decides when a story beat happens; it only
/// remembers that one did. A refusal changes nothing, down to the snapshot's reference.
/// </summary>
public class StoryFlagTests
{
    private const string LawyerRequest = "lawyer_request";
    private const string ArchiveKey = "archive_key";

    private static readonly ItemId Bot = new("bot");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly StratumId Archive = new("archive");
    private static readonly StratumId Vault = new("vault");

    /// <summary>
    /// A pad crewed from a hangar of two bots, an archive that waits for <see cref="LawyerRequest"/>
    /// and a vault that waits for <see cref="ArchiveKey"/>, with the story's locks on or off.
    /// </summary>
    private static SimulationEngine Vessel(bool storyLocks = true)
    {
        var builder = new WorldBuilder()
            .Item(Bot, holdCapacity: 1_000_000, bot: true)
            .Storage(WorldBuilder.Hold)
            .Storage(PadHold)
            .Storage(Hangar, StorageArchetype.FullHold, new[] { new ItemAmount(Bot, 2_000) })
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, hangar: Hangar)
            .Stratum(Archive, MissionKind.Investigation, new[] { new ItemAmount(Bot, 1_000) },
                Array.Empty<ItemAmount>(), transitTicks: 10, workTicks: 30, unlock: LawyerRequest)
            .Stratum(Vault, MissionKind.Investigation, new[] { new ItemAmount(Bot, 1_000) },
                Array.Empty<ItemAmount>(), transitTicks: 10, workTicks: 30, unlock: ArchiveKey);

        return (storyLocks ? builder.StoryLocks() : builder).Engine();
    }

    [Test]
    public void ALaunchToAClosedSite_IsRefused_AndChangesNothing()
    {
        var engine = Vessel();
        var before = engine.Snapshot;

        var result = engine.Execute(new LaunchExpedition(Pad, Archive));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("archive is closed until the story reaches it."));
        Assert.That(engine.Available(Hangar, Bot), Is.EqualTo(2_000), "no bot left the hangar");
        Assert.That(engine.State.Missions.Missions, Is.Empty);
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }

    [Test]
    public void RecordingTheFlag_OpensTheSite()
    {
        var engine = Vessel();

        Assert.That(engine.Execute(new RecordStoryFlag(LawyerRequest)).Accepted, Is.True);

        var vault = engine.Execute(new LaunchExpedition(Pad, Vault));
        Assert.That((vault as CommandRefused)?.Reason, Is.EqualTo("vault is closed until the story reaches it."),
            "one flag opens the site that waits for it and no other");

        var launch = engine.Execute(new LaunchExpedition(Pad, Archive));
        Assert.That(launch.Accepted, Is.True, (launch as CommandRefused)?.Reason);
        Assert.That(engine.State.Missions.Missions.Single().Target, Is.EqualTo(Archive));
    }

    [TestCase("x")]
    [TestCase("Lawyer_Request")]
    [TestCase("")]
    public void AFlagNoSiteWaitsFor_IsRefused(string flag)
    {
        var engine = Vessel();
        var before = engine.Snapshot;

        var result = engine.Execute(new RecordStoryFlag(flag));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo($"No site waits for '{flag}'."));
        Assert.That(engine.State.StoryFlags, Is.Empty);
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }

    [Test]
    public void AFlagAlreadyRecorded_IsRefused()
    {
        var engine = Vessel();
        engine.Execute(new RecordStoryFlag(LawyerRequest));
        var before = engine.Snapshot;
        var emitted = engine.State.Journal.TotalEmitted;

        var result = engine.Execute(new RecordStoryFlag(LawyerRequest));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("'lawyer_request' is already recorded."));
        Assert.That(engine.State.StoryFlags, Is.EqualTo(new[] { LawyerRequest }));
        Assert.That(engine.State.Journal.TotalEmitted, Is.EqualTo(emitted), "no second event");
        Assert.That(engine.Snapshot, Is.SameAs(before));
    }

    [Test]
    public void RecordingAFlag_EmitsStoryFlagRecorded_AndShowsOnTheSnapshot()
    {
        var engine = Vessel();
        var before = engine.Snapshot;
        Assert.That(before.StoryLocks, Is.True);
        Assert.That(before.StoryFlags, Is.Empty);

        engine.Execute(new RecordStoryFlag(LawyerRequest));
        engine.Execute(new RecordStoryFlag(ArchiveKey));

        var recorded = engine.Snapshot.RecentEvents.Where(e => e.Code == EventCode.StoryFlagRecorded).ToList();
        Assert.That(recorded.Select(e => e.Subject), Is.EqualTo(new[] { LawyerRequest, ArchiveKey }),
            "the flag is the event's subject, in the order recorded");
        Assert.That(recorded.Select(e => e.Tick), Is.All.EqualTo(0L));
        Assert.That(engine.Snapshot, Is.Not.SameAs(before));
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { ArchiveKey, LawyerRequest }), "sorted");
    }

    [Test]
    public void WithoutStoryLocks_EverySiteIsOpen_AndTheFlagIsStillRecorded()
    {
        // The command validates against the catalog and not the locks, so a scenario without locks
        // may still record a flag. Nothing in the shell sends one there.
        var engine = Vessel(storyLocks: false);
        Assert.That(engine.Snapshot.StoryLocks, Is.False);

        var launch = engine.Execute(new LaunchExpedition(Pad, Archive));
        Assert.That(launch.Accepted, Is.True, (launch as CommandRefused)?.Reason);

        Assert.That(engine.Execute(new RecordStoryFlag(LawyerRequest)).Accepted, Is.True);
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest }));
    }

    [Test]
    public void ANewWorld_TakesItsStoryLocksFromTheScenario_WithNoFlags()
    {
        Assert.That(Vessel(storyLocks: true).State.StoryLocks, Is.True);
        Assert.That(Vessel(storyLocks: false).State.StoryLocks, Is.False);
        Assert.That(Vessel().State.StoryFlags, Is.Empty);
    }
}
