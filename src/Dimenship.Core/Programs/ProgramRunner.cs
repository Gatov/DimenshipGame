namespace Dimenship.Core.Programs;

/// <summary>
/// What a program came to: the first <c>get</c> or <c>make</c> it reached, or null when it reached none,
/// and every reading of stock that was false on the way, in the order read.
/// <para>
/// <paramref name="Unmet"/> is how a reactor says what it lacks when nothing could be made (reactor program
/// spec, Decision 6): the runner is the only place that knows which lines the program went through, and a
/// second walk to find out could answer for a line this one never read.
/// </para>
/// </summary>
public sealed record ProgramOutcome(ProgramStep? Step, IReadOnlyList<StockAtLeast> Unmet);

/// <summary>
/// Runs a room program against a room's readings and answers the step it comes to
/// (room programs spec, Decision 10). It walks the same tree <see cref="ProgramText"/> prints, in
/// order, and stops at the first <c>get</c> or <c>make</c>: that is what makes the text the player reads
/// the program that runs, with no second interpretation that could drift from it.
/// <para>
/// It never names a program id. A runner that special-cased "full_load" would make the text a
/// description of behaviour kept somewhere else, which is the failure the design exists to rule out.
/// What it answers is what the program asks for; clamping to what is needed, storage holds or
/// the room fits is the kernel's call, made where the kits are sent.
/// </para>
/// <para>
/// A branch taken is never left for the other one, so the lines under an <c>else</c> are not tried because
/// the line before it came to nothing (reactor program spec, Decision 3).
/// </para>
/// </summary>
public static class ProgramRunner
{
    /// <summary>The step <paramref name="program"/> comes to for a room reading as <paramref name="room"/> does.</summary>
    public static ProgramOutcome Run(RoomProgram program, IRoomReadings room)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(room);
        var unmet = new List<StockAtLeast>();
        return new ProgramOutcome(Walk(program.Body, room, unmet), unmet);
    }

    /// <summary>The kits <paramref name="program"/> calls, <paramref name="batch"/> being the room's batch size; 0 calls nothing.</summary>
    public static int KitsToCall(RoomProgram program, int batch, IRoomReadings room) => Run(program, room).Step switch
    {
        null => 0,
        GetBatchStep => batch,
        GetTotalNeededStep => room.TotalNeeded,
        { } step => throw new InvalidOperationException($"A program step of type {step.GetType().Name} calls no job's kits."),
    };

    /// <summary>The first <c>get</c> or <c>make</c> these steps reach, or null when none is reached.</summary>
    private static ProgramStep? Walk(IReadOnlyList<ProgramStep> steps, IRoomReadings room, List<StockAtLeast> unmet)
    {
        foreach (var step in steps)
        {
            var reached = step switch
            {
                WhenStep gate => Holds(gate.Condition, room, unmet) ? Walk(gate.Do, room, unmet) : null,
                IfStep branch => Walk(Holds(branch.Condition, room, unmet) ? branch.Then : branch.Else, room, unmet),
                GetBatchStep or GetTotalNeededStep or MakeStep or MakeOrderedStockStep => step,
                _ => throw new InvalidOperationException($"A program step of type {step.GetType().Name} has no meaning to the runner."),
            };

            if (reached is not null)
            {
                return reached;
            }
        }

        return null;
    }

    private static bool Holds(ProgramCondition condition, IRoomReadings room, List<StockAtLeast> unmet)
    {
        switch (condition)
        {
            case ReadingHolds { Reading: var reading }:
                return reading switch
                {
                    ProgramReading.RoomIsEmpty => room.RoomIsEmpty,
                    ProgramReading.TotalNeededFitsRoom => room.Fits(room.TotalNeeded),
                    ProgramReading.StockIsOrdered => room.StockIsOrdered,
                    _ => throw new ArgumentOutOfRangeException(nameof(condition), reading, "A reading the runner does not know."),
                };
            case ItemNeeded needed:
                return room.Needed(needed.Item) > 0;
            case StockAtLeast stock:
                if (room.Stock(stock.Item) >= stock.Quantity)
                {
                    return true;
                }

                unmet.Add(stock);
                return false;
            default:
                throw new InvalidOperationException($"A condition of type {condition.GetType().Name} has no meaning to the runner.");
        }
    }
}
