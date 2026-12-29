using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// How far a field trip has got, read off the run and the moment (seeded rock field spec, Decision 10): what is landed and
/// what is aboard the bots, measured against the most the trip could land. The header and the animation read the same
/// permille, so they agree on the tick.
/// </summary>
public class MissionProgressTests
{
    private static readonly ContentCatalog Catalog = FieldVessel.Builder().Catalog();

    private static readonly FieldRun OneBot = Run(Catalog.Program(new ProgramId("nearest_rock"))!);

    private static FieldRun Run(FacilityProgram program) => FieldRun.Of(
        Catalog.Stratum(FieldVessel.Rift)!, Catalog.Facility(new FacilityArchetypeId("pad_kind")),
        new[] { new CrewMember(FieldVessel.MinerBuild, program) }, Catalog, seed: 7);

    private static MissionState Mission(MissionPhase phase) => new(
        new MissionId(1), FieldVessel.Rift, FieldVessel.Pad, MissionKind.Mining, phase, 0, null,
        new[] { new ItemAmount(FieldVessel.Miner, 1_000) }, new[] { 1 }, FieldVessel.PadHold,
        new SiteWork(OneBot.WorkTicks, OneBot.Item, OneBot.Landed), OneBot);

    /// <summary>The least permille of the work at which tick <paramref name="tick"/> of it has been reached.</summary>
    private static int Permille(long tick) => (int)((tick * 1000 + OneBot.WorkTicks - 1) / OneBot.WorkTicks);

    [TestCase(MissionPhase.Preparing)]
    [TestCase(MissionPhase.Outbound)]
    [TestCase(MissionPhase.Cancelled)]
    public void BeforeTheWork_NothingIsAboard(MissionPhase phase)
    {
        Assert.That(MissionProgress.Of(Mission(phase), 0), Is.EqualTo(new RunProgress(0, 0, 8_000_000)));
    }

    /// <summary>The first load of the trip: aboard as it is cut, a tick at a time, and landed the tick its unload ends.</summary>
    [Test]
    public void ALoad_IsAboardAsItIsCut_AndLandsAsItsUnloadEnds()
    {
        var cut = OneBot.Bots[0].First(l => l.Kind == LegKind.Cut);
        var unload = OneBot.Bots[0].First(l => l.Kind == LegKind.Unload);
        RunProgress At(int permille) => MissionProgress.Of(Mission(MissionPhase.Working), permille)!;

        Assert.Multiple(() =>
        {
            Assert.That(At(0), Is.EqualTo(new RunProgress(0, 0, 8_000_000)));
            Assert.That(At(Permille(cut.Start)), Is.EqualTo(new RunProgress(0, 0, 8_000_000)));
            Assert.That(At(Permille(cut.Start + 2)), Is.EqualTo(new RunProgress(0, 400_000, 8_000_000)));
            Assert.That(At(Permille(cut.End)), Is.EqualTo(new RunProgress(0, 1_600_000, 8_000_000)));
            Assert.That(At(Permille(unload.End) - 1), Is.EqualTo(new RunProgress(0, 1_600_000, 8_000_000)));
            Assert.That(At(Permille(unload.End)), Is.EqualTo(new RunProgress(1_600_000, 0, 8_000_000)));
        });
    }

    /// <summary>
    /// The work is 211 ticks, so a thousand permille fall inside ticks: a cut is drawn growing through one, and the header
    /// must not count grams no bot holds.
    /// </summary>
    [Test]
    public void EveryReading_IsInWholeKilograms()
    {
        for (var permille = 0; permille <= 1000; permille++)
        {
            var progress = MissionProgress.Of(Mission(MissionPhase.Working), permille)!;
            Assert.That((progress.Landed % 1000, progress.Carried % 1000), Is.EqualTo((0L, 0L)), $"at {permille}");
        }
    }

    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Unloading)]
    [TestCase(MissionPhase.Delivered)]
    public void AfterTheWork_EverythingIsLanded(MissionPhase phase)
    {
        Assert.That(MissionProgress.Of(Mission(phase), 0), Is.EqualTo(new RunProgress(8_000_000, 0, 8_000_000)));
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

        Assert.That(MissionProgress.Of(Mission(MissionPhase.Delivered) with { Run = Run(returnOnly) }, 0), Is.EqualTo(new RunProgress(0, 0, 8_000_000)));
    }

    [Test]
    public void ATimedTrip_HasNoProgressToRead()
    {
        Assert.That(MissionProgress.Of(Mission(MissionPhase.Working) with { Run = null }, 500), Is.Null);
    }
}
