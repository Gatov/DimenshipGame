using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// The two shipped room programs, read and run (room programs spec, Decision 10). The text is the
/// design's own, word for word, because the player is promised that what is shown is what runs;
/// the runner cases are the same programs answering the readings a room would give them.
/// </summary>
public class RoomProgramTests
{
    /// <summary>A room's readings, set by the test: <c>fits</c> is the most kits the room has space for.</summary>
    private sealed record Room(bool RoomIsEmpty, int TotalNeeded, int MostThatFit) : IRoomReadings
    {
        public bool Fits(int kits) => kits <= MostThatFit;

        public IReadOnlyDictionary<ItemId, long> Need { get; init; } = new Dictionary<ItemId, long>();

        public IReadOnlyDictionary<ItemId, long> InStorage { get; init; } = new Dictionary<ItemId, long>();

        public bool StockIsOrdered { get; init; }

        public long Needed(ItemId item) => Need.GetValueOrDefault(item);

        public long Stock(ItemId item) => InStorage.GetValueOrDefault(item);
    }

    /// <summary>
    /// The reactor's starting program as the design writes it (reactor program spec, Decision 3), by hand:
    /// its text and its decisions are the language's to get right before any file or room uses it.
    /// </summary>
    internal static readonly RoomProgram BasicReactor = new(new("basic_reactor"), "Basic Reactor", FacilityType.MatterReactor, new ProgramStep[]
    {
        new WhenStep(new ReadingHolds(ProgramReading.RoomIsEmpty), new ProgramStep[]
        {
            new IfStep(
                new ItemNeeded(DefaultVessel.BasicMetals),
                new ProgramStep[]
                {
                    new IfStep(
                        new StockAtLeast(DefaultVessel.MatterMix, 250_000),
                        new ProgramStep[] { new MakeStep(DefaultVessel.SeparateBasic, null) },
                        new ProgramStep[]
                        {
                            new IfStep(
                                new StockAtLeast(DefaultVessel.Hydrogen, 100_000),
                                new ProgramStep[] { new MakeStep(DefaultVessel.SynthesizeBasic, 10) },
                                Array.Empty<ProgramStep>()),
                        }),
                },
                new ProgramStep[]
                {
                    new IfStep(
                        new ItemNeeded(DefaultVessel.TechnicalMaterials),
                        new ProgramStep[]
                        {
                            new IfStep(
                                new StockAtLeast(DefaultVessel.MatterMix, 250_000),
                                new ProgramStep[] { new MakeStep(DefaultVessel.SeparateTechnical, null) },
                                Array.Empty<ProgramStep>()),
                        },
                        new ProgramStep[]
                        {
                            new IfStep(
                                new ReadingHolds(ProgramReading.StockIsOrdered),
                                new ProgramStep[] { new MakeOrderedStockStep(10) },
                                Array.Empty<ProgramStep>()),
                        }),
                }),
        }),
    });

    [Test]
    public void TheReactorsProgram_ReadsAsTheDesignWritesIt_WhateverTheRoomsBatch([Values(1, 7)] int batch) =>
        Assert.That(ProgramText.Lines(BasicReactor, batch, Shipped.Catalog), Is.EqualTo(new[]
        {
            "when room is empty",
            "  if need Basic Metals",
            "    if Matter Mix >= 250 kg",
            "      make Basic Metals from Matter Mix, fill",
            "    else if Hydrogen >= 100 kg",
            "      make Basic Metals from Hydrogen, batch(10)",
            "  else if need Technical Materials",
            "    if Matter Mix >= 250 kg",
            "      make Technical Materials from Matter Mix, fill",
            "  else if stock is ordered",
            "    make ordered stock, batch(10)",
        }));

    // metal and technical needed, Matter Mix and hydrogen free (milli-units), stock ordered; the recipe, its
    // runs (0 for fill), and the readings of stock that failed on the way.
    [TestCase(1_000, 35_000, 250_000, 100_000, true, "separate_basic", 0, "")]
    [TestCase(1_000, 35_000, 249_999, 100_000, true, "synthesize_basic", 10, "matter_mix")]
    [TestCase(1_000, 35_000, 0, 0, true, null, 0, "matter_mix,hydrogen")]
    [TestCase(0, 35_000, 250_000, 0, true, "separate_technical", 0, "")]
    [TestCase(0, 35_000, 0, 100_000, true, null, 0, "matter_mix")]
    [TestCase(0, 0, 0, 0, true, "ordered stock", 10, "")]
    [TestCase(0, 0, 0, 0, false, null, 0, "")]
    public void TheReactorsProgram_MakesWhatItsTextSays(
        long metal, long technical, long mix, long hydrogen, bool ordered, string? make, int runs, string unmet)
    {
        var outcome = ProgramRunner.Run(BasicReactor, new Room(true, 0, 0)
        {
            Need = new Dictionary<ItemId, long>
            {
                [DefaultVessel.BasicMetals] = metal, [DefaultVessel.TechnicalMaterials] = technical,
            },
            InStorage = new Dictionary<ItemId, long> { [DefaultVessel.MatterMix] = mix, [DefaultVessel.Hydrogen] = hydrogen },
            StockIsOrdered = ordered,
        });

        ProgramStep? expected = make switch
        {
            null => null,
            "ordered stock" => new MakeOrderedStockStep(runs),
            _ => new MakeStep(new SchematicId(make), runs == 0 ? null : runs),
        };
        Assert.That(outcome.Step, Is.EqualTo(expected));
        Assert.That(string.Join(",", outcome.Unmet.Select(u => u.Item.Value)), Is.EqualTo(unmet));
    }

