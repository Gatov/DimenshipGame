using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Orders;

/// <summary>
/// A recipe in the player's words: its output and what it is made from, <c>Basic Metals from Matter
/// Mix</c>, because a recipe has no label of its own and its output alone does not say which of two
/// recipes is meant. A recipe with no inputs is its output alone.
/// <para>
/// One rule for the planner's refusals and the engine's placing refusals (ruling R26), which the
/// composer shows as the kernel words them: two copies would word one recipe two ways, and a refusal
/// naming <c>press_components</c> is an id the player never sees anywhere else.
/// </para>
/// </summary>
public static class RecipeWords
{
    public static string Of(SchematicDefinition schematic, Func<ItemId, string> label)
    {
        ArgumentNullException.ThrowIfNull(schematic);
        ArgumentNullException.ThrowIfNull(label);
        var output = label(schematic.Output.Item);
        var inputs = schematic.Inputs.Select(i => label(i.Item)).ToList();
        return inputs.Count switch
        {
            0 => output,
            1 => $"{output} from {inputs[0]}",
            _ => $"{output} from {string.Join(", ", inputs.Take(inputs.Count - 1))} and {inputs[^1]}",
        };
    }
}
