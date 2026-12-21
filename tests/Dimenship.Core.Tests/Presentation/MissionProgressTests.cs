using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// How far a field trip has got, read off the run and the moment (mining bot programs spec, Decision 9): the rocks cut
/// and what has landed. A rock counts once its cut has ended and a load once its unload has, so the header and the
/// animation, which read the same permille, change on the same frame.
/// </summary>
public class MissionProgressTests
{
    private static readonly ContentCatalog Catalog = FieldVessel.Builder().Catalog();

    private static readonly SiteRun OneBot = SiteRun.Of(
        Catalog.Stratum(FieldVessel.Rift)!, Catalog.Facility(new FacilityArchetypeId("pad_kind")),
        new[] { new CrewMember(FieldVessel.Miner, Catalog.Program(new ProgramId("nearest_rock"))!) }, Catalog);

    private static MissionState Mission(MissionPhase phase) => new(
        new MissionId(1), FieldVessel.Rift, FieldVessel.Pad, MissionKind.Mining, phase, 0, null,
        new[] { new ItemAmount(FieldVessel.Miner, 1_000) }, FieldVessel.PadHold,
        new SiteWork(OneBot.WorkTicks, OneBot.Item, OneBot.Landed), OneBot);

    /// <summary>The least permille of the work at which tick <paramref name="tick"/> of it has been reached.</summary>
    private static int Permille(long tick) => (int)((tick * 1000 + OneBot.WorkTicks - 1) / OneBot.WorkTicks);

    [TestCase(MissionPhase.Preparing)]
    [TestCase(MissionPhase.Outbound)]
    public void BeforeTheWork_NothingIsCut(MissionPhase phase)
    {
        Assert.That(MissionProgress.Of(Mission(phase), 0), Is.EqualTo(new RunProgress(0, 4, 0, 8_000_000)));
    }

    [Test]
    public void AtTheStartOfTheWork_NothingIsCut()
    {
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working), 0), Is.EqualTo(new RunProgress(0, 4, 0, 8_000_000)));
    }

    [Test]
    public void ARock_CountsOnceItsCutEnds_AndItsLoadOnceItsUnloadEnds()
    {
        Assert.That(OneBot.WorkTicks, Is.EqualTo(160));
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working), Permille(22) - 1)!.RocksCut, Is.EqualTo(0));
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working), Permille(22)), Is.EqualTo(new RunProgress(1, 4, 0, 8_000_000)));
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working), Permille(30) - 1)!.Landed, Is.EqualTo(0));
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working), Permille(30))!.Landed, Is.EqualTo(2_000_000));
    }

    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Delivered)]
    public void AfterTheWork_EverythingIsCutAndLanded(MissionPhase phase)
    {
        Assert.That(MissionProgress.Of(Mission(phase), 0), Is.EqualTo(new RunProgress(4, 4, 8_000_000, 8_000_000)));
    }

    /// <summary>
    /// A trip measures what has landed against the hold, not against what this crew lands: a short trip ends short of
    /// it, and its cargo bar does not read full.
    /// </summary>
    [Test]
    public void AShortTrip_IsMeasuredAgainstTheHold_NotAgainstWhatItLanded()
    {
        var returnOnly = Catalog.Program(new ProgramId("nearest_rock"))! with
        {
            Rules = new[] { Catalog.Program(new ProgramId("nearest_rock"))!.Rules[0] },
        };
        var idle = SiteRun.Of(Catalog.Stratum(FieldVessel.Rift)!, Catalog.Facility(new FacilityArchetypeId("pad_kind")),
            new[] { new CrewMember(FieldVessel.Miner, returnOnly) }, Catalog);

        Assert.That(MissionProgress.Of(Mission(MissionPhase.Delivered) with { Run = idle }, 0), Is.EqualTo(new RunProgress(0, 0, 0, 8_000_000)));
    }

    [Test]
    public void ATimedTrip_HasNoProgressToRead()
    {
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working) with { Run = null }, 500), Is.Null);
    }
}
