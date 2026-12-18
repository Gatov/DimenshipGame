using Dimenship.Core.State;

namespace Dimenship.Core.Programs;

/// <summary>
/// What a room can read about itself, the only facts a room program may test
/// (<c>docs/superpowers/specs/2026-12-16-room-programs-design.md</c>, Decisions 4 and 10).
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
}

/// <summary>
/// One step of a room program: a node of the small tree <c>programs.json</c> authors. A closed set
/// of records rather than a general statement type, because the player reads the program as text
/// (<see cref="ProgramText"/>) and the kernel runs it (<see cref="ProgramRunner"/>), and both walk
/// this one tree: a word the tree could hold that only one of them understood would be a program
/// that shows one thing and does another.
/// </summary>
public abstract record ProgramStep;

/// <summary><c>when reading</c>: the steps under it run only while the reading holds; otherwise the program moves on.</summary>
public sealed record WhenStep(ProgramReading Reading, IReadOnlyList<ProgramStep> Do) : ProgramStep;

/// <summary><c>if reading</c> / <c>else</c>: exactly one of the two branches runs.</summary>
public sealed record IfStep(ProgramReading Reading, IReadOnlyList<ProgramStep> Then, IReadOnlyList<ProgramStep> Else)
    : ProgramStep;

/// <summary>
/// <c>get batch(n)</c>: call the room's batch of kits. The number is the room's own batch size, not
/// part of the program, which is why the record carries none and the text is given it.
/// </summary>
public sealed record GetBatchStep : ProgramStep;

/// <summary><c>get total_needed</c>: call the kits for everything left in the job.</summary>
public sealed record GetTotalNeededStep : ProgramStep;

/// <summary>
/// A program a room runs to decide what material to call (room programs spec, Decision 10). It is
/// <b>content</b>: shipped in <c>catalog/programs.json</c>, loaded once into
/// <see cref="Content.ContentCatalog.Programs"/>, and named by a room's state through its id alone,
/// so a program reworded in content reaches every save already in progress. The first program in
/// the file is the one every room starts on.
/// <para>
/// Programs were once required to be absent until the language existed; this is that language,
/// kept as small as the design: <c>when</c>, <c>if</c> / <c>else</c>, <c>get</c> and the two
/// readings. The older task-script gate (a <c>Condition</c> on every task) went with the old plans
/// (room programs plan, Task 12): nothing queued by hand is left for it to gate.
/// </para>
/// </summary>
public sealed record RoomProgram(ProgramId Id, string Label, IReadOnlyList<ProgramStep> Body);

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
}
