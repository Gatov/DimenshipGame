using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Programs;

/// <summary>
/// What a room can read about itself with no operand: a word that is true or false as it stands
/// (<c>docs/superpowers/specs/2026-12-16-room-programs-design.md</c>, Decisions 4 and 10). A reading that
/// names an item is a <see cref="ProgramCondition"/> of its own.
/// <para>
/// An enum and not a string because the loader refuses a word the kernel does not know: a reading
/// spelled wrong in <c>programs.json</c> is a load error naming its path, never a condition that is
/// quietly always false and a room that never calls anything. Appended to, never inserted into, as
/// every ranked or saved enum is.
/// </para>
/// </summary>
public enum ProgramReading
{
    /// <summary>No batch is on its way, waiting or being made. Finished goods still leaving do not count.</summary>
    RoomIsEmpty,

    /// <summary>The kits for everything left in the job fit beside what is in the room, with space for one run's output.</summary>
    TotalNeededFitsRoom,

    /// <summary>This reactor has an unfinished stock order that is not held (reactor program spec, Decision 4).</summary>
    StockIsOrdered,
}

/// <summary>
/// What a <c>when</c> or an <c>if</c> tests. A closed set of records, as the steps are, so that the
/// operand a word takes is part of the word: one condition record with an optional item and an optional
/// number would let a tree hold <c>need</c> with no item, which has no text and no answer.
/// <para>
/// The words are general on purpose (<c>docs/superpowers/specs/2026-12-18-reactor-program-design.md</c>,
/// Decision 4): a later program must be sayable by adding records here, and not by replacing one that
/// only the first reactor program could use.
/// </para>
/// </summary>
public abstract record ProgramCondition;

/// <summary>A reading holds, with nothing to name: <c>room is empty</c>.</summary>
public sealed record ReadingHolds(ProgramReading Reading) : ProgramCondition;

/// <summary><c>need item</c>: every order together still needs some of the item made (reactor program spec, Decision 2).</summary>
public sealed record ItemNeeded(ItemId Item) : ProgramCondition;

/// <summary><c>item &gt;= n</c>: at least this much of the item, in milli-units, is free in storage.</summary>
public sealed record StockAtLeast(ItemId Item, long Quantity) : ProgramCondition;

/// <summary>
/// One step of a room program: a node of the small tree <c>programs.json</c> authors. A closed set
/// of records rather than a general statement type, because the player reads the program as text
/// (<see cref="ProgramText"/>) and the kernel runs it (<see cref="ProgramRunner"/>), and both walk
/// this one tree: a word the tree could hold that only one of them understood would be a program
/// that shows one thing and does another.
/// </summary>
public abstract record ProgramStep;

/// <summary><c>when condition</c>: the steps under it run only while the condition holds; otherwise the program moves on.</summary>
public sealed record WhenStep(ProgramCondition Condition, IReadOnlyList<ProgramStep> Do) : ProgramStep;

/// <summary>
/// <c>if condition</c> / <c>else</c>: at most one of the two branches runs. An empty <paramref name="Else"/> is
/// an <c>if</c> with no <c>else</c>, and an <c>else</c> holding one <c>if</c> and nothing more is the text's
/// <c>else if</c>.
/// </summary>
public sealed record IfStep(
    ProgramCondition Condition, IReadOnlyList<ProgramStep> Then, IReadOnlyList<ProgramStep> Else)
    : ProgramStep;

/// <summary>
/// <c>get batch(n)</c>: call the room's batch of kits. The number is the room's own batch size, not
/// part of the program, which is why the record carries none and the text is given it.
/// </summary>
public sealed record GetBatchStep : ProgramStep;

/// <summary><c>get total_needed</c>: call the kits for everything left in the job.</summary>
public sealed record GetTotalNeededStep : ProgramStep;

/// <summary>
/// <c>make recipe, fill</c> or <c>batch(n)</c>: run the recipe for what is needed of its output.
/// <paramref name="Runs"/> is the program's own number, and null is <c>fill</c>: as many runs as fit. Either
/// way never more than needed or than storage can pay for, which the kernel sees to and
/// <see cref="ProgramText.Notes"/> tells the player.
/// </summary>
public sealed record MakeStep(SchematicId Recipe, int? Runs) : ProgramStep;

/// <summary>
/// <c>make ordered stock</c>: run the recipe of this reactor's first stock order by rank, at most
/// <paramref name="Runs"/> runs, null being <c>fill</c>, and never more than the order has left.
/// </summary>
public sealed record MakeOrderedStockStep(int? Runs) : ProgramStep;

/// <summary>
/// A program a room runs to decide what material to call (room programs spec, Decision 10). It is
/// <b>content</b>: shipped in <c>catalog/programs.json</c>, loaded once into
/// <see cref="Content.ContentCatalog.Programs"/>, and named by a room's state through its id alone,
/// so a program reworded in content reaches every save already in progress.
/// <para>
/// <paramref name="For"/> is the kind of facility it is written for (reactor program spec, Decision 8): the
/// first program of a kind is the one that kind starts on, and a facility is only ever given one of its own
/// kind, because a factory asked what is needed and a reactor asked to get a job's kits have no answer. A
/// launch pad's has no instructions yet: it is there so the place a program goes is, before any word is.
/// </para>
/// <para>
/// Programs were once required to be absent until the language existed; this is that language,
/// kept as small as the design: <c>when</c>, <c>if</c> / <c>else</c>, <c>get</c>, <c>make</c> and the
/// conditions. The older task-script gate (a <c>Condition</c> on every task) went with the old plans
/// (room programs plan, Task 12): nothing queued by hand is left for it to gate.
/// </para>
/// </summary>
public sealed record RoomProgram(ProgramId Id, string Label, FacilityType For, IReadOnlyList<ProgramStep> Body);

/// <summary>
/// A room's readings, as a program asks for them. An interface rather than the engine's state, so
/// the runner can be tested on the readings alone and the kernel decides in one place (Task 5) how
/// a room answers them.
/// </summary>
public interface IRoomReadings
{
    /// <summary><see cref="ProgramReading.RoomIsEmpty"/>.</summary>
    bool RoomIsEmpty { get; }

    /// <summary>The kits for everything left in the job.</summary>
    int TotalNeeded { get; }

    /// <summary>Whether this many kits fit beside what is in the room and leave space for one run's output.</summary>
    bool Fits(int kits);

    /// <summary>How much of an item every order together still needs made, in milli-units: what <see cref="ItemNeeded"/> asks.</summary>
    long Needed(ItemId item);

    /// <summary>How much of an item is free in storage, in milli-units: what <see cref="StockAtLeast"/> asks.</summary>
    long Stock(ItemId item);

    /// <summary><see cref="ProgramReading.StockIsOrdered"/>.</summary>
    bool StockIsOrdered { get; }
}
