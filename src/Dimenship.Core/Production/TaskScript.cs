using Dimenship.Core.Simulation;

namespace Dimenship.Core.Production;

/// <summary>
/// What a task does when it runs. Production and transport collapse into one shape so a plan can
/// be one ordered list of scripts rather than two parallel queues that Commit has to stitch.
/// </summary>
public abstract record TaskAction;

/// <summary>
/// Run a schematic a number of times, or indefinitely when <paramref name="Runs"/> is null.
/// Named for the verb rather than <c>ProduceAction</c>: the type lives in
/// <see cref="Dimenship.Core.Production"/> where nothing else claims the word.
/// </summary>
public sealed record Produce(SchematicId Schematic, int? Runs) : TaskAction;

/// <summary>
/// Move an item between two storages, or haul indefinitely when <paramref name="Quantity"/> is
/// null. Same naming rule as <see cref="Produce"/>.
/// </summary>
public sealed record Transfer(ItemId Item, long? Quantity, StorageId From, StorageId To) : TaskAction;

/// <summary>
/// A task as the kernel holds it: the action it runs. A record of its own rather than the action
/// alone, because a cancel cuts a task back by replacing its script, and the saved shape names it.
/// <para>
/// It once carried start conditions too, a gate a player or program could put on a task queued by
/// hand. Queueing by hand went with the old plans (room programs plan, Task 12): every task is now a
/// room's job, a haul the kernel makes, or a standing order, and none of them is gated, so the gate
/// went with them rather than stay as a field nothing could fill.
/// </para>
/// </summary>
public sealed record TaskScript(TaskAction Action);
