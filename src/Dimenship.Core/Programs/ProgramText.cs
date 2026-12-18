using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Programs;

/// <summary>
/// A room program as the player reads it, one line per step, two spaces per level
/// (room programs spec, <i>What the player sees</i> and Decision 10). Produced from the tree
/// <see cref="ProgramRunner"/> runs and from nothing else, so what is shown is what runs: a label
/// or a description authored beside the program could say one thing while the tree did another.
/// <para>
/// The batch size is the room's and not the program's, so it is an argument here: Basic on a room
/// with a batch of 5 reads <c>get batch(5)</c>. A number in a <c>make</c> is the program's own and is
/// printed as authored. Items and recipes are named from the catalog, so the player reads
/// <c>Matter Mix</c> and never an id.
/// </para>
/// </summary>
public static class ProgramText
{
    private const string Indent = "  ";

    public static IReadOnlyList<string> Lines(RoomProgram program, int batch, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(catalog);
        if (program.Body.Count == 0)
        {
            return new[] { "(no instructions)" };
        }

        return Written(program, batch, catalog).Select(line => line.Text).ToList();
    }

    /// <summary>
    /// The index in <see cref="Lines"/> of the line a reactor's batch came from: the first <c>make</c> of
    /// <paramref name="recipe"/>, or of ordered stock when it is null. Null when the program has no such line,
    /// as when it was changed while the batch it called is finished. Read off the same writing as the text, so
    /// the line marked is never the one above it.
    /// </summary>
    public static int? LineOfMake(RoomProgram program, ContentCatalog catalog, SchematicId? recipe)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(catalog);
        var at = Written(program, 1, catalog)
            .FindIndex(line => recipe is { } made ? line.Step is MakeStep make && make.Recipe == made : line.Step is MakeOrderedStockStep);
        return at < 0 ? null : at;
    }

    private static List<(string Text, ProgramStep? Step)> Written(RoomProgram program, int batch, ContentCatalog catalog)
    {
        var lines = new List<(string Text, ProgramStep? Step)>();
        Write(program.Body, batch, catalog, string.Empty, lines);
        return lines;
    }

    /// <summary>The kind of facility a program is for, in the player's words: <c>a factory</c>.</summary>
    public static string Kind(FacilityType type) => type switch
    {
        FacilityType.Factory => "a factory",
        FacilityType.MatterReactor => "a reactor",
        FacilityType.MissionDock => "a launch pad",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "No program is for this kind of facility."),
    };

    /// <summary>
    /// What the program's words promise beyond what they say, one line per word it uses (reactor program
    /// spec, Decision 4). "Never more than needed" is part of <c>fill</c>, and a player who was not told
    /// would read a reactor that stopped early as a fault.
    /// </summary>
    public static IReadOnlyList<string> Notes(RoomProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var amounts = new List<int?>();
        foreach (var step in Steps(program.Body))
        {
            if (step is MakeStep make)
            {
                amounts.Add(make.Runs);
            }
            else if (step is MakeOrderedStockStep stock)
            {
                amounts.Add(stock.Runs);
            }
        }

        var notes = new List<string>();
        if (amounts.Count > 0)
        {
            notes.Add("fill: as many runs as fit the room, never more than needed or than storage can pay for.");
        }

        if (amounts.Any(runs => runs is not null))
        {
            notes.Add("batch(n): the same, and at most n runs.");
        }

        return notes;
    }

    /// <summary>
    /// Whether the program calls the room's own batch. A room whose program carries its own numbers shows
    /// no batch setting, because changing it would change nothing.
    /// </summary>
    public static bool UsesRoomBatch(RoomProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return Steps(program.Body).Any(step => step is GetBatchStep);
    }

    /// <summary>Every step of the tree, in the order it is written.</summary>
    internal static IEnumerable<ProgramStep> Steps(IReadOnlyList<ProgramStep> steps) =>
        steps.SelectMany(step => step switch
        {
            WhenStep gate => Steps(gate.Do).Prepend(step),
            IfStep branch => Steps(branch.Then).Concat(Steps(branch.Else)).Prepend(step),
            _ => Enumerable.Repeat(step, 1),
        });

    private static void Write(
        IReadOnlyList<ProgramStep> steps, int batch, ContentCatalog catalog, string indent,
        List<(string Text, ProgramStep? Step)> lines)
    {
        foreach (var step in steps)
        {
            switch (step)
            {
                case WhenStep gate:
                    lines.Add(($"{indent}when {Words(gate.Condition, catalog)}", step));
                    Write(gate.Do, batch, catalog, indent + Indent, lines);
                    break;
                case IfStep branch:
                    WriteIf(branch, "if", batch, catalog, indent, lines);
                    break;
                case GetBatchStep:
                    lines.Add(($"{indent}get batch({batch})", step));
                    break;
                case GetTotalNeededStep:
                    lines.Add(($"{indent}get total_needed", step));
                    break;
                case MakeStep make:
                    var recipe = RecipeWords.Of(catalog.Schematics.Get(make.Recipe), item => Label(item, catalog));
                    lines.Add(($"{indent}make {recipe}, {Amount(make.Runs)}", step));
                    break;
                case MakeOrderedStockStep stock:
                    lines.Add(($"{indent}make ordered stock, {Amount(stock.Runs)}", step));
                    break;
                default:
                    throw new InvalidOperationException($"A program step of type {step.GetType().Name} has no text.");
            }
        }
    }

    /// <summary>
    /// An <c>if</c> and its <c>else</c>. An <c>else</c> holding one <c>if</c> is written <c>else if</c> at the
    /// same depth, which is what it means: a list of choices tried in turn would otherwise march off the panel.
    /// </summary>
    private static void WriteIf(
        IfStep branch, string opening, int batch, ContentCatalog catalog, string indent,
        List<(string Text, ProgramStep? Step)> lines)
    {
        lines.Add(($"{indent}{opening} {Words(branch.Condition, catalog)}", branch));
        Write(branch.Then, batch, catalog, indent + Indent, lines);
        if (branch.Else is [IfStep next])
        {
            WriteIf(next, "else if", batch, catalog, indent, lines);
        }
        else if (branch.Else.Count > 0)
        {
            lines.Add(($"{indent}else", null));
            Write(branch.Else, batch, catalog, indent + Indent, lines);
        }
    }

    private static string Amount(int? runs) => runs is { } most ? $"batch({most})" : "fill";

    private static string Label(ItemId item, ContentCatalog catalog) => catalog.Item(item)?.Label ?? item.Value;

    /// <summary>
    /// A condition in words. A quantity is written with every digit it has: one cut to whole units would
    /// show a number the kernel does not compare with.
    /// </summary>
    private static string Words(ProgramCondition condition, ContentCatalog catalog) => condition switch
    {
        ReadingHolds { Reading: ProgramReading.RoomIsEmpty } => "room is empty",
        ReadingHolds { Reading: ProgramReading.TotalNeededFitsRoom } => "total_needed fits room",
        ReadingHolds { Reading: ProgramReading.StockIsOrdered } => "stock is ordered",
        ItemNeeded needed => $"need {Label(needed.Item, catalog)}",
        StockAtLeast stock => catalog.Item(stock.Item) is { } item
            ? $"{item.Label} >= {ItemQuantity.Format(item, stock.Quantity)}"
            : $"{stock.Item} >= {stock.Quantity}",
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "A condition with no words."),
    };
}
