using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// One change to the world other than the passage of time, as a value. The shell, the replay
/// harness and every future controller change the world by handing one of these to
/// <see cref="SimulationEngine.Execute"/> and by nothing else, which is what keeps a player from
/// having a command a program can never have (C0;
/// <c>docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md</c>).
/// <para>
/// A record rather than a method on an interface, because a record can be put in a script, logged
/// and compared. A string verb with an argument bag was rejected: it defers every type error to run
/// time, and the parser belongs to whichever of the console or the program language lands first.
/// </para>
/// <para>
/// There is no recovery command, by the project owner's decision (2026-10-11), and no command
/// repairs an order: it is cancelled and placed again (room programs spec, Decision 9). The plan
/// commands, priorities, hand-queued tasks and stock claims went with the old rules (room programs
/// plan, Task 12); demand is an order and nothing else.
/// </para>
/// </summary>
public abstract record Command;

/// <summary>
/// Sends an expedition from a launch pad to a site: the bots named leave the pad's hangar now,
/// and once the craft has prepared, flown out, worked and flown home they come back to the hangar
/// and the site's yields to the pad's hold (launch holoscreen spec Decision 7). Each part's room is
/// held at its own destination from the launch on, so a bot assembled while its brother is away
/// cannot take the room the returning one needs. Refused, changing nothing, for a facility that is
/// not a built pad, a site the catalog lacks, a site the story has not reached yet in a campaign
/// with story locks (<see cref="StoryLock"/>), a pad with a mission still under way, a pad with no
/// hangar, a crew outside what the pad and the site allow, a bot this launch cannot take, or a pad's
/// hold without room for what the site sends back.
/// <para>
/// <paramref name="Bots"/> is who flies, one bot a bay (bots are individuals spec, Decision 4), and each flies the program
/// it keeps. How many is 1 up to the least of the site's <c>botLimit</c> and the pad's <c>craftBays</c>, and none at a site
/// that takes no bot. A bot nobody has heard of, one named twice, one not in this pad's hangar, one with no tool and one
/// whose tool is for something else than the site's work is each refused by name, whatever its frame (bot equipment spec,
/// Decision 4). There is no launch of so many bots of a purpose: the kernel would have to choose
/// who, and two miners on two programs are not the same trip.
/// </para>
/// <para>
/// <paramref name="Bays"/> is the bay each bot flies from, counted from 1 and going up, one per bot: a craft whose bay 1
/// the player left empty sends its one bot from bay 2, and the trip is drawn leaving from there. Null or empty fills bays 1, 2 and so on, which is the same launch as naming them.
/// </para>
/// </summary>
public sealed record LaunchExpedition(ExecutorId Dock, StratumId Site, IReadOnlyList<BotId> Bots, IReadOnlyList<int>? Bays = null)
    : Command
{
    /// <summary>The bays the bots fly from: those named, or 1 up to the crew.</summary>
    public IReadOnlyList<int> FlownBays => Bays is { Count: > 0 } named ? named : Enumerable.Range(1, Bots.Count).ToList();

    /// <summary>
    /// Equal by value, the bots by sequence: a record compares a list by reference, so two launches of one crew would
    /// differ, and the launch screen's command would never equal the one a test or the replay writes. No bays and bays
    /// named in order are one command, as the launch reads them.
    /// </summary>
    public bool Equals(LaunchExpedition? other) =>
        other is not null && Dock == other.Dock && Site == other.Site && Bots.SequenceEqual(other.Bots)
        && FlownBays.SequenceEqual(other.FlownBays);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Dock);
        hash.Add(Site);
        foreach (var bot in Bots)
        {
            hash.Add(bot);
        }

        foreach (var bay in FlownBays)
        {
            hash.Add(bay);
        }

        return hash.ToHashCode();
    }

    /// <summary>Prints the bots and bays, which a record would print as the lists' type names.</summary>
    protected override bool PrintMembers(System.Text.StringBuilder builder)
    {
        builder.Append($"Dock = {Dock}, Site = {Site}, Bots = [{string.Join(", ", Bots)}], Bays = [{string.Join(", ", FlownBays)}]");
        return true;
    }
}

/// <summary>
/// Sets the program a new bot whose tool is for <paramref name="Purpose"/> starts on, whatever its frame, taken as it reaches
/// the hangar (bots are individuals spec, Decision 3; bot equipment spec, Decision 4). No bot already aboard changes: each
/// keeps what it has until <see cref="SetBotProgram"/> gives it another. Refused for a purpose the catalog lacks, one no
/// program is for, and a program for anything else.
/// </summary>
public sealed record SetNewBotProgram(PurposeId Purpose, ProgramId Program) : Command;

/// <summary>
/// Gives one bot in a hangar another program to keep (bots are individuals spec, Decision 3). Instant, and flown from its
/// next launch. Refused for a bot that is away, its craft still on the pad included: it keeps what it left with until it is
/// home, so what the roster says a bot away keeps is the program it is flying. Refused too for a bot the roster does not
/// have, for one with no tool, and for a program that is not for what its tool does, so no bot keeps one it cannot fly.
/// </summary>
public sealed record SetBotProgram(BotId Bot, ProgramId Program) : Command;

