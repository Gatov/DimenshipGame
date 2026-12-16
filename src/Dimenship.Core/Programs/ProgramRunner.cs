namespace Dimenship.Core.Programs;

/// <summary>
/// Runs a room program against a room's readings and answers how many kits it calls
/// (room programs spec, Decision 10). It walks the same tree <see cref="ProgramText"/> prints, in
/// order, and stops at the first <c>get</c>: that is what makes the text the player reads the
/// program that runs, with no second interpretation that could drift from it.
/// <para>
/// It never names a program id. A runner that special-cased "full_load" would make the text a
/// description of behaviour kept somewhere else, which is the failure the design exists to rule out.
/// What it answers is what the program asks for; clamping to what the job needs, storage holds or
/// the room fits is the kernel's call, made where the kits are sent.
/// </para>
/// </summary>
public static class ProgramRunner
{
    /// <summary>The kits <paramref name="program"/> calls, <paramref name="batch"/> being the room's batch size; 0 calls nothing.</summary>
    public static int KitsToCall(RoomProgram program, int batch, IRoomReadings room) =>
        Walk(program.Body, batch, room) ?? 0;

    /// <summary>The kits of the first <c>get</c> these steps reach, or null when none is reached.</summary>
    private static int? Walk(IReadOnlyList<ProgramStep> steps, int batch, IRoomReadings room)
    {
        foreach (var step in steps)
        {
            var called = step switch
            {
                WhenStep gate => Holds(gate.Reading, room) ? Walk(gate.Do, batch, room) : null,
                IfStep branch => Walk(Holds(branch.Reading, room) ? branch.Then : branch.Else, batch, room),
                GetBatchStep => batch,
                GetTotalNeededStep => room.TotalNeeded,
                _ => throw new InvalidOperationException($"A program step of type {step.GetType().Name} has no meaning to the runner."),
            };

            if (called is not null)
            {
                return called;
            }
        }

        return null;
    }

    private static bool Holds(ProgramReading reading, IRoomReadings room) => reading switch
    {
        ProgramReading.RoomIsEmpty => room.RoomIsEmpty,
        ProgramReading.TotalNeededFitsRoom => room.Fits(room.TotalNeeded),
        _ => throw new ArgumentOutOfRangeException(nameof(reading), reading, "A reading the runner does not know."),
    };
}
