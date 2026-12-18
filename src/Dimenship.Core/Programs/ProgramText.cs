namespace Dimenship.Core.Programs;

/// <summary>
/// A room program as the player reads it, one line per step, two spaces per level
/// (room programs spec, <i>What the player sees</i> and Decision 10). Produced from the tree
/// <see cref="ProgramRunner"/> runs and from nothing else, so what is shown is what runs: a label
/// or a description authored beside the program could say one thing while the tree did another.
/// <para>
/// The batch size is the room's and not the program's, so it is an argument here: Basic on a room
/// with a batch of 5 reads <c>get batch(5)</c>.
/// </para>
/// </summary>
public static class ProgramText
{
    private const string Indent = "  ";

    public static IReadOnlyList<string> Lines(RoomProgram program, int batch)
    {
        var lines = new List<string>();
        Write(program.Body, batch, string.Empty, lines);
        return lines;
    }

    private static void Write(IReadOnlyList<ProgramStep> steps, int batch, string indent, List<string> lines)
    {
        foreach (var step in steps)
        {
            switch (step)
            {
                case WhenStep gate:
                    lines.Add($"{indent}when {Words(gate.Reading)}");
                    Write(gate.Do, batch, indent + Indent, lines);
                    break;
                case IfStep branch:
                    lines.Add($"{indent}if {Words(branch.Reading)}");
                    Write(branch.Then, batch, indent + Indent, lines);
                    lines.Add($"{indent}else");
                    Write(branch.Else, batch, indent + Indent, lines);
                    break;
                case GetBatchStep:
                    lines.Add($"{indent}get batch({batch})");
                    break;
                case GetTotalNeededStep:
                    lines.Add($"{indent}get total_needed");
                    break;
                default:
                    throw new InvalidOperationException($"A program step of type {step.GetType().Name} has no text.");
            }
        }
    }

    private static string Words(ProgramReading reading) => reading switch
    {
        ProgramReading.RoomIsEmpty => "room is empty",
        ProgramReading.TotalNeededFitsRoom => "total_needed fits room",
        _ => throw new ArgumentOutOfRangeException(nameof(reading), reading, "A reading with no words."),
    };
}