/// <summary>
/// Gives a bot the name the player typed (bots are individuals spec, Decision 2), tidied of stray spaces. Taken wherever
/// the bot is, since a name is no part of the machine, so a trip under way and the reports of old ones read the new name.
/// Refused for a name <see cref="Content.BotDesignation.Check"/> faults and for one another bot has in any capitals, because
/// a refusal and a report say which bot by its name alone.
/// </summary>
public sealed record RenameBot(BotId Bot, string Name) : Command;

/// <summary>
/// Calls a launch back while its craft is still preparing on the pad: the bots go back into the
/// pad's hangar and the mission is kept as cancelled. Refused, changing nothing, for a mission the
/// ledger does not hold, for one past <see cref="MissionPhase.Preparing"/> (a craft that has left
/// cannot be recalled, and a finished one has nothing to recall), or for a hangar with no room to
/// take the bots back.
/// </summary>
public sealed record CancelExpedition(MissionId Mission) : Command;

/// <summary>
/// Records that the story has reached <paramref name="Flag"/> (launch holoscreen spec, step C): the
/// shell sends it when the player closes the story plate that carries the beat, and a site whose
/// <c>unlock</c> names the flag opens in a campaign with story locks. The kernel never decides when
/// a beat happens; this is how it is told that one did.
/// <para>
/// Refused, changing nothing, for a flag no site's <c>unlock</c> and no computer's scan names (an id outside the catalog's
/// pattern is one) and for a flag already recorded, because a second record would be a second
/// event for one beat. It is checked against the catalog and not the campaign's locks, so a
/// campaign without them may still record a flag; nothing in the shell sends one there.
/// </para>
/// </summary>
public sealed record RecordStoryFlag(string Flag) : Command;

/// <summary>
/// Starts preparing a bare slot's space (unfinished vessel spec, Decision 2): the price is fixed at
/// the next on the vessel's list, indexed by how many spaces have been started whichever they were,
/// and the slot's supply line is built. No material moves; the bulkheads are an ordinary order the
/// shell commits next, and are fitted as they reach the slot's buffer.
/// <para>
/// Refused, changing nothing, for a facility the vessel does not have, on a vessel with no bare hull,
/// for a space that is ready or already being prepared, and when no price is left. There is no undo:
/// starts fix the price order, which an undo would make something to game, and nothing is spent until
/// bulkheads arrive.
/// </para>
/// </summary>
public sealed record PrepareSpace(ExecutorId Facility) : Command;

/// <summary>
/// Places an order the player approved (room programs spec, Decisions 1 to 3): its job, where it has one, is made in
/// the room the plan names and never moved after, and it joins the bottom of the rank. A storage
/// order with no job is complete at once where storage's unbooked stock covers all of it as it is at placing.
/// <para>
/// The plan is placed as it was planned and never planned again, because the player approved that
/// job and that room. It may be a few ticks old, so it is checked against the world as it is now,
/// and refused, changing nothing, for a refusal the plan already carries, a room that is not built or
/// cannot run its job's recipe, a recipe no longer unlocked, or bots the hangar no longer has places
/// for. A refused plan is planned again by the player, who reads why.
/// </para>
/// </summary>
public sealed record PlaceOrder(OrderPlan Plan) : Command;

/// <summary>
/// Moves one unfinished order to <paramref name="Place"/> in the rank, 0 being the top, and keeps
/// every other order in its order (Decision 2). Refused for an order that is not ranked (unknown or
/// finished) and for a place outside the list.
/// </summary>
public sealed record RankOrder(OrderId Order, int Place) : Command;

/// <summary>
/// Sets the program a facility runs (facility programs spec, Decisions 7 and 8). It takes effect when the
/// facility next has no job; the one in hand finishes as it was set. Refused for a facility that runs no
/// program, a program there is none of, and one written for another type.
/// </summary>
public sealed record SetRoomProgram(ExecutorId Room, ProgramId Program) : Command;

/// <summary>
/// Keeps a program the player wrote for a type of facility (facility programs spec, Decision 8);
/// <see cref="CommandAccepted.Program"/> is its id. No facility runs it until one is set to. Refused for a type
/// that runs no program, a name <see cref="ProgramCheck.NameFault"/> faults and rules
/// <see cref="ProgramCheck.Faults"/> does, the first fault given with its place. A product whose recipe is still
/// locked is <b>not</b> refused: the player may plan ahead, and the facility says it is locked.
/// </summary>
public sealed record AddProgram(ProgramFor For, string Name, IReadOnlyList<ProgramRule> Rules) : Command;

/// <summary>
/// Copies a program, a built-in one too, as <c>Basic v2</c>; <see cref="CommandAccepted.Program"/> is the copy's
/// id. <paramref name="Target"/> is the facility the player is looking at, or null: it runs the copy if it ran the
/// source, and otherwise nothing is set to it.
/// </summary>
public sealed record CloneProgram(ProgramId Source, ExecutorId? Target) : Command;

