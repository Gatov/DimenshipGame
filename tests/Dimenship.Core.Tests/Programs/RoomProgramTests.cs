using Dimenship.Core.Programs;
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
    }

    [Test]
    public void Basic_ReadsAsTheDesignWritesIt() =>
        Assert.That(ProgramText.Lines(Shipped.Catalog.Program(new("basic"))!, 1),
            Is.EqualTo(new[] { "when room is empty", "  get batch(1)" }));

    [Test]
    public void FullLoad_ReadsAsTheDesignWritesIt_WithTheRoomsOwnBatch() =>
        Assert.That(ProgramText.Lines(Shipped.Catalog.Program(new("full_load"))!, 5), Is.EqualTo(new[]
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

    [Test]
    public void TheFirstProgram_IsBasic_BecauseEveryRoomStartsOnIt() =>
        Assert.That(Shipped.Catalog.Programs[0].Id, Is.EqualTo(new ProgramId("basic")));

    [Test]
    public void AnUnknownProgram_IsNotFound() =>
        Assert.That(Shipped.Catalog.Program(new("hoard_everything")), Is.Null);

    [Test]
    public void TheTestBuilder_CarriesTheShippedPrograms_StepForStep()
    {
        var built = new WorldBuilder().Catalog().Programs;
        var shipped = Shipped.Catalog.Programs;

        Assert.That(built.Select(p => p.Id), Is.EqualTo(shipped.Select(p => p.Id)));
        for (var i = 0; i < shipped.Count; i++)
        {
            Assert.That(ProgramText.Lines(built[i], 3), Is.EqualTo(ProgramText.Lines(shipped[i], 3)), shipped[i].Id.Value);
        }
    }
}
