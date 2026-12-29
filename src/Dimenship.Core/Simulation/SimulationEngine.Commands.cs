using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

public sealed partial class SimulationEngine
{
    /// <summary>
    /// The one door through which anything outside the kernel changes the world, other than
    /// <see cref="Advance"/> (C0). Dispatches to the command's method and reports what became of it.
    /// <para>
    /// An <see cref="ArgumentException"/> is the kernel saying the command makes no sense against
    /// this world, and becomes a <see cref="CommandRefused"/>: a controller acting on a stale world,
    /// or a player cancelling a plan that finished a tick ago, is ordinary and must not fault the
    /// game. That is honest only because every command checks before it changes anything, so a
    /// refused command left the world as it found it. Any other exception is a broken invariant,
    /// not a refusal, and propagates as it does from <see cref="Advance"/>.
    /// </para>
    /// <para>
    /// An accepted command always leaves a fresh snapshot (R7), with every room read as it then is
    /// (<see cref="AfterCommand"/>, Task 12, D). Each command method rebuilds its
    /// own, because the kernel suite calls them directly and reads the snapshot straight after,
    /// and this rebuilds only when the method did not, so a command is never built twice. No
    /// method relies on it today; it is the net for a new one that forgets, as hand-queueing a task
    /// once did, which left the task off the snapshot until the next tick. A refusal changed
    /// nothing, so it keeps the snapshot it had, and the shell's reference test reads it as no change.
    /// </para>
    /// <para>
    /// The command methods are internal, so outside the kernel this is the only way in (issue #65, item 2).
    /// Public, they were a second door: a caller that used one directly got an <see cref="ArgumentException"/>
    /// where it should have had a <see cref="CommandRefused"/>, and skipped the snapshot net above. The shell,
    /// the replay and the shell models already sent commands, so closing it changed no behaviour. The kernel
    /// suite still calls them directly (<c>InternalsVisibleTo</c>), to assert the refusal a command would wrap.
    /// </para>
    /// </summary>
    public CommandResult Execute(Command command)
    {
        try
        {
            var before = Snapshot;
            var accepted = Dispatch(command);
            if (ReferenceEquals(Snapshot, before))
            {
                Snapshot = AfterCommand();
            }

            return accepted;
        }
        catch (ArgumentException refusal)
        {
            return new CommandRefused(command, refusal.Message);
        }
    }

    private CommandAccepted Dispatch(Command command)
    {
        return command switch
        {
            LaunchExpedition c => Done(() => Launch(c.Dock, c.Site, c.Bots, c.Bays)),
            SetBotProgram c => Done(() => SetBotProgram(c.Bot, c.Program)),
            RenameBot c => Done(() => RenameBot(c.Bot, c.Name)),
            SetNewBotProgram c => Done(() => SetNewBotProgram(c.Purpose, c.Program)),
            CancelExpedition c => Done(() => CancelExpedition(c.Mission)),
            RecordStoryFlag c => Done(() => RecordStoryFlag(c.Flag)),
            PrepareSpace c => Done(() => PrepareSpace(c.Facility)),
            PlaceOrder c => Placed(PlaceOrder(c.Plan)),
            RankOrder c => Done(() => RankOrder(c.Order, c.Place), c.Order),
            SetRoomProgram c => Done(() => SetRoomProgram(c.Room, c.Program)),
            AddProgram c => Wrote(AddProgram(c.For, c.Name, c.Rules)),
            CloneProgram c => Wrote(CloneProgram(c.Source, c.Target)),
            ChangeProgram c => Done(() => ChangeProgram(c.Program, c.Rules)),
            RenameProgram c => Done(() => RenameProgram(c.Program, c.Name)),
            DeleteProgram c => Done(() => DeleteProgram(c.Program)),
            HoldOrder c => Done(() => HoldOrder(c.Order), c.Order),
            ReleaseOrder c => Done(() => ReleaseOrder(c.Order), c.Order),
            CancelOrder c => Done(() => CancelOrder(c.Order), c.Order),
            EjectStock c => Done(() => EjectStock(c.Item, c.Quantity)),
            UnloadPad c => Done(() => UnloadPad(c.Pad)),
            Simulation.OpenSimulation => Done(OpenSimulation),
            Simulation.CloseSimulation => Done(CloseSimulation),
            Simulation.StartScan => Done(StartScan),
            _ => throw new ArgumentException($"Unknown command '{command.GetType().Name}'.", nameof(command)),
        };

        CommandAccepted Done(Action act, OrderId? order = null)
        {
            act();
            return new(command, Array.Empty<TaskId>(), order);
        }

        CommandAccepted Placed(Order order) => new(command, order.Jobs, order.Id);

        CommandAccepted Wrote(ProgramId program) => new(command, Array.Empty<TaskId>()) { Program = program };
    }

    /// <summary>
    /// Records a story flag (<see cref="Simulation.RecordStoryFlag"/>): checks it, adds it to
    /// <see cref="WorldState.StoryFlags"/>, emits <see cref="EventCode.StoryFlagRecorded"/> and
    /// rebuilds the snapshot. Internal, like the other command methods, for the kernel suite.
    /// <para>
    /// Every check runs before the first write, so a refusal leaves the world and its snapshot as
    /// they were. A flag must be one something waits for (<see cref="StoryLock.IsWaitedFor"/>), read
    /// off the catalog and not off <see cref="WorldState.StoryLocks"/>: a flag nothing waits for
    /// would be saved, then reported as drift on the next load, and a load that refuses a save the
    /// game just wrote is a campaign lost. An id outside the catalog's pattern can be waited for by nothing, and
    /// is refused in the same words before the catalog is searched, so a null or empty flag is an
    /// answer and not a fault.
    /// </para>
    /// </summary>
    internal void RecordStoryFlag(string flag)
    {
        if (flag is null || !ContentFields.IsId(flag) || !StoryLock.IsWaitedFor(flag, Catalog))
        {
            throw new ArgumentException($"No site or scan waits for '{flag}'.");
        }

        if (State.StoryFlags.Contains(flag))
        {
            throw new ArgumentException($"'{flag}' is already recorded.");
        }

        State.StoryFlags.Add(flag);
        Emit(EventCategory.Planning, EventCode.StoryFlagRecorded, flag, SimEvent.NoData);
        Snapshot = AfterCommand();
    }
}