/// <summary>
/// Gives one of the player's programs other rules, for every facility that runs it, each when it next has no job.
/// Refused for a built-in one, and for rules that cannot run.
/// </summary>
public sealed record ChangeProgram(ProgramId Program, IReadOnlyList<ProgramRule> Rules) : Command;

/// <summary>Gives one of the player's programs another name. Refused for a built-in one, and for a name another has.</summary>
public sealed record RenameProgram(ProgramId Program, string Name) : Command;

/// <summary>Forgets one of the player's programs. Refused for a built-in one, and while any facility runs it or any bot keeps it.</summary>
public sealed record DeleteProgram(ProgramId Program) : Command;

/// <summary>
/// Holds an unfinished order (room programs spec, Decision 2): every room passes it over. A run in
/// progress finishes, the rest of its batch goes back to storage, and nothing is lost (Decision 9).
/// An order that no room has called for yet is held all the same, which is how a player passes over an
/// order that waits for material (Decision 2). Refused for an order that is unknown, finished or
/// already held, and for a refit whose bot has left the hangar.
/// </summary>
public sealed record HoldOrder(OrderId Order) : Command;

/// <summary>
/// Releases a held order: its rooms take it up at their next call, by its rank. Refused for an order
/// that is unknown, finished or not held.
/// </summary>
public sealed record ReleaseOrder(OrderId Order) : Command;

/// <summary>
/// Cancels an unfinished order, which is how an order is changed: it is never edited (Decision 9).
/// Materials not yet used go back to storage, finished goods go home (a bot to the hangar), and a
/// factory's run being made stops and becomes Scrap weighing its inputs; a reactor's run finishes.
/// Refused for an order that is unknown or already finished, a cancelled one included, and for a refit whose bot has left
/// the hangar.
/// </summary>
public sealed record CancelOrder(OrderId Order) : Command;

/// <summary>
/// Throws <paramref name="Quantity"/> milli-units of an item out of the main storage for good (Decision
/// 5): the way out of a full storage that always works, because it needs no room anywhere. Any item
/// (the owner, 2026-12-17), but only storage's free stock, never what a room has called and its line
/// has not loaded yet. Refused, changing nothing, for an unknown item, an amount that is not positive,
/// and more than is free.
/// </summary>
public sealed record EjectStock(ItemId Item, long Quantity) : Command;

/// <summary>
/// Hauls everything in a Launch Pad's hold home to storage (room programs spec, Decision 7: UNLOAD
/// stays the player's press). One haul per item, on the fastest built line home, each loading only
/// what storage can take, so a full storage makes it wait and nothing is lost. Refused, changing
/// nothing, for a facility that is not a pad, a pad not built, a hold with nothing in it, a pad with no
/// built line home, and a pad whose hold is already being unloaded.
/// </summary>
public sealed record UnloadPad(ExecutorId Pad) : Command;

/// <summary>
/// Opens a simulation on the vessel's computer
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 6): its micro-cores are in use from here
/// until <see cref="CloseSimulation"/>, and it takes no game time. Which trip and which crew is not said, because the kernel
/// needs only that the computer is busy; another trip shown in the same simulation is therefore no command. Refused, changing
/// nothing, on a vessel with no computer, while one is open, and while its micro-cores are not free: it waits in no line and
/// stops no production, so the player makes the room.
/// </summary>
public sealed record OpenSimulation : Command;

/// <summary>Closes the open simulation, whose micro-cores are free at once. Refused, changing nothing, while none is open.</summary>
public sealed record CloseSimulation : Command;

/// <summary>
/// Starts the computer's scan for a site
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decision 2). It works with the micro-cores nobody else
/// needs and stands still while there are too few, so it may be started then too, and there is no command to stop it. One may be started while a location
/// is held, which stays until the new find takes its place. Refused, changing nothing, on a vessel with no computer, where no site has
/// to be found, before the story opens it, and while one is under way.
/// </summary>
public sealed record StartScan : Command;

/// <summary>What became of a command.</summary>
public abstract record CommandResult(Command Command)
{
    public bool Accepted => this is CommandAccepted;
}

/// <summary>
/// The command was applied. <paramref name="Tasks"/> are the jobs it made, empty when there are
/// none, and <paramref name="Order"/> the order it placed or acted on.
/// </summary>
public sealed record CommandAccepted(Command Command, IReadOnlyList<TaskId> Tasks, OrderId? Order = null)
    : CommandResult(Command)
{
    /// <summary>The program it wrote, for <see cref="AddProgram"/> and <see cref="CloneProgram"/>; null for the rest.</summary>
    public ProgramId? Program { get; init; }
}

/// <summary>
/// The command made no sense against this world, and changed nothing. <paramref name="Reason"/> is
/// the kernel's sentence. A refusal is an answer, not a fault: a controller acting on a world one
/// tick stale is ordinary.
/// </summary>
public sealed record CommandRefused(Command Command, string Reason)
    : CommandResult(Command);