    [Test]
    public void AReactorWithABatch_DecidesNothing() =>
        Assert.That(
            ProgramRunner.Run(BasicReactor, new Room(false, 0, 0) { StockIsOrdered = true }).Step, Is.Null);

    [Test]
    public void TheNotes_ExplainOnlyTheWordsAProgramUses()
    {
        Assert.That(ProgramText.Notes(BasicReactor), Is.EqualTo(new[]
        {
            "fill: as many runs as fit the room, never more than needed or than storage can pay for.",
            "batch(n): the same, and at most n runs.",
        }));
        Assert.That(ProgramText.Notes(Shipped.Catalog.Program(new("basic"))!), Is.Empty);
    }

    [Test]
    public void OnlyAGetBatch_UsesTheRoomsOwnBatch()
    {
        Assert.That(ProgramText.UsesRoomBatch(BasicReactor), Is.False);
        Assert.That(ProgramText.UsesRoomBatch(Shipped.Catalog.Program(new("basic"))!), Is.True);
        Assert.That(ProgramText.UsesRoomBatch(Shipped.Catalog.Program(new("full_load"))!), Is.True);
    }

    [Test]
    public void Basic_ReadsAsTheDesignWritesIt() =>
        Assert.That(ProgramText.Lines(Shipped.Catalog.Program(new("basic"))!, 1, Shipped.Catalog),
            Is.EqualTo(new[] { "when room is empty", "  get batch(1)" }));

    [Test]
    public void FullLoad_ReadsAsTheDesignWritesIt_WithTheRoomsOwnBatch() =>
        Assert.That(ProgramText.Lines(Shipped.Catalog.Program(new("full_load"))!, 5, Shipped.Catalog), Is.EqualTo(new[]
        {
            "when room is empty", "  if total_needed fits room", "    get total_needed", "  else", "    get batch(5)",
        }));

    [TestCase("basic", true, 20, 39, 5, 5)]       // program, empty, needed, most that fit, batch, called
    [TestCase("basic", false, 20, 39, 5, 0)]
    [TestCase("full_load", true, 20, 39, 1, 20)]
    [TestCase("full_load", true, 120, 39, 1, 1)]
    public void AProgram_CallsWhatItsTextSays(string id, bool empty, int needed, int fit, int batch, int called) =>
        Assert.That(
            ProgramRunner.KitsToCall(Shipped.Catalog.Program(new(id))!, batch, new Room(empty, needed, fit)),
            Is.EqualTo(called));

    [TestCase(FacilityType.Factory, "basic")]
    [TestCase(FacilityType.MatterReactor, "basic_reactor")]
    [TestCase(FacilityType.MissionDock, "empty")]
    [TestCase(FacilityType.Extractor, null)]
    public void TheFirstProgramOfAKind_IsWhatThatKindStartsOn(FacilityType kind, string? program) =>
        Assert.That(Shipped.Catalog.FirstProgramFor(kind)?.Id.Value, Is.EqualTo(program));

    [Test]
    public void AProgramWithNoInstructions_SaysSo() =>
        Assert.That(
            ProgramText.Lines(Shipped.Catalog.Program(new("empty"))!, 1, Shipped.Catalog),
            Is.EqualTo(new[] { "(no instructions)" }));

    [Test]
    public void AnUnknownProgram_IsNotFound() =>
        Assert.That(Shipped.Catalog.Program(new("hoard_everything")), Is.Null);

    [Test]
    public void TheShippedReactorProgram_IsTheDesigns_StepForStep() =>
        Assert.That(
            ProgramText.Lines(Shipped.Catalog.Program(BasicReactor.Id)!, 1, Shipped.Catalog),
            Is.EqualTo(ProgramText.Lines(BasicReactor, 1, Shipped.Catalog)));

    /// <summary>All but the reactor's, whose steps name the shipped items and a built world has its own.</summary>
    [Test]
    public void TheTestBuilder_CarriesTheShippedPrograms_StepForStep()
    {
        var built = new WorldBuilder().Catalog().Programs;
        var shipped = Shipped.Catalog.Programs;

        Assert.That(built.Select(p => (p.Id, p.For)), Is.EqualTo(shipped.Select(p => (p.Id, p.For))));
        for (var i = 0; i < shipped.Count; i++)
        {
            if (shipped[i].For == FacilityType.MatterReactor)
            {
                continue;
            }

            Assert.That(ProgramText.Lines(built[i], 3, Shipped.Catalog), Is.EqualTo(ProgramText.Lines(shipped[i], 3, Shipped.Catalog)), shipped[i].Id.Value);
        }
    }
}
