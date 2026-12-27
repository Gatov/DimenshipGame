using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Production;

/// <summary>
/// What a task does when it runs. Production and transport collapse into one shape so a plan can
/// be one ordered list of scripts rather than two parallel queues that Commit has to stitch.
/// </summary>
public abstract record TaskAction;

/// <summary>
/// Make so many lots of a schematic, or go on for ever when <paramref name="Lots"/> is null. Lots and not runs (batch size
/// spec, Decision 4): how many runs they take is the machine's to say, and a job counted in runs would make another amount
/// the day its machine is upgraded.
/// Named for the verb rather than <c>ProduceAction</c>: the type lives in
/// <see cref="Dimenship.Core.Production"/> where nothing else claims the word.
/// </summary>
public sealed record Produce(SchematicId Schematic, int? Lots) : TaskAction;

/// <summary>
/// What a new bot is to be (bot equipment spec, Decision 8): its frame and fittings, and the program it starts on, or null for
/// the one set for new bots of its purpose. Ids alone, and no cost: what it takes is worked out each time (<see cref="JobRecipe"/>).
/// </summary>
public sealed record BotDesign(BotBuild Build, ProgramId? Program);

/// <summary>Build one new bot from a design, in one run. Never of several: two bots are two orders, each with a design of its own.</summary>
public sealed record Assemble(BotDesign Design) : TaskAction;

/// <summary>
/// Change one bot's fittings in one visit to a factory (bot equipment spec, Decision 9). <paramref name="From"/> is what it has
/// as the order is placed, kept so that what comes out is known without asking the bot, whose build changes when the job is done.
/// The frame is one in both: the frame of a bot that exists never changes.
/// </summary>
public sealed record Refit(BotId Bot, BotBuild From, BotBuild To) : TaskAction;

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
